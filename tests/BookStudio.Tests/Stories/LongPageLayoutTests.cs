using BookStudio.Core.Books;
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

    [Fact]
    public void The_picture_check_hears_how_much_of_the_page_the_words_really_cover()
    {
        Assert.Equal(20, StoryBookLayout.WordsPercent("Whoosh! Somebody in the town needed help."));
        Assert.InRange(StoryBookLayout.WordsPercent(string.Join(' ', Enumerable.Repeat("wondering", 40))), 25, 35);
        Assert.Equal(35, StoryBookLayout.WordsPercent(string.Join(' ', Enumerable.Repeat("wondering", 200))));
    }

    private static readonly byte[] Picture = QrCode.Png("https://example.com");
}
