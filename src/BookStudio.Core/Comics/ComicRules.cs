using System.Text.RegularExpressions;
using BookStudio.Core.Books;

namespace BookStudio.Core.Comics;

/// <summary>The rules of comic story books (Phase 22): page counts, word limits by age, the cast, the print size
/// and where bubbles may go.</summary>
public static partial class ComicRules
{
    public const int MinPages = 12;
    public const int MaxPages = 24;
    public const int DefaultPages = 16;

    public const string Left = "left";
    public const string Centre = "centre";
    public const string Right = "right";

    /// <summary>The nine places a bubble can be moved to.</summary>
    public static readonly IReadOnlyList<string> Places =
        ["top-left", "top", "top-right", "middle-left", "middle", "middle-right", "bottom-left", "bottom", "bottom-right"];

    /// <summary>Title page, copyright, "Meet the characters".</summary>
    public const int FrontMatterPages = 3;

    /// <summary>"The End", "Make your own comic", talk questions, "This book helps kids".</summary>
    public const int BackMatterPages = 4;

    /// <summary>KDP 8.5 × 11 in, premium colour, with bleed.</summary>
    public const double TrimWidth = 8.5;
    public const double TrimHeight = 11;
    public const double Bleed = 0.125;
    public const double PageWidthWithBleed = TrimWidth + Bleed;
    public const double PageHeightWithBleed = TrimHeight + 2 * Bleed;

    /// <summary>The panels stay inside KDP's safe area: this far from the page's edge (bleed included).</summary>
    public const double Margin = 0.6;

    /// <summary>The drawing area's width over its height, where the panels sit.</summary>
    public static double AreaAspect => (PageWidthWithBleed - 2 * Margin) / (PageHeightWithBleed - 2 * Margin);

    /// <summary>The full cover: back, premium-colour spine and front, with bleed all round.</summary>
    public static (double Width, double Height) CoverSize(int interiorPages) =>
        (2 * TrimWidth + StoryRules.SpineWidth(interiorPages) + 2 * Bleed, TrimHeight + 2 * Bleed);

    public static int ClampPages(int pages) => Math.Clamp(pages, MinPages, MaxPages);

    /// <summary>All interior pages: front and back matter, an even count, at least KDP's 24.</summary>
    public static int InteriorPages(int comicPages)
    {
        var used = FrontMatterPages + comicPages + BackMatterPages;
        var total = Math.Max(used, PrintSpec.MinPages);
        return total + total % 2;
    }

    /// <summary>The word limits for one age band (Settings → Book defaults → Comic word limits).</summary>
    public sealed record Limits
    {
        public Limits()
        {
        }

        public Limits(int panels, int bubblesPerPanel, int wordsPerBubble, int wordsPerNarration)
        {
            Panels = panels;
            BubblesPerPanel = bubblesPerPanel;
            WordsPerBubble = wordsPerBubble;
            WordsPerNarration = wordsPerNarration;
        }

        /// <summary>Most panels on a page (1 to 4).</summary>
        public int Panels { get; set; } = 3;

        /// <summary>Most speech bubbles in one panel (0 to 3).</summary>
        public int BubblesPerPanel { get; set; } = 1;

        /// <summary>Most words in one bubble (3 to 40).</summary>
        public int WordsPerBubble { get; set; } = 10;

        /// <summary>Most words in one narration box (3 to 50).</summary>
        public int WordsPerNarration { get; set; } = 12;

        /// <summary>What is wrong with these limits, in plain words, or null.</summary>
        public string? Problem(string band)
        {
            if (Panels is < 1 or > 4)
            {
                return $"{band}: panels per page must be 1 to 4.";
            }

            if (BubblesPerPanel is < 0 or > 3)
            {
                return $"{band}: bubbles per panel must be 0 to 3.";
            }

            if (WordsPerBubble is < 3 or > 40)
            {
                return $"{band}: words per bubble must be 3 to 40.";
            }

            return WordsPerNarration is < 3 or > 50 ? $"{band}: words per narration box must be 3 to 50." : null;
        }
    }

    /// <summary>The word limits for each age band; the owner can change them in Settings.</summary>
    public sealed record LimitTable
    {
        /// <summary>Books whose ages end at 6 or below.</summary>
        public Limits UpToSix { get; set; } = new(3, 1, 10, 12);

        /// <summary>Books whose ages end at 7 or 8.</summary>
        public Limits UpToEight { get; set; } = new(4, 2, 15, 20);

        /// <summary>Older readers.</summary>
        public Limits Older { get; set; } = new(4, 3, 20, 25);

        public string? Problem() =>
            (UpToSix ?? new()).Problem("Ages up to 6") ?? (UpToEight ?? new()).Problem("Ages 7 to 8") ?? (Older ?? new()).Problem("Ages 9 and up");
    }

    /// <summary>The word limits for an age range, from the owner's table (or the starting one).</summary>
    public static Limits LimitsFor(string? ageRange, LimitTable? table = null)
    {
        table ??= new LimitTable();
        return StoryRules.AgeTop(ageRange) switch
        {
            <= 6 => table.UpToSix ?? new LimitTable().UpToSix,
            <= 8 => table.UpToEight ?? new LimitTable().UpToEight,
            _ => table.Older ?? new LimitTable().Older,
        };
    }

