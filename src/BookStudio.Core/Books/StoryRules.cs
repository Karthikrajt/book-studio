namespace BookStudio.Core.Books;

/// <summary>The rules for picture story books (Phase 14): how many story pages, how many words a page may have for
/// the age range, which heroes must appear, and the square full-colour print format. Pure, so tests cover them.</summary>
public static class StoryRules
{
    public const int MinStoryPages = 12;
    public const int MaxStoryPages = 24;
    public const int DefaultStoryPages = 16;

    /// <summary>Where the words sit on a story page.</summary>
    public const string Top = "Top";
    public const string Bottom = "Bottom";

    /// <summary>Pages before the story: title page, copyright and dedication, "Meet the characters".</summary>
    public const int FrontMatterPages = 3;

    /// <summary>Pages after the story: "The End", "Let's talk about the story" and "This book helps kids".</summary>
    public const int BackMatterPages = 3;

    /// <summary>KDP square picture-book trim (inches) and its bleed.</summary>
    public const double TrimSize = 8.5;
    public const double Bleed = 0.125;

    /// <summary>An interior page with bleed: KDP adds the bleed to the outside edge and to the top and bottom.</summary>
    public const double PageWidthWithBleed = TrimSize + Bleed;
    public const double PageHeightWithBleed = TrimSize + 2 * Bleed;

    /// <summary>KDP's spine width per page for premium colour on white paper (inches).</summary>
    public const double SpinePerPagePremiumColour = 0.002347;

    /// <summary>Clamps an asked-for number of story pages into the allowed range.</summary>
    public static int ClampStoryPages(int pages) => Math.Clamp(pages, MinStoryPages, MaxStoryPages);

    /// <summary>The printed page count: front matter, the story and the back matter, at least KDP's 24 pages and even.</summary>
    public static int InteriorPages(int storyPages)
    {
        var pages = Math.Max(FrontMatterPages + storyPages + BackMatterPages, PrintSpec.MinPages);
        return pages % 2 == 0 ? pages : pages + 1;
    }

    /// <summary>The full cover (back, spine, front) with bleed, in inches.</summary>
    public static (double Width, double Height) CoverSize(int interiorPages) =>
        (Bleed + TrimSize + SpineWidth(interiorPages) + TrimSize + Bleed, Bleed + TrimSize + Bleed);

    public static double SpineWidth(int interiorPages) => interiorPages * SpinePerPagePremiumColour;

    /// <summary>The most words a page may have for the age range: short for the youngest readers.</summary>
    public static int MaxWordsPerPage(string? ageRange)
    {
        if (IsOlderReaders(ageRange))
        {
            return 90;
        }

        return AgeTop(ageRange) switch
        {
            <= 5 => 25,
            <= 8 => 40,
            _ => 60,
        };
    }

    /// <summary>True for books written for ages 9-12 or adults, which get longer pages and stories (Phase 23, T045).
    /// A wider range such as "6-12" keeps the shorter limits, because its youngest readers are 6.</summary>
    public static bool IsOlderReaders(string? ageRange) =>
        AgeTop(ageRange) >= 11 && AgeBottom(ageRange) >= 8;

    public static int WordCount(string? text) =>
        string.IsNullOrWhiteSpace(text) ? 0 : text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;

    /// <summary>The page's words are there and short enough for the age range.</summary>
    public static PageCheck CheckWords(string? text, string? ageRange)
    {
        var words = WordCount(text);
        var max = MaxWordsPerPage(ageRange);
        return new PageCheck
        {
            Name = "Words fit the age",
            Passed = words > 0 && words <= max,
            Detail = words == 0 ? "The page has no words" : words <= max ? $"{words} words (up to {max} for ages {ageRange})" : $"{words} words: too many for ages {ageRange} (up to {max})",
        };
    }

    /// <summary>The names the story must use, read from the heroes' description in Settings: a capitalised word
    /// that starts a sentence and is followed by a comma, as in "Dishu, the older boy …" or "Ruva, his little
    /// brother …". Empty when none is found, and then nothing is checked.</summary>
    public static IReadOnlyList<string> HeroNames(string? heroes)
    {
        if (string.IsNullOrWhiteSpace(heroes))
        {
            return [];
        }

        return System.Text.RegularExpressions.Regex.Matches(heroes, @"(?:^|[.;:\n]\s*)(\p{Lu}\p{Ll}+),")
            .Select(m => m.Groups[1].Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Every hero is named in the words the child reads; being in a picture description is not enough. In
    /// another language the names may be written in its own script ("டிஷு"), so there the English picture
    /// descriptions count too.</summary>
    public static PageCheck CheckHeroes(IEnumerable<Page> pages, IReadOnlyList<string> heroNames, string? language)
    {
        var english = BookLanguages.Normalise(language) == BookLanguages.English;
        var missing = MissingHeroes(pages.Select(p => english ? p.Text : $"{p.Text} {p.Subject}"), heroNames);
        return new PageCheck
        {
            Name = "Heroes in the story",
            Passed = missing.Count == 0,
            Detail = missing.Count > 0 ? $"{(english ? "Never named in the story's words" : "Missing from the story")}: {string.Join(", ", missing)}"
                : english ? $"{string.Join(" and ", heroNames)} are named in the story"
                : $"{string.Join(" and ", heroNames)} are in the story's scenes (names in {language} words are not checked)",
        };
    }

    /// <summary>The heroes not named anywhere in <paramref name="storyText"/>.</summary>
    public static IReadOnlyList<string> MissingHeroes(IEnumerable<string> storyText, IReadOnlyList<string> heroNames)
    {
        var all = string.Join(" ", storyText);
        return heroNames.Where(n => !all.Contains(n, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    /// <summary>"Top" or "Bottom"; anything else becomes "Bottom".</summary>
    public static string Placement(string? value) =>
        string.Equals(value?.Trim(), Top, StringComparison.OrdinalIgnoreCase) ? Top : Bottom;

    /// <summary>The bottom of an age range such as "5-8" (8 when none is given, 99 for "Adults").</summary>
    private static int AgeBottom(string? ageRange)
    {
        if (string.IsNullOrWhiteSpace(ageRange))
        {
            return 8;
        }

        var numbers = System.Text.RegularExpressions.Regex.Matches(ageRange, @"\d+").Select(m => int.Parse(m.Value, System.Globalization.CultureInfo.InvariantCulture)).ToList();
        return numbers.Count == 0 ? 99 : numbers.Min();
    }

    /// <summary>The top of an age range such as "5-8" (8 when none is given).</summary>
    public static int AgeTop(string? ageRange)
    {
        if (string.IsNullOrWhiteSpace(ageRange))
        {
            return 8;
        }

        var numbers = System.Text.RegularExpressions.Regex.Matches(ageRange, @"\d+").Select(m => int.Parse(m.Value, System.Globalization.CultureInfo.InvariantCulture)).ToList();
        return numbers.Count == 0 ? 99 : numbers.Max();
    }
}
