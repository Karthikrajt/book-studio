using System.Globalization;
using System.Text.Json;
using BookStudio.Core.Shop;
using BookStudio.Infrastructure.Layout;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace BookStudio.Infrastructure.Shop;

public sealed record InvoiceLine(string Name, string Hsn, int Quantity, decimal Taxable, decimal Rate, decimal Cgst, decimal Sgst, decimal Igst, decimal Total);

/// <summary>Everything printed on an invoice, saved as it was on the day.</summary>
public sealed record InvoiceSnapshot(
    string Title, string SellerName, string SellerAddress, string SellerState, string SellerGstin, string BuyerName, string BuyerAddress, string BuyerGstin,
    string PlaceOfSupply, string OrderNumber, DateTimeOffset OrderDate, string? AgainstInvoice, string? Reason, IReadOnlyList<InvoiceLine> Lines, decimal Total, string SellerContact);

/// <summary>Invoices and credit notes: numbered without gaps per financial year, and printed as a PDF on request.</summary>
public sealed class InvoiceService(ShopDbContext db, ShopSettingsStore settings, TimeProvider clock)
{
    private const string TextFont = "Nunito", TamilFont = "Noto Sans Tamil";

    static InvoiceService() => ColouringBookLayout.EnsureFonts();

    /// <summary>Makes the order's invoice once. Call it inside the transaction that confirms the order.</summary>
    public Task<Invoice> IssueAsync(Order order, CancellationToken cancellationToken = default) => db.InTransactionAsync(async () =>
    {
        if (await db.Invoices.FirstOrDefaultAsync(i => i.OrderId == order.Id && i.Kind == InvoiceKind.Invoice, cancellationToken) is { } done)
        {
            return done;
        }

        var store = await settings.GetAsync(cancellationToken);
        var same = order.Address.StateCode == store.StateCode;
        var lines = order.Items.Select(i => new InvoiceLine(Name(i), i.HsnCode, i.Quantity, i.Taxable, i.TaxRate, i.Cgst, i.Sgst, i.Igst, i.Total)).ToList();
        if (order.Shipping > 0)
        {
            var half = same ? PriceCalculator.Round(order.ShippingTax / 2) : 0;
            var rate = store.GstRegistered ? store.ShippingTaxPercent : 0;
            lines.Add(new InvoiceLine("Delivery", "", 1, order.Shipping - order.ShippingTax, rate, half, same ? order.ShippingTax - half : 0, same ? 0 : order.ShippingTax, order.Shipping));
        }

        // Without GST registration it is a plain invoice; a registered seller of only untaxed things gives a bill of supply.
        var title = !store.GstRegistered ? "Invoice" : lines.Exists(l => l.Rate > 0) ? "Tax invoice" : "Bill of supply";
        return await SaveAsync(InvoiceKind.Invoice, store.InvoicePrefix, null, order, Snapshot(title, store, order, null, null, lines, order.Total), order.Total, cancellationToken);
    }, cancellationToken);

    /// <summary>Makes the credit note for money that was given back, once per refund. The tax is shared out in the same
    /// proportions as on the invoice.</summary>
    public Task<Invoice?> CreditAsync(Order order, Refund refund, CancellationToken cancellationToken = default) => db.InTransactionAsync(async () =>
    {
        var invoice = await db.Invoices.FirstOrDefaultAsync(i => i.OrderId == order.Id && i.Kind == InvoiceKind.Invoice, cancellationToken);
        if (invoice is null || await db.Invoices.AnyAsync(i => i.RefundId == refund.Id, cancellationToken))
        {
            return null;
        }

        var store = await settings.GetAsync(cancellationToken);
        var first = Read(invoice);
        var part = order.Total == 0 ? 0 : refund.Amount / order.Total;
        var lines = new List<InvoiceLine>();
        var left = refund.Amount;
        foreach (var line in first.Lines)
        {
            var total = line == first.Lines[^1] ? left : PriceCalculator.Round(line.Total * part);
            left -= total;
            var (taxable, tax) = PriceCalculator.TaxInside(total, line.Cgst + line.Sgst + line.Igst > 0 ? line.Rate : 0);
            var cgst = line.Igst > 0 ? 0 : PriceCalculator.Round(tax / 2);
            lines.Add(line with { Taxable = taxable, Cgst = cgst, Sgst = line.Igst > 0 ? 0 : tax - cgst, Igst = line.Igst > 0 ? tax : 0, Total = total });
        }

        return await SaveAsync(InvoiceKind.CreditNote, $"{store.InvoicePrefix}-CN", refund.Id, order,
            Snapshot("Credit note", store, order, invoice.Number, refund.Reason, lines, refund.Amount), refund.Amount, cancellationToken);
    }, cancellationToken)!;

    public static InvoiceSnapshot Read(Invoice invoice) => JsonSerializer.Deserialize<InvoiceSnapshot>(invoice.SnapshotJson, ShopJson.Options)!;

    private async Task<Invoice> SaveAsync(InvoiceKind kind, string prefix, Guid? refundId, Order order, InvoiceSnapshot snapshot, decimal amount, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var series = $"{prefix}/{Invoice.FinancialYear(now)}";
        var invoice = new Invoice
        {
            Kind = kind, Number = $"{series}/{await db.NextNumberAsync(series, cancellationToken):0000}", OrderId = order.Id, RefundId = refundId,
            Amount = amount, IssuedAt = now, SnapshotJson = JsonSerializer.Serialize(snapshot, ShopJson.Options),
        };
        db.Invoices.Add(invoice);
        await db.SaveChangesAsync(cancellationToken);
        return invoice;
    }

