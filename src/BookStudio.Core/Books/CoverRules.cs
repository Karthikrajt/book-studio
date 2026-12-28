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
    /// <summary>The front cover with its bleed (8.5 × 11 in plus 0.125 in on the outer edges), which a full
    /// picture covers edge to edge.</summary>
    public const double FullFrontWidth = 8.625;
    public const double FullFrontHeight = 11.25;

    /// <summary>The lowest sharpness for a full picture behind the whole front. Lower than for a framed picture:
    /// all the words on the cover are printed as sharp text on top, and the soft cartoon picture behind them is
    /// enlarged smoothly.</summary>
    public const int MinFullPictureDpi = 100;

    /// <summary>When a full picture is cut to the front's shape, this share of the cut comes off the top (the rest
    /// off the bottom). Low, so the characters move down, away from the printed header.</summary>
    public const double FullPictureTopCropShare = 0.15;

    /// <summary>When the AI painted the words into the picture, nothing comes off the top: the brand name is there.</summary>
    public static double TopCropShare(bool wordsInPicture) => wordsInPicture ? 0 : FullPictureTopCropShare;

    /// <summary>The room kept above painted words, as a share of the front's height: the bleed KDP trims off and a
    /// quarter of an inch.</summary>
    public const double RoomAboveWords = (PrintSpec.Bleed + 0.25) / FullFrontHeight;

    /// <summary>The picture's sharpness when it fills the whole front (cropped to fit).</summary>
    public static int FullPictureDpi(int widthPx, int heightPx) =>
        widthPx <= 0 || heightPx <= 0 ? 0 : (int)Math.Floor(Math.Min(widthPx / FullFrontWidth, heightPx / FullFrontHeight));

    /// <summary>How many times to enlarge a full picture (after cropping) to reach about 300 DPI, at most 3.</summary>
    public static int FullPictureUpscaleFactor(int widthPx, int heightPx)
    {
        var dpi = FullPictureDpi(widthPx, heightPx);
        return dpi is 0 or >= PrintDpi ? 1 : Math.Min(3, (int)Math.Ceiling(PrintDpi / (double)dpi));
    }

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
    public static List<PageCheck> Check(int interiorPages, int? pictureWidthPx, int? pictureHeightPx, bool fullPicture = false, string? paper = null)
    {
        var (width, height) = PrintSpec.CoverSize(interiorPages, paper);
        var spine = PrintSpec.SpineWidth(interiorPages, paper);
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

        if (fullPicture && pictureWidthPx is { } fw && pictureHeightPx is { } fh)
        {
            var dpi = FullPictureDpi(fw, fh);
            checks.Add(dpi >= MinFullPictureDpi
                ? new PageCheck { Name = "Picture sharpness", Passed = true, Detail = $"The picture fills the whole front at {dpi} DPI and is enlarged smoothly to {dpi * FullPictureUpscaleFactor(fw, fh)} DPI. The words on top print sharp; the picture may look a little soft up close. \"Framed picture\" in Settings → Page style prints it sharper" }
                : new PageCheck { Name = "Picture sharpness", Passed = false, Detail = $"Only {dpi} DPI across the whole front. Make another cover picture, or choose \"Framed picture\" in Settings → Page style" });
        }
        else if (pictureWidthPx is { } w && pictureHeightPx is { } h)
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
