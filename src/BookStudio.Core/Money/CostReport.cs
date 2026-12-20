using System.Text.RegularExpressions;

namespace BookStudio.Core.Money;

/// <summary>One line of the cost report: a group, how many calls, what they cost, and what was estimated.</summary>
public sealed record CostLine(string Name, int Calls, decimal Inr, decimal Usd, decimal EstimateUsd);

/// <summary>The AI cost report on the Money page: by operation, by model, estimate against actual, redraw (retry)
/// costs, and the average cost of a published book.</summary>
public sealed partial record CostReport(
    IReadOnlyList<CostLine> ByOperation,
    IReadOnlyList<CostLine> ByModel,
    decimal RedrawInr,
    decimal TotalInr,
    decimal TotalUsd,
    decimal EstimatedUsd,
    decimal? PerPublishedBookInr,
    int PublishedBooks)
{
    public const string AutomaticRedraw = " (automatic redraw)";
    public const string OwnerRedraw = " (your redraw)";

    /// <summary>The mark added to a drawing's cost purpose, so redraw costs can be counted.</summary>
    public static string RedrawMark(string? origin) => origin switch
    {
        "automatic" => AutomaticRedraw,
        "owner" => OwnerRedraw,
        _ => "",
    };

    /// <summary>"line art page 4 (your redraw)" → "line art page (your redraw)"; "character Dishu v2: front" →
    /// "character"; prompt tests keep their first part.</summary>
    public static string Operation(string purpose)
    {
        var text = purpose.Replace(" (reserved)", "", StringComparison.Ordinal);
        if (text.StartsWith("character ", StringComparison.Ordinal))
        {
            return text.EndsWith(" check", StringComparison.Ordinal) ? "character check" : "character picture";
        }

        var colon = text.IndexOf(':');
        if (colon > 0)
        {
            text = text[..colon];
        }

        return Digits().Replace(text, "").Trim();
    }

    /// <param name="costs">All cost rows in the period.</param>
    /// <param name="publishedBookIds">Books that reached the store (Live or in review), all time.</param>
    /// <param name="allCostsByBook">Every book's total AI cost (rupees), all time, for the per-published-book average.</param>
    public static CostReport Build(IReadOnlyList<Cost> costs, IReadOnlyCollection<Guid> publishedBookIds, IReadOnlyDictionary<Guid, decimal> allCostsByBook)
    {
        static List<CostLine> Group(IEnumerable<Cost> rows, Func<Cost, string> key) => rows.GroupBy(key)
            .Select(g => new CostLine(g.Key, g.Count(), g.Sum(c => c.AmountInr), g.Sum(c => c.AmountUsd), g.Sum(c => c.EstimateUsd ?? c.AmountUsd)))
            .OrderByDescending(l => l.Inr).ToList();

        var published = publishedBookIds.Where(allCostsByBook.ContainsKey).ToList();
        return new CostReport(
            Group(costs, c => Operation(c.Purpose)),
            Group(costs, c => string.IsNullOrWhiteSpace(c.Model) ? c.Service : $"{c.Provider} {c.Model}".Trim()),
            costs.Where(c => c.Purpose.Contains(AutomaticRedraw, StringComparison.Ordinal) || c.Purpose.Contains(OwnerRedraw, StringComparison.Ordinal)).Sum(c => c.AmountInr),
            costs.Sum(c => c.AmountInr),
            costs.Sum(c => c.AmountUsd),
            costs.Sum(c => c.EstimateUsd ?? c.AmountUsd),
            published.Count == 0 ? null : Math.Round(published.Average(id => allCostsByBook[id]), 2),
            publishedBookIds.Count);
    }

    [GeneratedRegex(@"\s*\d+")]
    private static partial Regex Digits();
}
