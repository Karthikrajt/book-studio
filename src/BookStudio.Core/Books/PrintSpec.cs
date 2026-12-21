namespace BookStudio.Core.Books;

/// <summary>KDP paperback measurements for a colouring book (inches unless noted).</summary>
public static class PrintSpec
{
    public const double TrimWidth = 8.5;
    public const double TrimHeight = 11;
    public const double Bleed = 0.125;

    /// <summary>Inside safe margin KDP asks for on books of up to 150 pages.</summary>
    public const double SafeMargin = 0.375;

    /// <summary>KDP's spine width per page for white paper, black ink.</summary>
    public const double SpinePerPageWhite = 0.002252;

    /// <summary>KDP paperbacks need at least 24 pages; spine text needs at least 79.</summary>
    public const int MinPages = 24;
    public const int MinPagesForSpineText = 79;

    public const int Dpi = 300;

    /// <summary>Pixel size for a full-page drawing at 300 DPI inside the safe margins.</summary>
    public static (int Width, int Height) DrawingPixels => ((int)((TrimWidth - 2 * 0.75) * Dpi), (int)((TrimHeight - 2 * 0.75) * Dpi));

    /// <summary>Pages before the first drawing: title page, copyright page, a colour-test page and its blank back.</summary>
    public const int FrontMatterPages = 4;

    /// <summary>Pages before the first drawing for a book printed without blank backs.</summary>
    public static int FrontMatter(bool blankBacks) => blankBacks ? FrontMatterPages : FrontMatterPages - 1;

    /// <summary>Interior page count: the front matter, each drawing (plus its blank back unless
    /// <paramref name="blankBacks"/> is off), and a closing certificate page, rounded up to an even number
    /// and at least <see cref="MinPages"/>.</summary>
    /// <param name="answerPages">An activity book's answers pages, printed before the closing page.</param>
    public static int InteriorPages(int drawings, bool blankBacks = true, int answerPages = 0)
    {
        var pages = FrontMatter(blankBacks) + drawings * (blankBacks ? 2 : 1) + answerPages + 1;
        pages = Math.Max(pages, MinPages);
        return pages % 2 == 0 ? pages : pages + 1;
    }

    public static double SpineWidth(int interiorPages, string? paper = null) => interiorPages * SpinePerPage(paper);

    /// <summary>Full cover size with bleed: back + spine + front.</summary>
    public static (double Width, double Height) CoverSize(int interiorPages, string? paper = null) =>
        (Bleed + TrimWidth + SpineWidth(interiorPages, paper) + TrimWidth + Bleed, Bleed + TrimHeight + Bleed);

    public const string WhitePaper = "White";
    public const string CreamPaper = "Cream";

    /// <summary>The paper types the owner can choose in Settings, with KDP's spine width per page (inches) for each.
    /// Colouring books print best on white paper.</summary>
    public static readonly IReadOnlyDictionary<string, double> Papers = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
    {
        [WhitePaper] = SpinePerPageWhite,
        [CreamPaper] = 0.0025,
    };

    /// <summary>Spine width per page for the paper; white when the paper is unknown or not set.</summary>
    public static double SpinePerPage(string? paper) =>
        paper is not null && Papers.TryGetValue(paper, out var perPage) ? perPage : SpinePerPageWhite;
}
