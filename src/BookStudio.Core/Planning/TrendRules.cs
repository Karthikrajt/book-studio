using System.Text.RegularExpressions;
using BookStudio.Core.Books;

namespace BookStudio.Core.Planning;

/// <summary>The limits of the daily topic search ("Trends" in configuration).</summary>
public sealed class TrendOptions
{
    /// <summary>No search is paid for while this many topics wait for the owner.</summary>
    public int MaxWaiting { get; set; } = 3;

    /// <summary>A topic counts only when this many different websites write about it.</summary>
    public int MinWebsites { get; set; } = 2;

    /// <summary>Days for the store's review, after the next free slot.</summary>
    public int ReviewDays { get; set; } = 7;

    /// <summary>Weeks a topic must still be wanted once the book is on sale.</summary>
    public int SellingWeeks { get; set; } = 4;
    public int RememberDays { get; set; } = 180;

    /// <summary>What a copy must earn in at least one store.</summary>
    public decimal MinProfitInr { get; set; } = 100;

    /// <summary>Sizes that stay inside the spending limits per book.</summary>
    public int Drawings { get; set; } = 22;
    public int StoryPages { get; set; } = 16;
    public List<BookType> Types { get; set; } = [];

    public int PagesFor(BookType type) => type is BookType.PictureStory or BookType.Comic ? StoryPages : Drawings;
}

/// <summary>Decides whether a topic from the web is worth a book. No AI is involved.</summary>
public static partial class TrendRules
{
    private static readonly TimeSpan India = new(5, 30, 0);

    private static readonly HashSet<string> Filler = new(StringComparer.Ordinal)
    {
        "a", "an", "the", "of", "in", "on", "for", "and", "to", "with", "at", "book", "books", "kids", "children", "total", "annual", "day", "new",
        "january", "february", "march", "april", "may", "june", "july", "august", "september", "october", "november", "december",
    };

    public static DateOnly DayInIndia(DateTimeOffset now) => DateOnly.FromDateTime(now.ToOffset(India).DateTime);

    /// <summary>The first day a topic may end: after the next free slot, the store's review and some weeks on sale.</summary>
    public static DateOnly MustLastUntil(DateTimeOffset nextSlot, TrendOptions options) =>
        DateOnly.FromDateTime(nextSlot.UtcDateTime).AddDays(options.ReviewDays + options.SellingWeeks * 7);

    /// <summary>Why the topic can't be used, in plain words, or null when it can.</summary>
    /// <param name="used">Topics suggested not long ago.</param>
    /// <param name="bestProfitInr">What a copy earns in its best store, or null when that isn't known.</param>
    public static string? Refuse(TrendTopic topic, DateOnly mustLastUntil, IEnumerable<string> used, decimal? bestProfitInr, TrendOptions options)
    {
        var websites = topic.Pages.Select(p => Website(p.Url)).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).Count();
        return websites < options.MinWebsites ? $"found on {websites} of the {options.MinWebsites} websites it needs"
            : topic.Until is { } until && until < mustLastUntil ? "over too soon to print and sell a book"
            : used.Any(u => SameTopic(u, topic.Topic)) ? "used or suggested not long ago"
            : bestProfitInr is null ? "what a copy earns is not known"
            : bestProfitInr < options.MinProfitInr ? $"earns less than ₹{options.MinProfitInr:0} a copy"
            : null;
    }

    /// <summary>The same subject in other words: all important words of the shorter one are in the other.</summary>
    public static bool SameTopic(string a, string b)
    {
        var first = Words(a);
        var second = Words(b);
        if (first.Count == 0 || second.Count == 0)
        {
            return string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        // One shared word, such as "space", isn't enough to call two longer topics the same.
        return first.SetEquals(second) || (Math.Min(first.Count, second.Count) >= 2 && (first.IsSubsetOf(second) || second.IsSubsetOf(first)));
    }

    /// <summary>The website of an address without its sub-domains, so two pages of one site count once.</summary>
    public static string? Website(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http"))
        {
            return null;
        }

        var parts = uri.Host.ToLowerInvariant().Split('.');
        // "bbc.co.uk" has a name before a two-part ending; "bbc.com" doesn't.
        var keep = parts.Length > 2 && parts[^1].Length == 2 && parts[^2].Length <= 3 ? 3 : 2;
        return string.Join('.', parts.TakeLast(keep));
    }

    private static HashSet<string> Words(string text) =>
        [.. Word().Matches(text.ToLowerInvariant()).Select(m => m.Value).Where(w => !Filler.Contains(w)).Select(w => w.Length > 3 ? w.TrimEnd('s') : w)];

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex Word();
}