    private static string Name(OrderItem i) => i.VariantName.Length > 0 && i.VariantName != i.Name ? $"{i.Name} ({i.VariantName})" : i.Name;

    private static InvoiceSnapshot Snapshot(string title, StoreSettings store, Order order, string? against, string? reason, IReadOnlyList<InvoiceLine> lines, decimal total)
    {
        var a = order.Address;
        return new InvoiceSnapshot(
            title, store.LegalName, $"{store.Address}, {store.City}, {IndianStates.Name(store.StateCode)} {store.Pin}", IndianStates.Name(store.StateCode), store.Gstin,
            a.Name, string.Join(", ", new[] { a.Line1, a.Line2, a.City, $"{IndianStates.Name(a.StateCode)} {a.Pin}".Trim() }.Where(p => p.Length > 0)), order.BuyerGstin ?? "",
            $"{IndianStates.Name(a.StateCode)} ({a.StateCode})", order.Number, order.CreatedAt, against, reason, lines, total, $"{store.Email}  {store.Phone}");
    }

    public static byte[] Pdf(Invoice invoice)
    {
        var s = Read(invoice);
        var taxed = s.SellerGstin.Length > 0;
        static string Money(decimal n) => n.ToString("N2", CultureInfo.GetCultureInfo("en-IN"));
        static string Day(DateTimeOffset at) => at.ToOffset(TimeSpan.FromMinutes(330)).ToString("d MMM yyyy", CultureInfo.InvariantCulture);
        return Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(36);
            page.DefaultTextStyle(t => t.FontFamily(TextFont, TamilFont).FontSize(9.5f).FontColor("#16151F"));
            page.Header().PaddingBottom(14).Row(row =>
            {
                row.RelativeItem().Column(c =>
                {
                    c.Item().Text("Dhi-Ruv’s Adventure").FontSize(16).Bold();
                    c.Item().Text(s.SellerName);
                    c.Item().Text(s.SellerAddress);
                    c.Item().Text(s.SellerContact);
                    if (taxed) c.Item().Text($"GSTIN: {s.SellerGstin}");
                });
                row.ConstantItem(190).AlignRight().Column(c =>
                {
                    c.Item().AlignRight().Text(s.Title).FontSize(15).Bold();
                    c.Item().AlignRight().Text($"Number: {invoice.Number}");
                    c.Item().AlignRight().Text($"Date: {Day(invoice.IssuedAt)}");
                    c.Item().AlignRight().Text($"Order: {s.OrderNumber}, {Day(s.OrderDate)}");
                    if (s.AgainstInvoice is not null) c.Item().AlignRight().Text($"For invoice: {s.AgainstInvoice}");
                });
            });
            page.Content().Column(c =>
            {
                c.Spacing(12);
                c.Item().Column(b =>
                {
                    b.Item().Text("Buyer").Bold();
                    b.Item().Text(s.BuyerName);
                    if (s.BuyerAddress.Length > 0) b.Item().Text(s.BuyerAddress);
                    if (s.BuyerGstin.Length > 0) b.Item().Text($"GSTIN: {s.BuyerGstin}");
                    b.Item().Text($"Place of supply: {s.PlaceOfSupply}");
                    if (s.Reason is { Length: > 0 }) b.Item().Text($"Reason: {s.Reason}");
                });
                c.Item().Table(table =>
                {
                    string[] heads = taxed ? ["What", "HSN/SAC", "Pieces", "Taxable ₹", "GST %", "CGST ₹", "SGST/UTGST ₹", "IGST ₹", "Total ₹"] : ["What", "Pieces", "Total ₹"];
                    table.ColumnsDefinition(d =>
                    {
                        d.RelativeColumn(3);
                        for (var i = 1; i < heads.Length; i++) d.RelativeColumn();
                    });
                    table.Header(h =>
                    {
                        for (var i = 0; i < heads.Length; i++)
                        {
                            var cell = h.Cell().BorderBottom(1).PaddingVertical(4).PaddingRight(4);
                            (i == 0 ? cell : cell.AlignRight()).Text(heads[i]).Bold();
                        }
                    });
                    foreach (var l in s.Lines)
                    {
                        string[] cells = taxed
                            ? [l.Name, l.Hsn, $"{l.Quantity}", Money(l.Taxable), $"{l.Rate:0.##}", Money(l.Cgst), Money(l.Sgst), Money(l.Igst), Money(l.Total)]
                            : [l.Name, $"{l.Quantity}", Money(l.Total)];
                        for (var i = 0; i < cells.Length; i++)
                        {
                            var cell = table.Cell().BorderBottom(0.5f).BorderColor("#E4E4EC").PaddingVertical(4).PaddingRight(4);
                            (i == 0 ? cell : cell.AlignRight()).Text(cells[i]);
                        }
                    }
                });
                c.Item().AlignRight().Column(t =>
                {
                    if (taxed)
                    {
                        t.Item().AlignRight().Text($"Taxable value: ₹{Money(s.Lines.Sum(l => l.Taxable))}");
                        t.Item().AlignRight().Text($"Tax: ₹{Money(s.Lines.Sum(l => l.Cgst + l.Sgst + l.Igst))}");
                    }

                    t.Item().AlignRight().Text($"Total: ₹{Money(s.Total)}").FontSize(13).Bold();
                });
            });
            page.Footer().Text("Made by computer. Prices include all taxes. Reverse charge: no.").FontSize(8).FontColor("#5B5970");
        })).GeneratePdf();
    }
}
