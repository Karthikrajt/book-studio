using BookStudio.Core.Books;

namespace BookStudio.Core.Ai;

/// <summary>A picture that the drawing service's own safety filter refused because of what it was asked to show. The same
/// request is never sent again by the app itself: the owner reads what was refused and changes the description.</summary>
public static class PictureRefusal
{
    /// <summary>The work on a book stops when this many of its pages are refused, so that a whole book of descriptions the
    /// service doesn't accept is not sent to it one after the other.</summary>
    public const int MaxPages = 3;

    /// <summary>The words that every note about such a refusal has.</summary>
    public const string Words = "safety filter of the drawing service refused";

    /// <summary>True when the service's error is about the content of the request, not about the key, the model or the money.</summary>
    public static bool IsRefusal(string? problem) => problem is not null
        && (problem.Contains("safety system", StringComparison.OrdinalIgnoreCase)
            || problem.Contains("moderation_blocked", StringComparison.OrdinalIgnoreCase)
            || problem.Contains("content_policy_violation", StringComparison.OrdinalIgnoreCase));

    /// <summary>True when a book's note says that it stopped for this reason, so its settings and key are fine.</summary>
    public static bool IsNote(string? note) => note?.Contains(Words, StringComparison.Ordinal) == true;

    /// <summary>The pages that have no picture because it was refused, in order.</summary>
    public static IReadOnlyList<Page> Pages(BookVersion? version) =>
        [.. (version?.Pages ?? []).Where(p => p.ImageAssetId is null && p.Checks.Any(c => c.Name == PageCheck.Refused)).OrderBy(p => p.Number)];

    /// <summary>Marks a page, so its request is not sent again until the owner says so.</summary>
    public static void Mark(Page page, string reason)
    {
        Clear(page);
        page.Checks = [.. page.Checks, new PageCheck { Name = PageCheck.Refused, Passed = false, Detail = reason }];
    }

    /// <summary>The owner changed the description or asked to try again.</summary>
    public static void Clear(Page page)
    {
        if (page.Checks.Any(c => c.Name == PageCheck.Refused))
        {
            page.Checks = [.. page.Checks.Where(c => c.Name != PageCheck.Refused)];
        }
    }

    /// <summary>"page 7" or "pages 7, 9 and 12".</summary>
    public static string PageList(IReadOnlyList<int> numbers) => numbers.Count == 1
        ? $"page {numbers[0]}"
        : $"pages {string.Join(", ", numbers.SkipLast(1))} and {numbers[^1]}";
}
