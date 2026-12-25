using System.Globalization;
using BookStudio.Core.Books;

namespace BookStudio.Core.Planning;

/// <summary>The planner's limits and festival calendar ("Planner" in configuration).</summary>
public sealed class PlannerOptions
{
    /// <summary>The planner stops suggesting while this many proposals wait for the owner.</summary>
    public int MaxWaiting { get; set; } = 2;

    /// <summary>A festival is worth a new book when it is this many weeks away: later than the store's review, and
    /// not so early that nobody is looking.</summary>
    public int FromWeeksAhead { get; set; } = 5;
    public int ToWeeksAhead { get; set; } = 14;

    /// <summary>Copies sold within <see cref="SalesDays"/> that make a book worth a follow-up.</summary>
    public int GrowAtUnits { get; set; } = 5;
    public int SalesDays { get; set; } = 90;
    public int RememberSkippedDays { get; set; } = 180;

    /// <summary>No new book is suggested on Mondays when the next free paperback slot is further away than this.</summary>
    public int MaxSlotWaitDays { get; set; } = 28;

    public List<BookType> Types { get; set; } = [];
    public List<Occasion> Occasions { get; set; } = [];
}

/// <summary>A festival or season people buy children's books for.</summary>
public sealed class Occasion
{
    public string Name { get; set; } = "";

    /// <summary>The same day each year, as "MM-dd".</summary>
    public string? EveryYear { get; set; }

    /// <summary>For festivals that move: one date per year.</summary>
    public List<DateOnly> Dates { get; set; } = [];

    /// <summary>The next date on or after <paramref name="day"/>, or null when none is known.</summary>
    public DateOnly? Next(DateOnly day)
    {
        if (EveryYear is { Length: > 0 } fixedDay)
        {
            var thisYear = DateOnly.ParseExact($"{day.Year:0000}-{fixedDay}", "yyyy-MM-dd", CultureInfo.InvariantCulture);
            return thisYear >= day ? thisYear : thisYear.AddYears(1);
        }

        return Dates.Where(d => d >= day).Order().Select(d => (DateOnly?)d).FirstOrDefault();
    }
}

public enum BookAdvice
{
    /// <summary>Too early to say.</summary>
    Wait,

    /// <summary>It sells: make another in the same series.</summary>
    MakeAnother,

    /// <summary>Nothing sold in the whole period: change the cover, title or price.</summary>
    Rework,
}

/// <summary>What the sales of the live books say about the next step.</summary>
public static class IncomeRules
{
    public static BookAdvice Advise(int unitsInPeriod, int daysLive, PlannerOptions options) =>
        unitsInPeriod >= options.GrowAtUnits ? BookAdvice.MakeAnother
        : unitsInPeriod == 0 && daysLive >= options.SalesDays ? BookAdvice.Rework
        : BookAdvice.Wait;

    /// <summary>The festivals close enough to make a book for, nearest first.</summary>
    public static IReadOnlyList<(string Name, DateOnly Date)> Upcoming(PlannerOptions options, DateOnly today)
    {
        var from = today.AddDays(options.FromWeeksAhead * 7);
        var to = today.AddDays(options.ToWeeksAhead * 7);
        return [.. options.Occasions
            .Select(o => (o.Name, Date: o.Next(from)))
            .Where(o => o.Date <= to)
            .Select(o => (o.Name, o.Date!.Value))
            .OrderBy(o => o.Item2)];
    }

    /// <summary>The first year in which a moving festival has no date yet.</summary>
    public static int? DatesMissingFrom(PlannerOptions options) =>
        options.Occasions.Where(o => string.IsNullOrEmpty(o.EveryYear)).Select(o => (int?)(o.Dates.Count == 0 ? 0 : o.Dates.Max().Year + 1)).Min();
}
