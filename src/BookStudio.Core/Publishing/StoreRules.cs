namespace BookStudio.Core.Publishing;

/// <summary>A store's limits, loaded from configuration ("Stores" section) so they change without code.</summary>
public sealed class StoreRule
{
    public Store Store { get; set; }

    /// <summary>New titles allowed per format per week. A missing format means no cap.</summary>
    public Dictionary<BookFormat, int> WeeklyCaps { get; set; } = [];

    /// <summary>The day the store's week starts (KDP: Sunday).</summary>
    public DayOfWeek WeekStartsOn { get; set; } = DayOfWeek.Sunday;

    /// <summary>The time the week resets, in UTC (KDP: 00:00).</summary>
    public TimeSpan WeekResetsAtUtc { get; set; } = TimeSpan.Zero;

    /// <summary>Whether the app can publish itself (Etsy API) or builds an upload pack for the owner (KDP).</summary>
    public bool HasApi { get; set; }

    /// <summary>Formats sold on this store.</summary>
    public List<BookFormat> Formats { get; set; } = [];

    /// <summary>The start of the store's week that <paramref name="at"/> falls in, in UTC.</summary>
    public DateTimeOffset WeekStart(DateTimeOffset at)
    {
        var utc = at.ToUniversalTime();
        var candidate = new DateTimeOffset(utc.Date, TimeSpan.Zero).Add(WeekResetsAtUtc);
        var daysBack = ((int)candidate.DayOfWeek - (int)WeekStartsOn + 7) % 7;
        candidate = candidate.AddDays(-daysBack);
        if (candidate > utc)
        {
            candidate = candidate.AddDays(-7);
        }

        return candidate;
    }

    public int? CapFor(BookFormat format) => WeeklyCaps.TryGetValue(format, out var cap) ? cap : null;
}

/// <summary>Finds publishing slots that never pass a store's weekly cap.</summary>
public static class PublishScheduler
{
    /// <summary>The earliest time at or after <paramref name="earliest"/> when one more title in
    /// <paramref name="format"/> fits under the store's cap.</summary>
    /// <param name="rule">The store's rules.</param>
    /// <param name="format">The format to publish.</param>
    /// <param name="earliest">No earlier than this.</param>
    /// <param name="alreadyScheduled">Times of titles already scheduled or published in this store and format.</param>
    public static DateTimeOffset NextSlot(
        StoreRule rule, BookFormat format, DateTimeOffset earliest, IEnumerable<DateTimeOffset> alreadyScheduled)
    {
        var cap = rule.CapFor(format);
        if (cap is null)
        {
            return earliest;
        }

        if (cap <= 0)
        {
            throw new InvalidOperationException($"{rule.Store} allows no new {format} titles.");
        }

        var taken = alreadyScheduled.Select(rule.WeekStart).GroupBy(w => w).ToDictionary(g => g.Key, g => g.Count());
        var week = rule.WeekStart(earliest);
        var slot = earliest;
        for (var i = 0; i < 520; i++)
        {
            if (taken.GetValueOrDefault(week) < cap)
            {
                return slot;
            }

            week = week.AddDays(7);
            slot = week;
        }

        throw new InvalidOperationException("No publishing slot found in the next 10 years.");
    }
}
