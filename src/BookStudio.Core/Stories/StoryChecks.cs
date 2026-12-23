using System.Globalization;
using System.Text.RegularExpressions;
using BookStudio.Core.Books;
using BookStudio.Core.Comics;

namespace BookStudio.Core.Stories;

/// <summary>One thing the free checks noticed in a story. A finding is advice: it never stops the owner.</summary>
/// <param name="Page">The page it is about, or null for the whole story.</param>
/// <param name="StoryNumber">The story it is about, in a story collection.</param>
/// <param name="Warning">False for a plain fact, such as the reading level.</param>
public sealed record StoryFinding(string Name, string Detail, int? Page = null, int? StoryNumber = null, bool Warning = true);

/// <summary>The free checks of a whole story (Phase 23): repeated text, page order, names, places, sentence length and
/// reading level. Pure and without AI, so they are worked out whenever a story is shown and never go out of date.</summary>
public static partial class StoryChecks
{
    public const string RepeatedSentence = "Repeated sentence";
    public const string RepeatedParagraph = "Repeated paragraph";
    public const string SimilarPages = "Pages nearly the same";
    public const string PageOrder = "Page order";
    public const string MissingWords = "Missing words";
    public const string NameSpelling = "Name spelling";
    public const string PlannedCharacter = "Character missing";
    public const string PlaceChange = "Sudden change of place";
    public const string PageLink = "Link to the next page";
    public const string LongSentences = "Long sentences";
    public const string ReadingLevel = "Reading level";

    /// <summary>Shorter sentences ("Yes, please!") may repeat freely.</summary>
    private const int MinRepeatedWords = 4;

    /// <summary>Two pages sharing this part of their three-word phrases are nearly the same.</summary>
    private const double SimilarShare = 0.6;

    /// <summary>Every finding for a story book, story by story for a collection. Empty for books without a story.</summary>
    public static IReadOnlyList<StoryFinding> For(Book book, BookVersion version, IReadOnlyList<AgeProfile>? profiles)
    {
        if (!BookTypes.IsStory(book.Type) || version.Pages.Count == 0)
        {
            return [];
        }

        var findings = new List<StoryFinding>(CheckPageOrder(version.Pages.Select(p => p.Number)));
        var plan = version.StoryPlan;
        foreach (var story in version.Pages.GroupBy(p => p.StoryNumber).OrderBy(g => g.Key))
        {
            var pages = story.OrderBy(p => p.Number).Select(PageText.Of).ToList();
            findings.AddRange(Check(pages, plan?.OutlineFor(story.Key), StoryRules.HeroNames(version.Hero),
                AgeProfile.For(book.AgeRange, profiles), book.Language, edition: book.EditionOfId is not null)
                .Select(f => f with { StoryNumber = story.Key }));
        }

        return findings;
    }

    /// <summary>One story's findings. <paramref name="edition"/> is a translated book: its sentence length follows the
    /// original, so it isn't checked.</summary>
    public static IReadOnlyList<StoryFinding> Check(IReadOnlyList<PageText> pages, StoryOutline? outline, IReadOnlyList<string> heroes,
        AgeProfile profile, string? language, bool edition = false)
    {
        var english = BookLanguages.Normalise(language) == BookLanguages.English;
        var findings = new List<StoryFinding>();
        findings.AddRange(pages.Where(p => Words(p.Text).Count == 0).Select(p => new StoryFinding(MissingWords, "The page has no words", p.Number)));
        findings.AddRange(Repeats(pages, outline?.Refrain ?? ""));
        if (english)
        {
            findings.AddRange(Names(pages, outline, heroes));
        }

        // The outline can only be compared page by page while the story still has the planned pages.
        if (outline is not null && outline.Pages.Count == pages.Count)
        {
            if (english)
            {
                findings.AddRange(MissingCharacters(pages, outline));
            }

            findings.AddRange(Places(pages, outline));
        }

        if (!edition)
        {
            findings.AddRange(SentenceLength(pages, profile));
        }

        findings.Add(Level(pages, profile, english, language));
        return findings;
    }

