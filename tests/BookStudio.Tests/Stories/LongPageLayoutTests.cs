using BookStudio.Core.Books;
using BookStudio.Core.Comics;
using BookStudio.Infrastructure.Layout;
using BookStudio.Infrastructure.Imaging;
using BookStudio.Tests.Support;

namespace BookStudio.Tests.Stories;

/// <summary>The longest page for ages 9-12 still fits: one sheet a page, in the printed book and on home paper.</summary>
public sealed class LongPageLayoutTests
{
    [Theory]
    [InlineData("English", "Top")]
    [InlineData("English", "Bottom")]
    [InlineData("Tamil", "Bottom")]
    public void The_longest_words_never_spill_onto_a_second_sheet(string language, string placement)
    {
        var word = language == "Tamil" ? "நண்பர்களுடன்" : "wondering";
        var words = string.Join(' ', Enumerable.Repeat(word, StoryRules.MaxWordsPerPage("9-12")));
        int Pages(string text, PrintableSize? paper) => PdfInspector.Read(StoryBookLayout.Interior(
            new StoryLayoutBook("Long", null, "Pen", "9-12", 2026, new Core.Publishing.AiDisclosure(),
                [.. Enumerable.Repeat(new StoryLayoutPage(Picture, text, placement), 12)]) { Paper = paper })).PageCount;

        foreach (var paper in new[] { null, PrintableSize.A4, PrintableSize.Letter })
        {
            Assert.Equal(Pages("Short.", paper), Pages(words, paper));
        }
    }

    /// <summary>Cover, welcome page, characters, the pages, "The End", the questions, what it helps with, certificate and goodbye page.</summary>
    [Theory]
    [InlineData("a4", 20)]
    [InlineData("a4", 35)]
    [InlineData("a4", 45)]
    [InlineData("letter", 20)]
    [InlineData("letter", 35)]
    [InlineData("letter", 45)]
    [InlineData("letter", 90)]
    public void A_printable_story_has_the_samples_pages_and_one_sheet_a_page(string paper, int words)
    {
        var size = PrintableSize.ForKey(paper)!;
        var text = string.Join(' ', Enumerable.Repeat("wondering", words));
        Assert.Equal(12 + 8, PdfInspector.Read(StoryBookLayout.Interior(Printable("3-6", text) with { Paper = size })).PageCount);
        Assert.Equal(12 + 7, PdfInspector.Read(StoryBookLayout.Interior(Printable(GrownUps.AgeRange, text) with { Paper = size })).PageCount);
    }

    [Fact]
    public void The_printed_book_and_a_collection_keep_their_own_pages()
    {
        var book = Printable("3-6", "Short.");
        Assert.Equal(StoryRules.InteriorPages(12), PdfInspector.Read(StoryBookLayout.Interior(book)).PageCount);

        // Cover, welcome page, characters, contents, two stories, what it helps with, certificate and goodbye page.
        var story = new CollectionLayoutStory("A story", [new CollectionLayoutPart(Picture, ["Goodnight, stars."])], "Goodnight");
        Assert.Equal(9, PdfInspector.Read(StoryBookLayout.CollectionInterior(book with { Paper = PrintableSize.A4, Pages = [] }, [story, story])).PageCount);
    }

    /// <summary>Cover, welcome page, characters, the comic pages, "The End", the questions, make your own, what it helps with, certificate and goodbye page.</summary>
    [Theory]
    [InlineData("a4")]
    [InlineData("letter")]
    public void A_printable_comic_keeps_every_page_on_one_sheet(string paper)
    {
        var spec = new ComicPageSpec { Layout = ComicLayouts.Four, Panels = [.. Enumerable.Range(0, 4).Select(_ => new ComicPanel { Scene = "A scene" })] };
        var sheet = ComicSvg.Page(new ComicLayoutPage(spec, [Picture, Picture, Picture, Picture])).Sheet;
        var pdf = StoryBookLayout.Interior(Printable("3-6", "") with { Paper = PrintableSize.ForKey(paper), Pages = [], ComicPages = [sheet, sheet, sheet] });
        Assert.Equal(3 + 9, PdfInspector.Read(pdf).PageCount);
    }

    private static StoryLayoutBook Printable(string ages, string text) =>
        new("Long", null, "Pen", ages, 2026, new Core.Publishing.AiDisclosure(), [.. Enumerable.Repeat(new StoryLayoutPage(Picture, text, StoryRules.Bottom), 12)])
        {
            FrontCover = Picture,
            Cover = new LayoutBook("Long", null, "Pen", ages, 2026, new Core.Publishing.AiDisclosure(), [Picture], "Back",
                Texts: new Infrastructure.Settings.StoryTexts().On(new Infrastructure.Settings.BookTexts(), "PICTURE STORY", "12 story pages")),
        };

    [Fact]
    public void The_picture_check_hears_how_much_of_the_page_the_words_really_cover()
    {
        Assert.Equal(20, StoryBookLayout.WordsPercent("Whoosh! Somebody in the town needed help."));
        Assert.InRange(StoryBookLayout.WordsPercent(string.Join(' ', Enumerable.Repeat("wondering", 40))), 25, 35);
        Assert.Equal(35, StoryBookLayout.WordsPercent(string.Join(' ', Enumerable.Repeat("wondering", 200))));
    }

    private static readonly byte[] Picture = QrCode.Png("https://example.com");
}
