using System.Globalization;
using System.Text;
using BookStudio.Core.Shop;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Shop;

public sealed record DayValue(DateOnly Day, decimal Value, int Orders);

public sealed record NameValue(string Name, decimal Value, int Count);

/// <summary>The numbers of the dashboard. All of them are counted from the database when asked.</summary>
public sealed record Dashboard(
    decimal Sales, decimal Refunds, int Orders, int NewCustomers, decimal AverageOrder, int ToPack, int OnTheWay, int WaitingForPayment, int ReturnRequests, int FailedPayments, int LowStock, int OutOfStock, int NewBooks, int NewEnquiries, int ReviewsWaiting,
    IReadOnlyList<DayValue> ByDay, IReadOnlyList<NameValue> TopProducts, IReadOnlyList<NameValue> ByCategory, IReadOnlyList<NameValue> ByStatus);

/// <summary>A report as a plain table, for the screen and for a CSV file.</summary>
public sealed record ReportTable(string Key, string Title, IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<object?>> Rows, string? Note = null);

public sealed class ShopReports(ShopDbContext db, TimeProvider clock)
{
    private static readonly TimeSpan India = TimeSpan.FromMinutes(330);

    public static readonly IReadOnlyDictionary<string, string> Kinds = new Dictionary<string, string>
    {
        ["sales"] = "Sales by day", ["products"] = "Sales by product", ["stock"] = "Current stock", ["low"] = "Low stock", ["out"] = "Out of stock", ["moves"] = "Stock movements", ["value"] = "Stock value",
        ["fast"] = "Fast sellers", ["slow"] = "Slow sellers", ["damaged"] = "Damaged stock", ["tax"] = "GST on invoices and credit notes", ["refunds"] = "Refunds", ["coupons"] = "Coupons used", ["suppliers"] = "Purchases by supplier",
    };

