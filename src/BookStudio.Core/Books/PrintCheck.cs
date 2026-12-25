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

    public static List<PageCheck> Interior(PdfFacts pdf, int drawings, bool blankBacks, int answerPages = 0) =>
        Interior(pdf, drawings, PrintSpec.InteriorPages(drawings, blankBacks, answerPages));

    /// <param name="pictures">The pictures the file must hold.</param>
    public static List<PageCheck> Interior(PdfFacts pdf, int pictures, int expectedPages)
    {
        var wrongSize = pdf.PageSizes.Select((s, i) => (s, i)).Where(x => !Near(x.s, (PrintSpec.TrimWidth, PrintSpec.TrimHeight))).Select(x => x.i + 1).ToList();
        return
        [
            new() { Name = "Interior page count", Passed = pdf.PageCount == expectedPages, Detail = $"{pdf.PageCount} pages (expected {expectedPages}; KDP needs at least {PrintSpec.MinPages} and an even number)" },
            new() { Name = "Interior page size", Passed = pdf.PageCount > 0 && wrongSize.Count == 0, Detail = wrongSize.Count == 0 ? $"Every page is {PrintSpec.TrimWidth} × {PrintSpec.TrimHeight} in" : $"Wrong size on page(s) {string.Join(", ", wrongSize.Take(10))}" },
            Fonts(pdf),
            new() { Name = "Pictures in the file", Passed = pdf.Images >= pictures, Detail = $"{pdf.Images} picture(s) for {pictures} drawing(s)" },
        ];
    }

    public static List<PageCheck> Cover(PdfFacts pdf, int interiorPages, string? paper, double? spinePerPage = null)
    {
        var (width, height) = PrintSpec.CoverSize(interiorPages, paper);
        width += spinePerPage is { } perPage ? interiorPages * (perPage - PrintSpec.SpinePerPage(paper)) : 0;
        var size = pdf.PageSizes.FirstOrDefault();
        return
        [
            new() { Name = "Cover is one page", Passed = pdf.PageCount == 1, Detail = $"{pdf.PageCount} page(s)" },
            new() { Name = "Cover size", Passed = pdf.PageCount > 0 && Near(size, (width, height)), Detail = $"{size.Width:0.###} × {size.Height:0.###} in (expected {width:0.###} × {height:0.###} in for {interiorPages} pages on {paper ?? PrintSpec.WhitePaper} paper)" },
            Fonts(pdf),
        ];
    }

    /// <summary>A picture story's interior: square pages with bleed, and the page count from <see cref="StoryRules"/>.</summary>
    public static List<PageCheck> StoryInterior(PdfFacts pdf, int storyPages)
    {
        var expectedPages = StoryRules.InteriorPages(storyPages);
        var size = (StoryRules.PageWidthWithBleed, StoryRules.PageHeightWithBleed);
        var wrongSize = pdf.PageSizes.Select((s, i) => (s, i)).Where(x => !Near(x.s, size)).Select(x => x.i + 1).ToList();
        return
        [
            new() { Name = "Interior page count", Passed = pdf.PageCount == expectedPages, Detail = $"{pdf.PageCount} pages (expected {expectedPages}; KDP needs at least {PrintSpec.MinPages} and an even number)" },
            new() { Name = "Interior page size", Passed = pdf.PageCount > 0 && wrongSize.Count == 0, Detail = wrongSize.Count == 0 ? $"Every page is {StoryRules.PageWidthWithBleed} × {StoryRules.PageHeightWithBleed} in ({StoryRules.TrimSize} in square with bleed)" : $"Wrong size on page(s) {string.Join(", ", wrongSize.Take(10))}" },
            Fonts(pdf),
            new() { Name = "Pictures in the file", Passed = pdf.Images >= storyPages, Detail = $"{pdf.Images} picture(s) for {storyPages} story page(s)" },
        ];
    }

    /// <summary>A story collection's interior: square pages with bleed, KDP's minimum and an even count (the stories
    /// flow, so the count is whatever they fill), and a picture for every story picture.</summary>
    public static List<PageCheck> CollectionInterior(PdfFacts pdf, int pictures)
    {
        var size = (StoryRules.PageWidthWithBleed, StoryRules.PageHeightWithBleed);
        var wrongSize = pdf.PageSizes.Select((s, i) => (s, i)).Where(x => !Near(x.s, size)).Select(x => x.i + 1).ToList();
        return
        [
            new() { Name = "Interior page count", Passed = pdf.PageCount >= PrintSpec.MinPages && pdf.PageCount % 2 == 0, Detail = $"{pdf.PageCount} pages (KDP needs at least {PrintSpec.MinPages} and an even number)" },
            new() { Name = "Interior page size", Passed = pdf.PageCount > 0 && wrongSize.Count == 0, Detail = wrongSize.Count == 0 ? $"Every page is {StoryRules.PageWidthWithBleed} × {StoryRules.PageHeightWithBleed} in ({StoryRules.TrimSize} in square with bleed)" : $"Wrong size on page(s) {string.Join(", ", wrongSize.Take(10))}" },
            Fonts(pdf),
            new() { Name = "Pictures in the file", Passed = pdf.Images >= pictures, Detail = $"{pdf.Images} picture(s) for {pictures} story picture(s)" },
        ];
    }

    /// <summary>A picture story's full cover: square front and back, premium-colour spine.</summary>
    public static List<PageCheck> StoryCover(PdfFacts pdf, int interiorPages)
    {
        var (width, height) = StoryRules.CoverSize(interiorPages);
        var size = pdf.PageSizes.FirstOrDefault();
        return
        [
            new() { Name = "Cover is one page", Passed = pdf.PageCount == 1, Detail = $"{pdf.PageCount} page(s)" },
            new() { Name = "Cover size", Passed = pdf.PageCount > 0 && Near(size, (width, height)), Detail = $"{size.Width:0.###} × {size.Height:0.###} in (expected {width:0.###} × {height:0.###} in for {interiorPages} premium colour pages)" },
            Fonts(pdf),
        ];
    }

    /// <summary>A comic's interior (Phase 22): 8.5 × 11 in pages with bleed, the page count from
    /// <see cref="Comics.ComicRules"/>, and the panels' pictures.</summary>
    public static List<PageCheck> ComicInterior(PdfFacts pdf, int comicPages)
    {
        var expectedPages = Comics.ComicRules.InteriorPages(comicPages);
        var size = (Comics.ComicRules.PageWidthWithBleed, Comics.ComicRules.PageHeightWithBleed);
        var wrongSize = pdf.PageSizes.Select((s, i) => (s, i)).Where(x => !Near(x.s, size)).Select(x => x.i + 1).ToList();
        return
        [
            new() { Name = "Interior page count", Passed = pdf.PageCount == expectedPages, Detail = $"{pdf.PageCount} pages (expected {expectedPages}; KDP needs at least {PrintSpec.MinPages} and an even number)" },
            new() { Name = "Interior page size", Passed = pdf.PageCount > 0 && wrongSize.Count == 0, Detail = wrongSize.Count == 0 ? $"Every page is {Comics.ComicRules.PageWidthWithBleed} × {Comics.ComicRules.PageHeightWithBleed} in ({Comics.ComicRules.TrimWidth} × {Comics.ComicRules.TrimHeight} in with bleed)" : $"Wrong size on page(s) {string.Join(", ", wrongSize.Take(10))}" },
            Fonts(pdf),
            new() { Name = "Pictures in the file", Passed = pdf.Images >= comicPages, Detail = $"{pdf.Images} picture(s) for {comicPages} comic page(s)" },
        ];
    }

    /// <summary>A comic's full cover: 8.5 × 11 in front and back, premium-colour spine.</summary>
    public static List<PageCheck> ComicCover(PdfFacts pdf, int interiorPages)
    {
        var (width, height) = Comics.ComicRules.CoverSize(interiorPages);
        var size = pdf.PageSizes.FirstOrDefault();
        return
        [
            new() { Name = "Cover is one page", Passed = pdf.PageCount == 1, Detail = $"{pdf.PageCount} page(s)" },
            new() { Name = "Cover size", Passed = pdf.PageCount > 0 && Near(size, (width, height)), Detail = $"{size.Width:0.###} × {size.Height:0.###} in (expected {width:0.###} × {height:0.###} in for {interiorPages} premium colour pages)" },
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
