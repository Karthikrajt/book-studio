namespace BookStudio.Core.Books;

/// <summary>KDP's paperback cover rules and the app's own limits for covers, as checks the owner can read.</summary>
public static class CoverRules
{
    /// <summary>Extra cover pictures the owner may ask for after the first one, per book.</summary>
    public const int MaxExtraCoverPictures = 3;

    /// <summary>Roughly how big the picture prints on the front cover (inches): the white card inside the margins.</summary>
    public const double PictureBoxWidth = 7.3;
    public const double PictureBoxHeight = 6.9;

    public const int PrintDpi = 300;

    /// <summary>The lowest sharpness the app accepts for a cover picture before enlarging it.</summary>
    public const int MinPictureDpi = 150;

    /// <summary>How sharp a picture of this size prints on the front cover, in dots per inch.</summary>
    public static int EffectiveDpi(int widthPx, int heightPx) =>
        widthPx <= 0 || heightPx <= 0 ? 0 : (int)Math.Floor(Math.Max(widthPx / PictureBoxWidth, heightPx / PictureBoxHeight));

    /// <summary>How many times to enlarge a picture so it prints at 300 DPI (1 means not at all, at most 3).</summary>
    public static int UpscaleFactor(int widthPx, int heightPx)
    {
        var dpi = EffectiveDpi(widthPx, heightPx);
        return dpi is 0 or >= PrintDpi ? 1 : Math.Min(3, (int)Math.Ceiling(PrintDpi / (double)dpi));
    }

    /// <summary>Checks the full paperback cover against KDP's rules. <paramref name="pictureWidthPx"/> and
    /// <paramref name="pictureHeightPx"/> describe the colour cover picture, or are null when a page drawing
    /// (already 300 DPI) is on the front.</summary>
    public static List<PageCheck> Check(int interiorPages, int? pictureWidthPx, int? pictureHeightPx)
    {
        var (width, height) = PrintSpec.CoverSize(interiorPages);
        var spine = PrintSpec.SpineWidth(interiorPages);
        var checks = new List<PageCheck>
        {
            new() { Name = "Cover size", Passed = true, Detail = $"{width:0.###} × {height:0.###} in, with {PrintSpec.Bleed} in bleed on every side" },
            new()
            {
                Name = "Spine",
                Passed = true,
                Detail = interiorPages >= PrintSpec.MinPagesForSpineText
                    ? $"{spine:0.###} in for {interiorPages} pages, with the title on it"
                    : $"{spine:0.###} in for {interiorPages} pages. KDP allows spine text from {PrintSpec.MinPagesForSpineText} pages, so it is left plain",
            },
            new()
            {
                Name = "Page count",
                Passed = interiorPages >= PrintSpec.MinPages,
                Detail = $"{interiorPages} pages (KDP needs at least {PrintSpec.MinPages})",
            },
            new() { Name = "Barcode area", Passed = true, Detail = "The bottom-right 2 × 1.2 in of the back is kept clear for the barcode KDP prints" },
            new() { Name = "Words inside the safe area", Passed = true, Detail = $"All words stay at least {PrintSpec.SafeMargin} in inside the trim" },
        };

        if (pictureWidthPx is { } w && pictureHeightPx is { } h)
        {
            var dpi = EffectiveDpi(w, h);
            checks.Add(dpi >= PrintDpi
                ? new PageCheck { Name = "Picture sharpness", Passed = true, Detail = $"{dpi} DPI at print size" }
                : dpi >= MinPictureDpi
                    ? new PageCheck { Name = "Picture sharpness", Passed = true, Detail = $"{dpi} DPI at print size; enlarged to {PrintDpi} DPI for KDP. Fine details may look a little soft" }
                    : new PageCheck { Name = "Picture sharpness", Passed = false, Detail = $"Only {dpi} DPI at print size. Make another cover picture" });
        }
        else
        {
            checks.Add(new PageCheck { Name = "Picture sharpness", Passed = true, Detail = $"Page drawing at {PrintDpi} DPI" });
        }

        return checks;
    }
}
