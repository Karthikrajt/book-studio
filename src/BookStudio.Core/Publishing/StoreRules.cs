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

    /// <summary>Kinds of book whose listings always stop as drafts on this store, whatever the owner's settings say.</summary>
    public List<BookStudio.Core.Books.BookType> KeepAsDraft { get; set; } = [];

    /// <summary>What the store charges in US dollars to put one listing on sale.</summary>
    public decimal ListingFeeUsd { get; set; }

    /// <summary>The biggest digital file the store takes, in MB. Zero means no limit.</summary>
    public int MaxFileMegabytes { get; set; }

    /// <summary>Whether the app sells <paramref name="format"/> on this store. No list means every format.</summary>
    public bool Offers(BookFormat format) => Formats.Count == 0 || Formats.Contains(format);

    /// <summary>What the store keeps from a sale, per format. A format without a row has no profit figure.</summary>
    public List<StoreFees> Fees { get; set; } = [];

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

    /// <summary>The store's listing limits (title, keywords, description, price). Defaults are generous; the real
    /// numbers come from configuration.</summary>
    public ListingLimits Listing { get; set; } = new();
}

/// <summary>A store's limits on a listing. Zero means no limit.</summary>
public sealed class ListingLimits
{
    /// <summary>Title and subtitle together.</summary>
    public int MaxTitleLength { get; set; }

    /// <summary>Exactly this many keywords when <see cref="ExactKeywords"/>, otherwise at most.</summary>
    public int Keywords { get; set; } = 7;

    public bool ExactKeywords { get; set; }

    public int MaxKeywordLength { get; set; }

    public int MaxDescriptionLength { get; set; }

    public decimal MinPrice { get; set; }

    public decimal MaxPrice { get; set; }
}

/// <summary>Checks a listing against its store's limits before Gate 3 can approve it.</summary>
public static class ListingRules
{
    public static List<string> Problems(Listing listing, StoreRule rule)
    {
        var limits = rule.Listing;
        var problems = new List<string>();
        var title = listing.Title.Length + (listing.Subtitle?.Length ?? 0);
        if (listing.Title.Trim().Length == 0)
        {
            problems.Add("The title is empty.");
        }

        if (limits.MaxTitleLength > 0 && title > limits.MaxTitleLength)
        {
            problems.Add($"Title and subtitle are {title} characters; {rule.Store} allows {limits.MaxTitleLength}.");
        }

        if (limits.ExactKeywords && listing.Keywords.Count != limits.Keywords)
        {
            problems.Add($"{rule.Store} needs exactly {limits.Keywords} keywords ({listing.Keywords.Count} given).");
        }
        else if (limits.Keywords > 0 && listing.Keywords.Count > limits.Keywords)
        {
            problems.Add($"{rule.Store} allows at most {limits.Keywords} keywords ({listing.Keywords.Count} given).");
        }

        if (limits.MaxKeywordLength > 0)
        {
            problems.AddRange(listing.Keywords.Where(k => k.Length > limits.MaxKeywordLength)
                .Select(k => $"Keyword \"{k}\" is {k.Length} characters; {rule.Store} allows {limits.MaxKeywordLength}."));
        }

        if (limits.MaxDescriptionLength > 0 && listing.Description.Length > limits.MaxDescriptionLength)
        {
            problems.Add($"The description is {listing.Description.Length} characters; {rule.Store} allows {limits.MaxDescriptionLength}.");
        }

        if (limits.MinPrice > 0 && listing.Price < limits.MinPrice)
        {
            problems.Add($"The price is below {rule.Store}'s minimum of {limits.MinPrice:0.00} {listing.Currency}.");
        }

        if (limits.MaxPrice > 0 && listing.Price > limits.MaxPrice)
        {
            problems.Add($"The price is above {rule.Store}'s maximum of {limits.MaxPrice:0.00} {listing.Currency}.");
        }

        return problems;
    }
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
