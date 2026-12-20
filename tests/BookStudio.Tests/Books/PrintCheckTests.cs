using BookStudio.Core.Books;
using BookStudio.Infrastructure.Imaging;
using BookStudio.Infrastructure.Layout;
using BookStudio.Infrastructure.Settings;
using BookStudio.Tests.Support;

namespace BookStudio.Tests.Books;

/// <summary>Phase 7: print specs from Settings (paper) and measurable checks of the print PDFs.</summary>
public sealed class PrintCheckTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    private static LayoutBook Book(int drawings, string paper = PrintSpec.WhitePaper)
    {
        var drawing = new GreyBitmap(400, 600).ToPng();
        return new LayoutBook("Cows", "Ten cows", "Pen", "3-6", 2026, new BookStudio.Core.Publishing.AiDisclosure(),
            Enumerable.Repeat(drawing, drawings).ToList(), "Back", "#1F5FA8", null, 0, new BookTexts()) { Paper = paper };
    }

    [Fact]
    public void The_interior_pdf_has_the_expected_pages_size_fonts_and_pictures()
    {
        var facts = PdfInspector.Read(ColouringBookLayout.Interior(Book(12)));

        Assert.Equal(PrintSpec.InteriorPages(12, blankBacks: true), facts.PageCount);
        Assert.All(facts.PageSizes, s => Assert.Equal((8.5, 11.0), s));
        Assert.Contains("Nunito-Regular", facts.Fonts);
        Assert.Empty(facts.FontsNotEmbedded);
        Assert.All(PrintCheck.Interior(facts, 12, blankBacks: true), c => Assert.True(c.Passed, c.Name + ": " + c.Detail));
    }

    [Fact]
    public void A_wrong_page_count_fails_its_check()
    {
        var facts = PdfInspector.Read(ColouringBookLayout.Interior(Book(12)));
        var checks = PrintCheck.Interior(facts, 20, blankBacks: true);
        Assert.False(checks.Single(c => c.Name == "Interior page count").Passed);
    }

    [Theory]
    [InlineData(PrintSpec.WhitePaper)]
    [InlineData(PrintSpec.CreamPaper)]
    public void The_cover_is_sized_for_the_page_count_and_paper(string paper)
    {
        var book = Book(40, paper);
        var interior = PrintSpec.InteriorPages(40, blankBacks: true);
        var facts = PdfInspector.Read(ColouringBookLayout.Cover(book));

        var (width, height) = PrintSpec.CoverSize(interior, paper);
        Assert.InRange(facts.PageSizes.Single().Width, width - PrintCheck.Tolerance, width + PrintCheck.Tolerance);
        Assert.InRange(facts.PageSizes.Single().Height, height - PrintCheck.Tolerance, height + PrintCheck.Tolerance);
        Assert.All(PrintCheck.Cover(facts, interior, paper), c => Assert.True(c.Passed, c.Name + ": " + c.Detail));
    }

    [Fact]
    public void Cream_paper_makes_a_wider_spine() =>
        Assert.True(PrintSpec.SpineWidth(100, PrintSpec.CreamPaper) > PrintSpec.SpineWidth(100, PrintSpec.WhitePaper));

    [Fact]
    public async Task A_new_drafts_print_files_pass_the_checks()
    {
        await using var services = new TestServices(database);
        var bookId = await TestBooks.DraftAsync(services);
        using var scope = services.Scope();
        var book = await TestBooks.LoadAsync(services, scope, bookId);

        var checks = await services.Get<PrintChecker>(scope).CheckAsync(book.CurrentVersion!);
        Assert.NotEmpty(checks);
        Assert.All(checks, c => Assert.True(c.Passed, c.Name + ": " + c.Detail));
    }

    [Fact]
    public void An_unknown_paper_is_refused_in_settings() =>
        Assert.NotNull(new BookDefaults { Paper = "Glossy" }.Problem());
}
