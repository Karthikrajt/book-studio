using BookStudio.Core.Books;
using BookStudio.Infrastructure.Imaging;
using BookStudio.Infrastructure.Layout;
using BookStudio.Infrastructure.Settings;
using StbImageSharp;

namespace BookStudio.Tests.Books;

/// <summary>The printed header on a full-picture cover stays inside the part the picture prompt keeps open, so the
/// words and logo never cover the characters.</summary>
public sealed class CoverLayoutTests
{
    private static byte[] Solid(int w, int h, byte r, byte g, byte b)
    {
        var rgb = new byte[w * h * 3];
        for (var i = 0; i < rgb.Length; i += 3)
        {
            (rgb[i], rgb[i + 1], rgb[i + 2]) = (r, g, b);
        }

        return PngWriter.WriteRgb(w, h, rgb, 300);
    }

    [Theory]
    [InlineData("Monsoon Puddle Friends", "A Rainy Garden Colouring Adventure")]
    [InlineData("The Very Long Monsoon Puddle Friends Adventure Book", "A Rainy Garden Colouring Adventure")]
    public void The_header_ends_above_the_open_part_of_the_picture(string title, string subtitle)
    {
        var drawing = new GreyBitmap(400, 600).ToPng();
        var book = new LayoutBook(title, subtitle, "Dhi-Ruv’s Adventure", "4-8", 2026, new BookStudio.Core.Publishing.AiDisclosure(),
            [drawing, drawing], "Back", "#1F5FA8", Solid(200, 200, 200, 30, 30), 0, new BookTexts())
        {
            CoverArt = Solid(86, 112, 255, 0, 255),
            FullPicture = true,
            Series = "Everyday India in Colour",
        };

        var png = ImageResult.FromMemory(ColouringBookLayout.FrontCoverImage(book, 40), ColorComponents.RedGreenBlue);
        var lastHeaderRow = 0;
        for (var y = 0; y < png.Height * 0.7; y++)
        {
            for (var x = (int)(png.Width * 0.3); x < png.Width * 0.7; x++)
            {
                var i = (y * png.Width + x) * 3;
                if (!(png.Data[i] > 230 && png.Data[i + 1] < 30 && png.Data[i + 2] > 230))
                {
                    lastHeaderRow = y;
                    break;
                }
            }
        }

        var share = 100.0 * lastHeaderRow / png.Height;
        Assert.True(share < CoverLayoutPrompt.HeaderShare, $"The header reaches {share:0}% of the height; the picture keeps only {CoverLayoutPrompt.HeaderShare}% open.");
    }

    [Fact]
    public void The_prompt_names_the_words_and_keeps_the_logo_for_colours_only()
    {
        var text = CoverLayoutPrompt.For("Dhi-Ruv’s Adventure", "Everyday India in Colour", "Monsoon Puddle Friends", "A Rainy Garden", "4-8", withLogo: true);
        Assert.Contains("\"Monsoon Puddle Friends\"", text);
        Assert.Contains("\"Everyday India in Colour\"", text);
        Assert.Contains($"top {CoverLayoutPrompt.HeaderShare}%", text);
        Assert.Contains("do not draw the logo", text);
        Assert.DoesNotContain("reference picture", CoverLayoutPrompt.For("B", null, "T", null, "3-6", withLogo: false));
    }

    private static LayoutBook FullBook(byte[]? logo) =>
        new("Monsoon Puddle Friends", "A Rainy Garden Colouring Adventure", "Dhi-Ruv’s Adventure", "4-8", 2026, new BookStudio.Core.Publishing.AiDisclosure(),
            [new GreyBitmap(400, 600).ToPng()], "Back", "#1F5FA8", logo, 0, new BookTexts())
        {
            CoverArt = Solid(86, 112, 255, 0, 255),
            FullPicture = true,
            Series = "Everyday India in Colour",
        };

    /// <summary>Share of pixels in a box (fractions of the page) that are not the magenta picture.</summary>
    private static double Printed(ImageResult png, double x0, double y0, double x1, double y1)
    {
        int printed = 0, all = 0;
        for (var y = (int)(png.Height * y0); y < png.Height * y1; y++)
        {
            for (var x = (int)(png.Width * x0); x < png.Width * x1; x++)
            {
                var i = (y * png.Width + x) * 3;
                all++;
                if (!(png.Data[i] > 230 && png.Data[i + 1] < 30 && png.Data[i + 2] > 230))
                {
                    printed++;
                }
            }
        }

        return (double)printed / all;
    }

