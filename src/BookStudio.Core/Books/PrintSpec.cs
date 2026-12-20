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

    /// <summary>Interior page count: title page, copyright page, each drawing plus its blank back,
    /// and a closing page, rounded up to an even number and at least <see cref="MinPages"/>.</summary>
    public static int InteriorPages(int drawings)
    {
        var pages = 2 + drawings * 2 + 1;
        pages = Math.Max(pages, MinPages);
        return pages % 2 == 0 ? pages : pages + 1;
    }

    public static double SpineWidth(int interiorPages) => interiorPages * SpinePerPageWhite;

    /// <summary>Full cover size with bleed: back + spine + front.</summary>
    public static (double Width, double Height) CoverSize(int interiorPages) =>
        (Bleed + TrimWidth + SpineWidth(interiorPages) + TrimWidth + Bleed, Bleed + TrimHeight + Bleed);
}