    /// <summary>The pages must run 1, 2, 3 … with none missing or used twice.</summary>
    public static IEnumerable<StoryFinding> CheckPageOrder(IEnumerable<int> numbers)
    {
        var sorted = numbers.Order().ToList();
        if (!sorted.SequenceEqual(Enumerable.Range(1, sorted.Count)))
        {
            yield return new StoryFinding(PageOrder, $"Pages should run from 1 to {sorted.Count}, but they are {string.Join(", ", sorted)}");
        }
    }

    private static IEnumerable<StoryFinding> Repeats(IReadOnlyList<PageText> pages, string refrain)
    {
        var planned = Key(refrain);
        var inRepeatedParagraph = new HashSet<string>();
        var samePages = new HashSet<(int, int)>();

        var paragraphs = pages.SelectMany(p => Paragraphs().Split(p.Text).Select(t => (p.Number, Text: t.Trim(), Key: Key(t))))
            .Where(p => WordCount(p.Key) >= 2 * MinRepeatedWords && !IsRefrain(p.Key, planned));
        foreach (var group in paragraphs.GroupBy(p => p.Key).Where(g => g.Count() > 1))
        {
            var on = group.Select(p => p.Number).ToList();
            inRepeatedParagraph.UnionWith(Sentences(group.First().Text).Select(Key));
            samePages.UnionWith(on.SelectMany(a => on.Select(b => (a, b))));
            yield return new StoryFinding(RepeatedParagraph, $"The same paragraph is on {On(on)}: \"{Short(group.First().Text)}\"", on[^1]);
        }

        var sentences = pages.SelectMany(p => Sentences(p.Text).Select(t => (p.Number, Text: t, Key: Key(t))))
            .Where(s => WordCount(s.Key) >= MinRepeatedWords && !IsRefrain(s.Key, planned) && !inRepeatedParagraph.Contains(s.Key));
        foreach (var group in sentences.GroupBy(s => s.Key).Where(g => g.Count() > 1))
        {
            var on = group.Select(s => s.Number).ToList();
            yield return new StoryFinding(RepeatedSentence, $"\"{Short(group.First().Text)}\" is on {On(on)}. Fine if it is repeated on purpose", on[^1]);
        }

        var phrases = pages.Select(p => (p.Number, Set: Phrases(p.Text, planned))).Where(p => p.Set.Count >= 6).ToList();
        for (var i = 0; i < phrases.Count; i++)
        {
            for (var j = i + 1; j < phrases.Count; j++)
            {
                var (a, b) = (phrases[i], phrases[j]);
                var shared = a.Set.Intersect(b.Set).Count();
                if (shared >= SimilarShare * (a.Set.Count + b.Set.Count - shared) && !samePages.Contains((a.Number, b.Number)))
                {
                    yield return new StoryFinding(SimilarPages, $"Pages {a.Number} and {b.Number} say nearly the same thing", b.Number);
                }
            }
        }
    }

