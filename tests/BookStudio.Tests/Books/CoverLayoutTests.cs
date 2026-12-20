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
}
