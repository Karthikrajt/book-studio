namespace BookStudio.Core.Books;

/// <summary>The rules for "colouring with example" books (Phase 33): the left page shows a finished colour picture and
/// the right page the same picture to colour, with a guide to its colours. The AI draws one colour picture with black
/// outlines; the app takes the page to colour from those outlines, so both pages always match.</summary>
public static class ColourExample
{
    /// <summary>Title page, copyright page and colour-test page: the first example is then a left-hand page.</summary>
    public const int FrontMatterPages = 3;

    /// <summary>KDP prints its cheaper "standard colour" from this many pages.</summary>
    public const int StandardColourMinPages = 72;

    /// <summary>The most "draw your own" pages added to reach <see cref="StandardColourMinPages"/>.</summary>
    public const int MaxExtraPages = 12;

    /// <summary>KDP's spine width per page (inches) for standard colour on white paper.</summary>
    public const double SpinePerPageStandardColour = 0.002252;

    /// <summary>The most colours in one page's guide.</summary>
    public const int MaxGuideColours = 8;

    /// <summary>All printed pages: the front matter, two pages a picture, "draw your own" pages and the certificate. A
    /// book just short of KDP's standard colour gets enough "draw your own" pages to reach it, because it then costs less to print.</summary>
    public static int InteriorPages(int pictures)
    {
        var used = FrontMatterPages + 2 * pictures + 1;
        return used < StandardColourMinPages && StandardColourMinPages - used <= MaxExtraPages
            ? StandardColourMinPages
            : Math.Max(used, PrintSpec.MinPages);
    }

    /// <summary>The "draw your own" pages between the last picture and the certificate.</summary>
    public static int DrawYourOwnPages(int pictures) => InteriorPages(pictures) - FrontMatterPages - 2 * pictures - 1;

    public static bool StandardColour(int interiorPages) => interiorPages >= StandardColourMinPages;

    public static double SpinePerPage(int interiorPages) =>
        StandardColour(interiorPages) ? SpinePerPageStandardColour : StoryRules.SpinePerPagePremiumColour;

    /// <summary>For the page planner: where the brand's heroes go. Other pages have characters of their own.</summary>
    public static string PlanText(HeroPresence presence, int pages) => presence switch
    {
        HeroPresence.EveryPage => HeroPresenceRules.PlanText(presence, pages),
        HeroPresence.SomePages =>
            $"put them in the first page, the last page and a few pages in between, {HeroPresenceRules.SomePagesCount(pages)} pages in all, and set withHeroes true on those pages only; " +
            "every other page has withHeroes false and stars its own character instead, and its subject, name and fact must not mention the heroes",
        _ => "do not put them in the pages: every page has withHeroes false and stars its own character; still name them in the blurb",
    };

    /// <summary>For the drawing of a page without the brand's heroes.</summary>
    public const string OwnCharacterLine = "Draw only who or what the scene describes, as a new, original character that looks like no real person and no character from a film, book, game or show.";
}