    /// <summary>A name one letter away from a character's name is probably a slip.</summary>
    private static IEnumerable<StoryFinding> Names(IReadOnlyList<PageText> pages, StoryOutline? outline, IReadOnlyList<string> heroes)
    {
        var known = heroes.Concat(outline?.Pages.SelectMany(p => p.Characters).SelectMany(NamesIn) ?? []).Where(n => n.Length >= 4)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var lower = pages.SelectMany(p => Words(p.Text)).Where(w => char.IsLower(w[0])).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var page in pages)
        {
            foreach (var word in Words(page.Text).Concat(page.Speakers.SelectMany(NamesIn)).Where(w => w.Length >= 3 && char.IsUpper(w[0]) && !lower.Contains(w)))
            {
                if (!known.Contains(word, StringComparer.OrdinalIgnoreCase)
                    && known.FirstOrDefault(n => OneLetterApart(n.ToLowerInvariant(), word.ToLowerInvariant())) is { } name && seen.Add(word))
                {
                    yield return new StoryFinding(NameSpelling, $"\"{word}\" looks like a slip for \"{name}\"", page.Number);
                }
            }
        }
    }

    private static IEnumerable<StoryFinding> MissingCharacters(IReadOnlyList<PageText> pages, StoryOutline outline)
    {
        for (var i = 0; i < pages.Count; i++)
        {
            var page = pages[i];
            var there = Words($"{page.Text} {page.Scene} {string.Join(' ', page.Speakers)}").ToHashSet(StringComparer.OrdinalIgnoreCase);
            var missing = outline.Pages[i].Characters.Where(c => NamesIn(c) is { Count: > 0 } names && !names.Any(there.Contains)).ToList();
            if (missing.Count > 0)
            {
                yield return new StoryFinding(PlannedCharacter, $"Planned for this page but not in its words or picture: {string.Join(", ", missing)}", page.Number);
            }
        }
    }

    /// <summary>A new place must be prepared by the page before, or named on the page itself. Places, links and picture
    /// descriptions are in English in every book, so this works in every language.</summary>
    private static IEnumerable<StoryFinding> Places(IReadOnlyList<PageText> pages, StoryOutline outline)
    {
        for (var i = 0; i < pages.Count; i++)
        {
            var plan = outline.Pages[i];
            if (i < pages.Count - 1 && plan.Link.Length == 0)
            {
                yield return new StoryFinding(PageLink, "The outline does not say how this page leads to the next", pages[i].Number);
            }

            if (i == 0)
            {
                continue;
            }

            var before = outline.Pages[i - 1];
            var place = KeyWords(plan.Place);
            if (place.Count == 0 || KeyWords(before.Place) is not { Count: > 0 } old || place.Overlaps(old))
            {
                continue;
            }

            if (!KeyWords($"{before.Link} {before.Action} {pages[i - 1].Text} {pages[i].Text} {pages[i].Scene}").Overlaps(place))
            {
                yield return new StoryFinding(PlaceChange, $"The story moves from \"{before.Place}\" to \"{plan.Place}\", but the page does not show it", pages[i].Number);
            }
        }
    }

    private static IEnumerable<StoryFinding> SentenceLength(IReadOnlyList<PageText> pages, AgeProfile profile)
    {
        foreach (var page in pages)
        {
            var longest = Sentences(page.Text).Select(s => (Text: s, Count: Words(s).Count)).Where(s => s.Count > profile.SentenceWords).OrderByDescending(s => s.Count).ToList();
            if (longest.Count > 0)
            {
                yield return new StoryFinding(LongSentences,
                    $"{(longest.Count == 1 ? "A sentence has" : $"{longest.Count} sentences are long; the longest has")} {longest[0].Count} words (up to {profile.SentenceWords} for ages {profile.Ages}): \"{Short(longest[0].Text)}\"", page.Number);
            }
        }
    }

    /// <summary>The Flesch-Kincaid school grade, an English-only formula, against the oldest age of the profile.</summary>
    private static StoryFinding Level(IReadOnlyList<PageText> pages, AgeProfile profile, bool english, string? language)
    {
        if (!english)
        {
            return new StoryFinding(ReadingLevel, $"Not checked in {language}", Warning: false);
        }

        var sentences = pages.SelectMany(p => Sentences(p.Text)).Select(Words).Where(s => s.Count > 0).ToList();
        var words = sentences.SelectMany(s => s).ToList();
        if (words.Count < 50)
        {
            return new StoryFinding(ReadingLevel, "Not checked: the story is too short to measure", Warning: false);
        }

        var grade = Math.Max(0, 0.39 * words.Count / sentences.Count + 11.8 * words.Sum(Syllables) / words.Count - 15.59);
        var most = Math.Max(1, StoryRules.AgeTop(profile.Ages) - 3);
        var level = grade.ToString("0.0", CultureInfo.InvariantCulture);
        return grade > most
            ? new StoryFinding(ReadingLevel, $"School grade {level}: hard for ages {profile.Ages} (up to {most})")
            : new StoryFinding(ReadingLevel, $"School grade {level}: right for ages {profile.Ages} (up to {most})", Warning: false);
    }

    internal static List<string> Sentences(string text) =>
        SentenceEnd().Split(text).Select(s => s.Trim()).Where(s => Words(s).Count > 0).ToList();

    private static List<string> Words(string text) => WordPattern().Matches(text).Select(m => Possessive().Replace(m.Value, "")).ToList();

    /// <summary>The words alone, in lower case, so punctuation and capitals don't hide a repeat.</summary>
    private static string Key(string text) => string.Join(' ', Words(text)).ToLowerInvariant();

    private static int WordCount(string key) => key.Length == 0 ? 0 : key.Count(c => c == ' ') + 1;

    /// <summary>The planned refrain, part of it, or the refrain with a few words around it.</summary>
    private static bool IsRefrain(string key, string planned) => planned.Length > 0
        && ($" {planned} ".Contains($" {key} ", StringComparison.Ordinal)
            || ($" {key} ".Contains($" {planned} ", StringComparison.Ordinal) && WordCount(key) <= WordCount(planned) + 4));

    private static HashSet<string> Phrases(string text, string planned)
    {
        var words = string.Join(' ', Sentences(text).Select(Key).Where(k => !IsRefrain(k, planned))).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return Enumerable.Range(0, Math.Max(0, words.Length - 2)).Select(i => $"{words[i]} {words[i + 1]} {words[i + 2]}").ToHashSet();
    }

    /// <summary>The capitalised names in "Dishu" or "Grandma Leela"; none in "the villagers".</summary>
    private static List<string> NamesIn(string character) =>
        Words(character).Where(w => w.Length > 1 && char.IsUpper(w[0]) && w is not ("The" or "An" or "Their" or "His" or "Her" or "And" or "All" or "Both" or "Some" or "Other")).ToList();

    private static HashSet<string> KeyWords(string text) => Words(text.ToLowerInvariant())
        .Where(w => w.Length >= 3 && w is not ("the" or "and" or "near" or "inside" or "outside" or "same" or "their" or "his" or "her" or "with" or "from" or "into" or "under" or "over" or "behind" or "beside" or "front"))
        .Select(w => w.Length > 3 ? w.TrimEnd('s') : w).ToHashSet();

    private static bool OneLetterApart(string a, string b)
    {
        if (a == b || Math.Abs(a.Length - b.Length) > 1)
        {
            return false;
        }

        var start = 0;
        while (start < Math.Min(a.Length, b.Length) && a[start] == b[start])
        {
            start++;
        }

        return a.Length == b.Length ? a[(start + 1)..] == b[(start + 1)..] : a.Length > b.Length ? a[(start + 1)..] == b[start..] : a[start..] == b[(start + 1)..];
    }

    private static int Syllables(string word)
    {
        var text = word.ToLowerInvariant();
        var count = Vowels().Count(text);
        return Math.Max(1, text.Length > 3 && text.EndsWith('e') && !text.EndsWith("le", StringComparison.Ordinal) ? count - 1 : count);
    }

    private static string On(IEnumerable<int> pages) =>
        pages.Distinct().ToList() is { Count: 1 } one ? $"page {one[0]} more than once" : $"pages {string.Join(", ", pages.Distinct())}";

    private static string Short(string text) => text.ReplaceLineEndings(" ") is { Length: > 80 } full ? full[..80].TrimEnd() + "…" : text.ReplaceLineEndings(" ");

    // Letters with their marks (Tamil vowel signs are marks), and an apostrophe inside a word.
    [GeneratedRegex(@"[\p{L}\p{M}\p{N}]+(?:['’-][\p{L}\p{M}\p{N}]+)*")]
    private static partial Regex WordPattern();

    [GeneratedRegex(@"['’]s$")]
    private static partial Regex Possessive();

    [GeneratedRegex(@"[.!?…।]+[""”’')\]]*(?=\s|$)|\n+")]
    private static partial Regex SentenceEnd();

    [GeneratedRegex(@"\n\s*\n")]
    private static partial Regex Paragraphs();

    [GeneratedRegex("[aeiouy]+")]
    private static partial Regex Vowels();
}

/// <summary>What the checks read on one page: the printed words, the picture description and, in a comic, who speaks.</summary>
public sealed record PageText(int Number, string Text, string Scene = "")
{
    public IReadOnlyList<string> Speakers { get; init; } = [];

    /// <summary>A comic page's captions, bubbles and sound words become one line each.</summary>
    public static PageText Of(Page page) => ComicPageSpec.Parse(page.Text) is { } comic
        ? new PageText(page.Number, string.Join("\n", comic.AllWords()), comic.Scenes()) { Speakers = comic.Panels.SelectMany(p => p.Bubbles).Select(b => b.Speaker).Distinct().ToList() }
        : new PageText(page.Number, page.Text.Replace("\r", "", StringComparison.Ordinal), page.Subject);
}
