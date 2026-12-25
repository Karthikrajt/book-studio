using System.Globalization;
using System.Text.Json.Nodes;
using BookStudio.Core.Common;
using BookStudio.Core.Money;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BookStudio.Infrastructure.Publishing;

/// <summary>Reads new Gumroad sales and links them to their books. A sale is counted once, and a sale that was refunded
/// or charged back is not counted, also when that happened after it was imported. Nothing about the buyer is read.</summary>
public sealed class GumroadSalesImporter(BookStudioDbContext db, GumroadConnection gumroad, AiServiceCache ai, TimeProvider clock, ILogger<GumroadSalesImporter> logger)
{
    /// <summary>How far back each import looks, so that late refunds are seen.</summary>
    private const int DaysBack = 90;

    /// <summary>Gumroad gives 10 sales a page.</summary>
    private const int MaxPages = 500;

    /// <summary>Imports the sales and returns what happened in plain words.</summary>
    public async Task<string> ImportAsync(CancellationToken cancellationToken = default)
    {
        if (await gumroad.TokenAsync(cancellationToken) is not { } token)
        {
            return "Gumroad isn't connected, so no sales were imported.";
        }

        List<(string Id, string ProductId, Sale? Sale)> lines;
        try
        {
            lines = await ReadAsync(token, cancellationToken);
        }
        catch (Exception ex) when (GumroadConnection.IsStoreProblem(ex))
        {
            throw new InvalidOperationException($"Gumroad sales were not imported. {GumroadConnection.Plain(ex)}", ex);
        }

        var books = (await db.Listings.AsNoTracking().Where(l => l.Store == Store.Gumroad && l.StoreListingId != null)
            .Select(l => new { l.StoreListingId, l.BookId }).ToListAsync(cancellationToken))
            .GroupBy(l => l.StoreListingId!).ToDictionary(g => g.Key, g => g.First().BookId);
        var ids = lines.Select(l => l.Id).ToList();
        var known = await db.Sales.Where(s => s.Store == Store.Gumroad && s.StoreLineId != null && ids.Contains(s.StoreLineId))
            .ToDictionaryAsync(s => s.StoreLineId!, cancellationToken);
        var (added, removed) = (new List<Sale>(), 0);
        foreach (var (id, productId, sale) in lines)
        {
            if (sale is null)
            {
                if (known.TryGetValue(id, out var refunded))
                {
                    db.Sales.Remove(refunded);
                    removed++;
                }
            }
            else if (!known.ContainsKey(id))
            {
                sale.BookId = books.TryGetValue(productId, out var bookId) ? bookId : null;
                added.Add(sale);
            }
        }

        db.Sales.AddRange(added);
        if (added.Count > 0)
        {
            db.Alerts.Add(new Alert
            {
                Level = AlertLevel.Info,
                At = clock.GetUtcNow(),
                Message = $"Gumroad: {added.Sum(s => s.Units)} new sale(s) imported, ₹{added.Sum(s => s.RevenueInr):N0} before fees.",
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        var other = added.Count(s => s.BookId is null);
        var note = (added.Count == 0 ? "No new Gumroad sales." : $"{added.Count} new sale(s) imported{(other > 0 ? $"; {other} for products not made in Book Studio" : "")}.")
            + (removed > 0 ? $" {removed} refunded sale(s) taken out." : "");
        await gumroad.NoteSalesImportAsync(note, cancellationToken);
        logger.LogInformation("Gumroad sales import: {Added} added, {Removed} refunded, {Other} without a book", added.Count, removed, other);
        return note;
    }

    /// <summary>Every sale in the period; <c>Sale</c> is null when the money went back.</summary>
    private async Task<List<(string Id, string ProductId, Sale? Sale)>> ReadAsync(string token, CancellationToken cancellationToken)
    {
        var after = clock.GetUtcNow().AddDays(-DaysBack).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var lines = new Dictionary<string, (string Id, string ProductId, Sale? Sale)>();
        string? next = null;
        for (var page = 0; page < MaxPages; page++)
        {
            using var request = gumroad.Request(HttpMethod.Get, $"sales?after={after}" + (next is null ? "" : $"&page_key={Uri.EscapeDataString(next)}"), token);
            var answer = await gumroad.SendAsync(request, cancellationToken);
            foreach (var item in (answer["sales"] as JsonArray ?? []).OfType<JsonObject>())
            {
                if (item["id"]?.ToString() is { Length: > 0 and <= 64 } id)
                {
                    lines[id] = (id, item["product_id"]?.ToString() ?? "", Line(item, id));
                }
            }

            next = answer["next_page_key"]?.ToString();
            if (string.IsNullOrEmpty(next))
            {
                break;
            }
        }

        return [.. lines.Values];
    }

    private Sale? Line(JsonObject item, string id)
    {
        bool Yes(string field) => item[field]?.ToString() == "true";
        if (Yes("refunded") || (Yes("chargedback") && !Yes("dispute_won")))
        {
            return null;
        }

        // The price is the whole sale in cents. Book Studio's products are priced in dollars.
        var revenue = decimal.TryParse(item["price"]?.ToString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var cents) ? cents / 100 : 0;
        var units = int.TryParse(item["quantity"]?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var quantity) ? Math.Max(1, quantity) : 1;
        var at = DateTimeOffset.TryParse(item["created_at"]?.ToString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var created) ? created : clock.GetUtcNow();
        return new Sale
        {
            Store = Store.Gumroad,
            StoreItemId = item["product_id"]?.ToString() ?? "",
            StoreLineId = id,
            Date = DateOnly.FromDateTime(at.UtcDateTime),
            Units = units,
            Revenue = revenue,
            Currency = "USD",
            RevenueInr = SaleMoney.ToInr(revenue, "USD", ai.Current.UsdToInr),
        };
    }
}
