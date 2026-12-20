namespace BookStudio.Core.Books;

/// <summary>What a print PDF holds, read from the file itself (see <c>PdfInspector</c> in Infrastructure).</summary>
/// <param name="PageSizes">Each page's size in inches, in order.</param>
/// <param name="Fonts">Font names used.</param>
/// <param name="FontsNotEmbedded">Fonts used without the font file inside the PDF.</param>
/// <param name="Images">How many pictures the file holds.</param>
public sealed record PdfFacts(IReadOnlyList<(double Width, double Height)> PageSizes, IReadOnlyList<string> Fonts, IReadOnlyList<string> FontsNotEmbedded, int Images)
{
    public int PageCount => PageSizes.Count;
}

/// <summary>Measurable checks of the print files against the print specification: page count, page and cover sizes,
/// embedded fonts and pictures. Deterministic, so no AI judgement is involved.</summary>
public static class PrintCheck
{
    /// <summary>Sizes may differ by this much (inches) from the expected size.</summary>
    public const double Tolerance = 0.02;

    public static List<PageCheck> Interior(PdfFacts pdf, int drawings, bool blankBacks)
    {
        var expectedPages = PrintSpec.InteriorPages(drawings, blankBacks);
        var wrongSize = pdf.PageSizes.Select((s, i) => (s, i)).Where(x => !Near(x.s, (PrintSpec.TrimWidth, PrintSpec.TrimHeight))).Select(x => x.i + 1).ToList();
        return
        [
            new() { Name = "Interior page count", Passed = pdf.PageCount == expectedPages, Detail = $"{pdf.PageCount} pages (expected {expectedPages}; KDP needs at least {PrintSpec.MinPages} and an even number)" },
            new() { Name = "Interior page size", Passed = pdf.PageCount > 0 && wrongSize.Count == 0, Detail = wrongSize.Count == 0 ? $"Every page is {PrintSpec.TrimWidth} × {PrintSpec.TrimHeight} in" : $"Wrong size on page(s) {string.Join(", ", wrongSize.Take(10))}" },
            Fonts(pdf),
            new() { Name = "Pictures in the file", Passed = pdf.Images >= drawings, Detail = $"{pdf.Images} picture(s) for {drawings} drawing(s)" },
        ];
    }

    public static List<PageCheck> Cover(PdfFacts pdf, int interiorPages, string? paper)
    {
        var (width, height) = PrintSpec.CoverSize(interiorPages, paper);
        var size = pdf.PageSizes.FirstOrDefault();
        return
        [
            new() { Name = "Cover is one page", Passed = pdf.PageCount == 1, Detail = $"{pdf.PageCount} page(s)" },
            new() { Name = "Cover size", Passed = pdf.PageCount > 0 && Near(size, (width, height)), Detail = $"{size.Width:0.###} × {size.Height:0.###} in (expected {width:0.###} × {height:0.###} in for {interiorPages} pages on {paper ?? PrintSpec.WhitePaper} paper)" },
            Fonts(pdf),
        ];
    }

    private static PageCheck Fonts(PdfFacts pdf) => new()
    {
        Name = "Fonts embedded",
        Passed = pdf.FontsNotEmbedded.Count == 0,
        Detail = pdf.FontsNotEmbedded.Count == 0 ? $"{pdf.Fonts.Count} font(s), all inside the file" : "Not embedded: " + string.Join(", ", pdf.FontsNotEmbedded),
    };

    private static bool Near((double Width, double Height) a, (double Width, double Height) b) =>
        Math.Abs(a.Width - b.Width) <= Tolerance && Math.Abs(a.Height - b.Height) <= Tolerance;
}
