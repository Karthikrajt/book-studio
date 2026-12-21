using System.Globalization;
using System.Text.Json.Nodes;
using BookStudio.Core.Common;
using BookStudio.Core.Money;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BookStudio.Infrastructure.Publishing;

/// <summary>Imports paid Etsy orders as <see cref="Sale"/> rows, one per order line, linked to the book whose
/// Etsy listing was sold. Runs every morning and from Settings. Each order line is saved once (by its Etsy
/// transaction id), so running it again never counts a sale twice. Revenue is the item price times the quantity,
/// before Etsy's fees and taxes.</summary>
public sealed class EtsySalesImporter(
    BookStudioDbContext db,
    EtsyConnection etsy,
    AiServiceCache ai,
    IOptions<EtsyOptions> options,
    TimeProvider clock,
    ILogger<EtsySalesImporter> logger)
{
    private const int PageSize = 100;
    private const int MaxPages = 50;

    /// <summary>Returns a plain-words summary of what was imported.</summary>
    public async Task<string> ImportAsync(CancellationToken cancellationToken = default)
    {
        if (await etsy.CredentialsAsync(cancellationToken) is not { } credentials)
        {
            return "Etsy isn't connected, so no sales were imported.";
        }

        var view = await etsy.GetAsync(cancellationToken);
        var now = clock.GetUtcNow();
        // A few days of overlap: orders can be paid a little after they are made.
        var since = view.LastSalesImportAt is { } last ? last.AddDays(-3) : now.AddDays(-Math.Clamp(options.Value.FirstImportDays, 1, 3650));
        var token = await etsy.AccessTokenAsync(credentials, cancellationToken);

        var books = await db.Listings.AsNoTracking()
            .Where(l => l.Store == Store.Etsy && l.StoreListingId != null)
            .Select(l => new { l.StoreListingId, l.BookId })
            .ToListAsync(cancellationToken);
        var bookByListing = books.GroupBy(b => b.StoreListingId!).ToDictionary(g => g.Key, g => g.First().BookId);

        var lines = new List<Sale>();
        for (var page = 0; page < MaxPages; page++)
        {
            var path = $"application/shops/{Uri.EscapeDataString(credentials.ShopId)}/receipts?was_paid=true&limit={PageSize}&offset={page * PageSize}"
                + $"&min_created={since.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)}";
            using var request = etsy.Request(HttpMethod.Get, path, token, credentials.ApiKeyHeader);
            var answer = await etsy.SendAsync(request, cancellationToken);
            var receipts = answer["results"] as JsonArray ?? [];
            foreach (var receipt in receipts.OfType<JsonObject>())
            {
                foreach (var line in (receipt["transactions"] as JsonArray ?? []).OfType<JsonObject>())
                {
                    if (Line(line, receipt, bookByListing) is { } sale)
                    {
                        lines.Add(sale);
                    }
                }
            }

            if (receipts.Count < PageSize)
            {
                break;
            }
        }

        var ids = lines.Select(l => l.StoreLineId!).Distinct().ToList();
        var known = await db.Sales.Where(s => s.Store == Store.Etsy && s.StoreLineId != null && ids.Contains(s.StoreLineId))
            .Select(s => s.StoreLineId!).ToListAsync(cancellationToken);
        var added = lines.Where(l => !known.Contains(l.StoreLineId!)).DistinctBy(l => l.StoreLineId).ToList();
        db.Sales.AddRange(added);
        var unmatched = added.Count(s => s.BookId is null);
        if (added.Count > 0)
        {
            db.Alerts.Add(new Alert
            {
                Level = AlertLevel.Info,
                At = now,
                Message = $"Etsy: {added.Sum(s => s.Units)} new sale(s) imported, ₹{added.Sum(s => s.RevenueInr):N0} before fees.",
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        var note = added.Count == 0
            ? "No new Etsy sales."
            : $"{added.Count} new order line(s) imported" + (unmatched > 0 ? $"; {unmatched} for listings not made in Book Studio." : ".");
        await etsy.NoteSalesImportAsync(note, cancellationToken);
        logger.LogInformation("Etsy sales import: {Added} new lines, {Unmatched} without a book", added.Count, unmatched);
        return note;
    }

    private Sale? Line(JsonObject line, JsonObject receipt, Dictionary<string, Guid> bookByListing)
    {
        var id = line["transaction_id"]?.ToString();
        var listingId = line["listing_id"]?.ToString() ?? "";
        if (string.IsNullOrEmpty(id) || id.Length > 64 || line["price"] is not JsonObject price)
        {
            return null;
        }

        var amount = Number(price["amount"]);
        var divisor = Number(price["divisor"]);
        var currency = (price["currency_code"]?.ToString() ?? "USD").ToUpperInvariant();
        var units = (int)Math.Max(1, Number(line["quantity"]));
        var revenue = Math.Round((divisor > 0 ? amount / divisor : amount) * units, 2);
        var seconds = (long)Number(line["paid_timestamp"] ?? receipt["created_timestamp"] ?? line["created_timestamp"]);
        var date = seconds > 0 ? DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime) : DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        return new Sale
        {
            BookId = bookByListing.TryGetValue(listingId, out var bookId) ? bookId : null,
            Store = Store.Etsy,
            StoreItemId = listingId,
            StoreLineId = id,
            Date = date,
            Units = units,
            Revenue = revenue,
            Currency = currency.Length == 3 ? currency : "USD",
            RevenueInr = SaleMoney.ToInr(revenue, currency, ai.Current.UsdToInr),
        };
    }

    private static decimal Number(JsonNode? node) =>
        node is not null && decimal.TryParse(node.ToString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var value) ? value : 0;
}