    /// <summary>The start of an Indian day, and the end of another, in UTC.</summary>
    public static (DateTimeOffset From, DateTimeOffset To) Span(DateOnly from, DateOnly to) =>
        (new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), India).ToUniversalTime(), new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), India).ToUniversalTime());

    public DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(India).DateTime);

    public async Task<Dashboard> DashboardAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
    {
        var (start, end) = Span(from, to);
        var sold = await db.Orders.AsNoTracking().Where(o => o.ConfirmedAt >= start && o.ConfirmedAt < end && o.Paid > 0).Select(o => new { At = o.ConfirmedAt!.Value, o.Paid }).ToListAsync(cancellationToken);
        var days = sold.GroupBy(o => DateOnly.FromDateTime(o.At.ToOffset(India).DateTime)).ToDictionary(g => g.Key, g => (Sum: g.Sum(o => o.Paid), Count: g.Count()));
        var byDay = Enumerable.Range(0, Math.Min(to.DayNumber - from.DayNumber + 1, 400)).Select(from.AddDays).Select(d => new DayValue(d, days.GetValueOrDefault(d).Sum, days.GetValueOrDefault(d).Count)).ToList();
        var items = await db.OrderItems.AsNoTracking().Where(i => db.Orders.Any(o => o.Id == i.OrderId && o.ConfirmedAt >= start && o.ConfirmedAt < end)).Select(i => new { i.Name, i.CategoryName, i.Total, i.Quantity }).ToListAsync(cancellationToken);
        var statuses = await db.Orders.AsNoTracking().Where(o => o.CreatedAt >= start && o.CreatedAt < end).GroupBy(o => o.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(cancellationToken);
        var stock = await StockAsync(cancellationToken);
        var sales = sold.Sum(o => o.Paid);
        return new Dashboard(
            sales, await db.Refunds.Where(r => r.Status == RefundStatus.Processed && r.ProcessedAt >= start && r.ProcessedAt < end).SumAsync(r => r.Amount, cancellationToken),
            sold.Count, await db.Users.CountAsync(u => !u.IsStaff && u.CreatedAt >= start && u.CreatedAt < end, cancellationToken), sold.Count == 0 ? 0 : PriceCalculator.Round(sales / sold.Count),
            await db.Orders.CountAsync(o => o.Status == OrderStatus.Confirmed || o.Status == OrderStatus.Processing || o.Status == OrderStatus.Packed, cancellationToken),
            await db.Orders.CountAsync(o => o.Status == OrderStatus.Shipped, cancellationToken), await db.Orders.CountAsync(o => o.Status == OrderStatus.PendingPayment, cancellationToken),
            await db.Returns.CountAsync(r => r.Status == ReturnStatus.Requested || (r.Status == ReturnStatus.Received && r.Order!.Status == OrderStatus.Returned), cancellationToken), await db.Payments.CountAsync(p => p.Status == PaymentStatus.Failed && p.CreatedAt >= start && p.CreatedAt < end, cancellationToken),
            stock.Count(s => s.Free > 0 && s.Free <= s.LowAt), stock.Count(s => s.Free <= 0), await db.BookOffers.CountAsync(o => o.Decision == BookDecision.Waiting && o.Published, cancellationToken),
            await db.Enquiries.CountAsync(e => e.Status == EnquiryStatus.New, cancellationToken), await db.Reviews.CountAsync(r => r.Status == ReviewStatus.Waiting, cancellationToken),
            byDay, [.. items.GroupBy(i => i.Name).Select(g => new NameValue(g.Key, g.Sum(i => i.Total), g.Sum(i => i.Quantity))).OrderByDescending(x => x.Value).Take(8)],
            [.. items.GroupBy(i => i.CategoryName).Select(g => new NameValue(g.Key, g.Sum(i => i.Total), g.Sum(i => i.Quantity))).OrderByDescending(x => x.Value)],
            [.. statuses.OrderBy(s => s.Key).Select(s => new NameValue(s.Key.ToString(), s.Count, s.Count))]);
    }

    private sealed record StockRow(Guid Id, string Name, string Variant, string Sku, int OnHand, int Reserved, int Damaged, int LowAt, decimal? Cost, decimal Price)
    {
        public int Free => OnHand - Reserved;
    }

    // Only things that have stock of their own: no files, no bundles, nothing archived.
    private async Task<List<StockRow>> StockAsync(CancellationToken cancellationToken)
    {
        var rows = await db.Variants.AsNoTracking().Where(v => !v.IsDigital && v.Active && v.Parts.Count == 0 && v.Product!.Status != ProductStatus.Archived)
            .Select(v => new { v.Id, Product = v.Product!.Name, v.Name, v.Sku, v.LowStockAt, v.CostPrice, v.Price, OnHand = db.Stock.Where(s => s.VariantId == v.Id).Sum(s => s.OnHand), Reserved = db.Stock.Where(s => s.VariantId == v.Id).Sum(s => s.Reserved), Damaged = db.Stock.Where(s => s.VariantId == v.Id).Sum(s => s.Damaged) })
            .OrderBy(v => v.Product).ThenBy(v => v.Name).ToListAsync(cancellationToken);
        return [.. rows.Select(r => new StockRow(r.Id, r.Product, r.Name, r.Sku, r.OnHand, r.Reserved, r.Damaged, r.LowStockAt, r.CostPrice, r.Price))];
    }

    public async Task<ReportTable> ReportAsync(string kind, DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
    {
        if (!Kinds.TryGetValue(kind, out var title))
        {
            throw new ShopRuleException("There is no such report.");
        }

        var (start, end) = Span(from, to);
        ReportTable Table(string[] columns, IEnumerable<object?[]> rows, string? note = null) => new(kind, title, columns, [.. rows], note);
        var sales = db.OrderItems.AsNoTracking().Where(i => db.Orders.Any(o => o.Id == i.OrderId && o.ConfirmedAt >= start && o.ConfirmedAt < end && o.Status != OrderStatus.Cancelled));
        switch (kind)
        {
            case "sales":
                var orders = await db.Orders.AsNoTracking().Where(o => o.ConfirmedAt >= start && o.ConfirmedAt < end).Select(o => new { At = o.ConfirmedAt!.Value, o.Paid, o.Refunded, o.Discount, o.Shipping, o.Tax }).ToListAsync(cancellationToken);
                return Table(["Day", "Orders", "Paid ₹", "Discounts ₹", "Delivery ₹", "Tax inside ₹", "Sent back ₹"], orders.GroupBy(o => DateOnly.FromDateTime(o.At.ToOffset(India).DateTime)).OrderBy(g => g.Key)
                    .Select(g => new object?[] { g.Key, g.Count(), g.Sum(o => o.Paid), g.Sum(o => o.Discount), g.Sum(o => o.Shipping), g.Sum(o => o.Tax), g.Sum(o => o.Refunded) }), "Money sent back is shown on the day of the order.");
            case "products" or "fast":
                var sold = await sales.GroupBy(i => new { i.Name, i.VariantName, i.Sku }).Select(g => new { g.Key, Pieces = g.Sum(i => i.Quantity), Money = g.Sum(i => i.Total), Cost = g.Sum(i => (i.UnitCost ?? 0) * i.Quantity) }).ToListAsync(cancellationToken);
                return Table(["Product", "Variant", "SKU", "Pieces", "Sales ₹", "Cost ₹"], (kind == "fast" ? sold.OrderByDescending(s => s.Pieces).Take(50) : sold.OrderByDescending(s => s.Money)).Select(s => new object?[] { s.Key.Name, s.Key.VariantName, s.Key.Sku, s.Pieces, s.Money, s.Cost }), "Without cancelled orders.");
            case "slow":
                var pieces = await sales.Where(i => i.VariantId != null).GroupBy(i => i.VariantId!.Value).Select(g => new { g.Key, Pieces = g.Sum(i => i.Quantity) }).ToDictionaryAsync(g => g.Key, g => g.Pieces, cancellationToken);
                return Table(["Product", "Variant", "SKU", "On the shelf", "Sold in this time"], (await StockAsync(cancellationToken)).Where(s => s.OnHand > 0).OrderBy(s => pieces.GetValueOrDefault(s.Id)).ThenByDescending(s => s.OnHand).Take(50).Select(s => new object?[] { s.Name, s.Variant, s.Sku, s.OnHand, pieces.GetValueOrDefault(s.Id) }));
            case "stock" or "low" or "out":
                var stock = await StockAsync(cancellationToken);
                return Table(["Product", "Variant", "SKU", "On the shelf", "Kept for orders", "Free", "Damaged", "Warn at"], stock.Where(s => kind == "stock" || (kind == "out" ? s.Free <= 0 : s.Free > 0 && s.Free <= s.LowAt)).Select(s => new object?[] { s.Name, s.Variant, s.Sku, s.OnHand, s.Reserved, s.Free, s.Damaged, s.LowAt }));
            case "damaged":
                return Table(["Product", "Variant", "SKU", "Damaged pieces", "Cost ₹"], (await StockAsync(cancellationToken)).Where(s => s.Damaged > 0).Select(s => new object?[] { s.Name, s.Variant, s.Sku, s.Damaged, s.Cost is { } c ? c * s.Damaged : null }));
            case "value":
                return Table(["Product", "Variant", "SKU", "Pieces", "Cost of one ₹", "Value at cost ₹", "Value at price ₹"], (await StockAsync(cancellationToken)).Where(s => s.OnHand > 0).Select(s => new object?[] { s.Name, s.Variant, s.Sku, s.OnHand, s.Cost, s.Cost is { } c ? c * s.OnHand : null, s.Price * s.OnHand }), "The cost is the newest one: from the last goods received, or typed on the product.");
            case "moves":
                var moves = await db.StockMoves.AsNoTracking().Where(m => m.At >= start && m.At < end).OrderByDescending(m => m.At).Take(5000).Select(m => new { m.At, Product = m.Variant!.Product!.Name, m.Variant.Name, m.Variant.Sku, m.Type, m.Before, m.Change, m.After, m.Reference, m.By, m.Remarks }).ToListAsync(cancellationToken);
                return Table(["Time", "Product", "Variant", "SKU", "What", "Before", "Change", "After", "For", "By", "Remarks"], moves.Select(m => new object?[] { Local(m.At), m.Product, m.Name, m.Sku, m.Type.ToString(), m.Before, m.Change, m.After, m.Reference, m.By, m.Remarks }));
            case "refunds":
                var refunds = await db.Refunds.AsNoTracking().Where(r => r.CreatedAt >= start && r.CreatedAt < end).OrderByDescending(r => r.CreatedAt).Select(r => new { r.CreatedAt, Order = db.Orders.Where(o => o.Id == r.OrderId).Select(o => o.Number).First(), r.Amount, r.Status, r.Reason, r.By }).ToListAsync(cancellationToken);
                return Table(["Time", "Order", "Amount ₹", "Status", "Why", "By"], refunds.Select(r => new object?[] { Local(r.CreatedAt), r.Order, r.Amount, r.Status.ToString(), r.Reason, r.By }));
            case "coupons":
                var coupons = await db.CouponUses.AsNoTracking().Where(u => !u.Cancelled && u.At >= start && u.At < end).Join(db.Orders, u => u.OrderId, o => o.Id, (u, o) => new { o.CouponCode, o.Discount, o.Total }).GroupBy(x => x.CouponCode).Select(g => new { g.Key, Count = g.Count(), Discount = g.Sum(x => x.Discount), Total = g.Sum(x => x.Total) }).ToListAsync(cancellationToken);
                return Table(["Code", "Orders", "Discount ₹", "Order value ₹"], coupons.OrderByDescending(c => c.Count).Select(c => new object?[] { c.Key, c.Count, c.Discount, c.Total }));
            case "suppliers":
                var purchases = await db.PurchaseOrders.AsNoTracking().Include(p => p.Items).Include(p => p.Payments).Include(p => p.Supplier).Where(p => p.CreatedAt >= start && p.CreatedAt < end && p.Status != PurchaseOrderStatus.Draft && p.Status != PurchaseOrderStatus.Cancelled).ToListAsync(cancellationToken);
                return Table(["Supplier", "Orders", "Ordered ₹", "Paid ₹", "Still to pay ₹"], purchases.GroupBy(p => p.Supplier!.Name).OrderBy(g => g.Key).Select(g => new object?[] { g.Key, g.Count(), g.Sum(p => p.Total), g.Sum(p => p.Payments.Sum(x => x.Amount)), g.Sum(p => p.Total - p.Payments.Sum(x => x.Amount)) }));
            default: // tax
                var invoices = await db.Invoices.AsNoTracking().Where(i => i.IssuedAt >= start && i.IssuedAt < end).OrderBy(i => i.IssuedAt).ToListAsync(cancellationToken);
                return Table(["Number", "Date", "Kind", "Order", "Buyer GSTIN", "Place of supply", "HSN", "Rate %", "Taxable ₹", "CGST ₹", "SGST ₹", "IGST ₹"], invoices.SelectMany(i =>
                {
                    var paper = InvoiceService.Read(i);
                    var sign = i.Kind == InvoiceKind.CreditNote ? -1 : 1;
                    return paper.Lines.GroupBy(l => (l.Hsn, l.Rate)).Select(g => new object?[] { i.Number, Local(i.IssuedAt)[..10], i.Kind == InvoiceKind.Invoice ? "Invoice" : "Credit note", paper.OrderNumber, paper.BuyerGstin, paper.PlaceOfSupply, g.Key.Hsn, g.Key.Rate, sign * g.Sum(l => l.Taxable), sign * g.Sum(l => l.Cgst), sign * g.Sum(l => l.Sgst), sign * g.Sum(l => l.Igst) });
                }), "Give this to your accountant. Credit notes count as minus.");
        }
    }

    /// <summary>The table as CSV. A cell that a spreadsheet would run as a formula is made harmless.</summary>
    public static byte[] Csv(ReportTable table)
    {
        var text = new StringBuilder().AppendJoin(',', table.Columns.Select(Cell)).Append("\r\n");
        foreach (var row in table.Rows)
        {
            text.AppendJoin(',', row.Select(Cell)).Append("\r\n");
        }

        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(text.ToString())];
    }

    private static string Cell(object? value)
    {
        var text = value switch { null => "", DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), IFormattable f => f.ToString(null, CultureInfo.InvariantCulture), _ => value.ToString() ?? "" };
        if (value is string && text.Length > 0 && "=+-@\t\r".Contains(text[0], StringComparison.Ordinal))
        {
            text = "'" + text;
        }

        return text.AsSpan().IndexOfAny(",\"\r\n") >= 0 ? $"\"{text.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : text;
    }

    private static string Local(DateTimeOffset at) => at.ToOffset(India).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}