    [Fact]
    public void The_logo_sits_bottom_left_and_the_ages_badge_bottom_right()
    {
        var logo = Solid(200, 200, 20, 160, 40);
        var png = ImageResult.FromMemory(ColouringBookLayout.FrontCoverImage(FullBook(logo), 40), ColorComponents.RedGreenBlue);

        Assert.True(Printed(png, 0.03, 0.82, 0.22, 0.97) > 0.5, "No logo in the bottom-left corner.");
        Assert.True(Printed(png, 0.80, 0.84, 0.95, 0.96) > 0.5, "No ages badge in the bottom-right corner.");
        Assert.True(Printed(png, 0.80, 0.42, 0.97, 0.62) < 0.02, "Something is still printed on the right edge around the middle.");
    }

    [Fact]
    public void Without_a_logo_the_bottom_left_corner_stays_picture()
    {
        var png = ImageResult.FromMemory(ColouringBookLayout.FrontCoverImage(FullBook(null), 40), ColorComponents.RedGreenBlue);
        Assert.True(Printed(png, 0.03, 0.82, 0.22, 0.97) < 0.02);
    }

    [Theory]
    [InlineData("Monsoon Puddle Friends", "Monsoon", "Puddle Friends")]
    [InlineData("Onam", "Onam", "")]
    [InlineData("  Happy  Farm ", "Happy", "Farm")]
    public void The_title_splits_into_two_colours_at_the_first_word(string title, string first, string rest) =>
        Assert.Equal((first, rest), ColouringBookLayout.SplitFirstWord(title));

    [Fact]
    public void The_prompt_keeps_both_bottom_corners_clear()
    {
        var text = CoverLayoutPrompt.For("Dhi-Ruv’s Adventure", null, "T", null, "4-8", withLogo: true);
        Assert.Contains("bottom-left corner clear", text);
        Assert.Contains("bottom-right corner clear for a round \"Ages 4-8\" badge", text);
        Assert.DoesNotContain("right edge around the middle", text);
    }

    [Fact]
    public void With_painted_words_the_front_prints_only_the_logo_and_the_badge()
    {
        var book = FullBook(Solid(200, 200, 20, 160, 40)) with { WordsInPicture = true };
        var png = ImageResult.FromMemory(ColouringBookLayout.FrontCoverImage(book, 40), ColorComponents.RedGreenBlue);

        Assert.True(Printed(png, 0.05, 0.0, 0.95, 0.6) < 0.01, "Words are printed over a picture that already has them.");
        Assert.True(Printed(png, 0.03, 0.82, 0.22, 0.97) > 0.5, "No logo in the bottom-left corner.");
        Assert.True(Printed(png, 0.80, 0.84, 0.95, 0.96) > 0.5, "No ages badge in the bottom-right corner.");
    }

    [Fact]
    public void The_painted_words_prompt_spells_out_every_word_and_is_marked()
    {
        var text = CoverLayoutPrompt.ForPaintedWords("Dhi-Ruv’s Adventure", "Everyday India in Colour", "Monsoon Puddle Friends", "A Rainy Garden Colouring Adventure", "4-8", withLogo: true);
        Assert.True(CoverLayoutPrompt.HasPaintedWords(text));
        Assert.Contains("\"Dhi-Ruv’s Adventure\"", text);
        Assert.Contains("\"Adventure\" in white on a red ribbon", text);
        Assert.Contains("\"Everyday India in Colour\"", text);
        Assert.Contains("\"Monsoon\" in navy blue and \"Puddle Friends\" in red", text);
        Assert.Contains("\"A Rainy Garden Colouring Adventure\"", text);
        Assert.Contains("bottom-left corner clear", text);
        Assert.Contains("do not draw the logo", text);
        Assert.False(CoverLayoutPrompt.HasPaintedWords(CoverLayoutPrompt.For("B", null, "T", null, "3-6", withLogo: false)));
    }

    [Fact]
    public void The_cover_check_asks_for_the_exact_painted_words()
    {
        var words = CoverLayoutPrompt.PaintedWords("Dhi-Ruv’s Adventure", " ", "Monsoon Puddle Friends", null);
        Assert.Equal(["Dhi-Ruv’s Adventure", "Monsoon Puddle Friends"], words);
        var rule = CoverLayoutPrompt.TextRule(words);
        Assert.Contains("\"Monsoon Puddle Friends\"", rule);
        Assert.Contains("misspelt", rule);
        Assert.Equal("no text or letters", CoverLayoutPrompt.TextRule(null));
    }
}