    /// <summary>Every bubble and narration box is short enough for the age range, and the page has words.</summary>
    public static PageCheck CheckWords(ComicPageSpec spec, string? ageRange, LimitTable? table = null)
    {
        var limits = LimitsFor(ageRange, table);
        var problems = new List<string>();
        if (!spec.AllWords().Any())
        {
            problems.Add("The page has no words");
        }

        if (spec.Panels.Count > limits.Panels)
        {
            problems.Add($"{spec.Panels.Count} panels (up to {limits.Panels})");
        }

        for (var i = 0; i < spec.Panels.Count; i++)
        {
            var panel = spec.Panels[i];
            if (panel.Bubbles.Count > limits.BubblesPerPanel)
            {
                problems.Add($"panel {i + 1} has {panel.Bubbles.Count} bubbles (up to {limits.BubblesPerPanel})");
            }

            foreach (var bubble in panel.Bubbles.Where(b => StoryRules.WordCount(b.Words) > limits.WordsPerBubble))
            {
                problems.Add($"panel {i + 1}: {bubble.Speaker}'s bubble has {StoryRules.WordCount(bubble.Words)} words (up to {limits.WordsPerBubble})");
            }

            if (StoryRules.WordCount(panel.Narration) > limits.WordsPerNarration)
            {
                problems.Add($"panel {i + 1}: the narration has {StoryRules.WordCount(panel.Narration)} words (up to {limits.WordsPerNarration})");
            }
        }

        return new PageCheck
        {
            Name = "Words fit the age",
            Passed = problems.Count == 0,
            Detail = problems.Count == 0 ? $"{spec.AllWords().Sum(StoryRules.WordCount)} words in {spec.Panels.Count} panels, right for ages {ageRange}" : string.Join("; ", problems),
        };
    }

    /// <summary>The cast check over the whole comic. With Dishu and Ruva each must speak at least once; with the
    /// story's own characters neither may appear anywhere.</summary>
    public static PageCheck CheckCast(IEnumerable<ComicPageSpec> pages, IReadOnlyList<string> heroNames, bool ownCast)
    {
        var all = pages.ToList();
        if (ownCast)
        {
            var text = string.Join(" ", all.Select(p => p.Scenes() + " " + p.PlainText()));
            var found = heroNames.Where(n => System.Text.RegularExpressions.Regex.IsMatch(text, $@"\b{System.Text.RegularExpressions.Regex.Escape(n)}\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)).ToList();
            return new PageCheck
            {
                Name = "Heroes in the story",
                Passed = found.Count == 0,
                Detail = found.Count == 0 ? "The comic has its own characters" : $"This comic has its own characters, but the story uses {string.Join(" and ", found)}",
            };
        }

        var speakers = all.SelectMany(p => p.Panels).SelectMany(p => p.Bubbles).Select(b => b.Speaker).ToList();
        var silent = heroNames.Where(n => !speakers.Any(s => s.Contains(n, StringComparison.OrdinalIgnoreCase))).ToList();
        return new PageCheck
        {
            Name = "Heroes in the story",
            Passed = silent.Count == 0,
            Detail = silent.Count == 0 ? $"{string.Join(" and ", heroNames)} both speak" : $"Never speaks: {string.Join(", ", silent)}",
        };
    }

    /// <summary>What stands before a colon at the start of a bubble or caption, such as "Mother" in "Mother: Come here!", in any
    /// script; null when there is nothing. At most three words, so a sentence with a colon is not one.</summary>
    public static string? Label(string? words) => LabelInFront().Match(words ?? "") is { Success: true } match ? match.Groups["label"].Value : null;

    /// <summary>The comic without the speakers' names that the AI wrote in front of their words: the app already knows who
    /// speaks, and the name would be printed in the bubble. A label is a name when it is the speaker's own or stands in front of
    /// three lines or more, so "Look: a mango!" stays.</summary>
    public static List<ComicPageSpec> WithoutLabels(IReadOnlyList<ComicPageSpec> pages)
    {
        var often = pages.SelectMany(p => p.AllWords()).Select(Label).OfType<string>().GroupBy(l => l, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() >= 3).Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        string Clean(string words, string? speaker) =>
            Label(words) is { } label && (often.Contains(label) || label.Equals(speaker?.Trim(), StringComparison.OrdinalIgnoreCase)) ? LabelInFront().Replace(words, "") : words;
        return [.. pages.Select(page => page with
        {
            Panels = [.. page.Panels.Select(p => p with
            {
                Narration = p.Narration is { } narration ? Clean(narration, null) : null,
                Bubbles = [.. p.Bubbles.Select(b => b with { Words = Clean(b.Words, b.Speaker) })],
            })],
        })];
    }

    [GeneratedRegex(@"^\s*[\[(]?(?<label>[\p{L}][\p{L}\p{M}.'’-]*(?: [\p{L}][\p{L}\p{M}.'’-]*){0,2})[\])]?\s*[:：]\s*(?=\S)", RegexOptions.CultureInvariant)]
    private static partial Regex LabelInFront();

    /// <summary>"left", "centre" or "right"; anything else is "centre".</summary>
    public static string Side(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "left" => Left,
        "right" => Right,
        _ => Centre,
    };

    /// <summary>A known place, or null.</summary>
    public static string? Place(string? value) =>
        Places.FirstOrDefault(p => string.Equals(p, value?.Trim(), StringComparison.OrdinalIgnoreCase));
}
