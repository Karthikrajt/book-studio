using BookStudio.Core.Books;
using BookStudio.Infrastructure.Imaging;

namespace BookStudio.Infrastructure.Colouring;

/// <summary>The automatic checks for one colouring page. A failed check flags the page; the owner sees
/// the reason at Gate 2.</summary>
public static class PageChecker
{
    /// <summary>Pixel checks on the cleaned page. <paramref name="ageRange"/> decides how much detail is too much.</summary>
    /// <param name="panels">How many drawings share the picture (a "how to draw" step sheet has one per step), so
    /// the detail limit grows with them.</param>
    public static List<PageCheck> CheckImage(GreyBitmap page, string ageRange, int panels = 1)
    {
        var checks = new List<PageCheck>();
        var (expectedW, expectedH) = PrintSpec.DrawingPixels;

        checks.Add(new PageCheck
        {
            Name = "Resolution",
            Passed = page.Width >= expectedW && page.Height >= expectedH,
            Detail = $"{page.Width} × {page.Height} px at {PrintSpec.Dpi} DPI",
        });

        var grey = page.GreyShare();
        checks.Add(new PageCheck
        {
            Name = "No grey shading",
            Passed = grey < 0.002,
            Detail = $"{grey:P2} grey pixels",
        });

        var ink = page.InkShare();
        checks.Add(new PageCheck
        {
            Name = "Enough white space",
            Passed = ink is > 0.01 and < 0.30,
            Detail = ink <= 0.01 ? "The page is almost blank" : $"{ink:P0} of the page is black",
        });

        // Count closed shapes on a smaller copy (fast) - each is one area to colour.
        var small = page.Resize(page.Width / 4, page.Height / 4);
        small.Threshold(200);
        var regions = small.CountWhiteRegions(minPixels: 30);
        var young = IsYoung(ageRange);
        var maxRegions = (young ? 120 : 600) * Math.Max(1, panels);
        checks.Add(new PageCheck
        {
            Name = "Closed shapes",
            Passed = regions >= 4,
            Detail = regions < 4 ? "Lines look open: colour would leak" : $"{regions} areas to colour",
        });
        checks.Add(new PageCheck
        {
            Name = young ? "Simple enough for young children" : "Not too detailed",
            Passed = regions <= maxRegions,
            Detail = $"{regions} areas (limit {maxRegions})",
        });

        var margin = page.InkInMargin(PrintSpec.Dpi / 8);
        checks.Add(new PageCheck
        {
            Name = "Inside safe margins",
            Passed = margin < 0.001,
            Detail = margin < 0.001 ? "Nothing near the edge" : "Drawing runs into the page edge",
        });

        return checks;
    }

    /// <summary>The checks of a "colouring with example" page: the usual ones on the page to colour, and whether it kept
    /// the coloured picture's outlines. The scene may reach the picture's edge, because it is printed inside a frame.</summary>
    public static List<PageCheck> CheckExample(byte[] coloured, GreyBitmap lines, string ageRange) =>
        [.. CheckImage(lines, ageRange).Where(c => c.Name != "Inside safe margins"), .. ColourTrace.Check(coloured, lines)];

    /// <summary>Text checks: the subject must be safe and not name a known character or brand.</summary>
    public static PageCheck CheckSubject(ContentSafety safety, string subject)
    {
        var problems = safety.Check(subject);
        return new PageCheck
        {
            Name = "Safe subject",
            Passed = problems.Count == 0,
            Detail = problems.Count == 0 ? "No problems found" : string.Join("; ", problems),
        };
    }

    public static bool IsYoung(string ageRange)
    {
        var digits = new string(ageRange.TakeWhile(char.IsDigit).ToArray());
        return int.TryParse(digits, out var from) && from <= 6;
    }
}
