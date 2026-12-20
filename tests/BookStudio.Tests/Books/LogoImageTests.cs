using BookStudio.Infrastructure.Imaging;
using BookStudio.Infrastructure.Layout;
using StbImageSharp;

namespace BookStudio.Tests.Books;

/// <summary>A round badge on white paper gets a see-through background, so it sits on any cover colour.</summary>
public sealed class LogoImageTests
{
    /// <summary>A blue disc on white, with a white dot in the middle (white inside the logo must stay).</summary>
    private static byte[] Badge(int size)
    {
        var rgb = new byte[size * size * 3];
        var centre = size / 2.0;
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var d = Math.Sqrt((x - centre) * (x - centre) + (y - centre) * (y - centre));
                var blue = d < size * 0.4 && d > size * 0.05;
                var i = (y * size + x) * 3;
                (rgb[i], rgb[i + 1], rgb[i + 2]) = blue ? ((byte)20, (byte)60, (byte)200) : ((byte)252, (byte)252, (byte)252);
            }
        }

        return PngWriter.WriteRgb(size, size, rgb, 300);
    }

    private static ImageResult Read(byte[] png) => ImageResult.FromMemory(png, ColorComponents.RedGreenBlueAlpha);

    private static byte Alpha(ImageResult image, int x, int y) => image.Data[(y * image.Width + x) * 4 + 3];

    [Fact]
    public void White_around_a_round_logo_becomes_see_through_and_is_trimmed()
    {
        var original = Badge(400);
        Assert.False(LogoImage.HasClearCorners(original));

        var prepared = LogoImage.Prepare(original);
        var image = Read(prepared);

        Assert.True(LogoImage.HasClearCorners(prepared));
        Assert.InRange(image.Width, 315, 325); // the disc is 320 px across; the white margin is gone
        Assert.Equal(255, Alpha(image, image.Width / 2, image.Height / 2)); // white inside the logo stays
        Assert.Equal(255, Alpha(image, image.Width / 2, image.Height / 4)); // the blue stays
    }

    [Fact]
    public void A_large_logo_is_made_smaller_for_print()
    {
        var image = Read(LogoImage.Prepare(Badge(2400)));
        Assert.Equal(LogoImage.MaxSide, Math.Max(image.Width, image.Height));
    }

    [Fact]
    public void A_round_logo_is_printed_on_its_own_on_every_cover_part()
    {
        var drawing = new GreyBitmap(400, 600).ToPng();
        var book = new LayoutBook("Cows", null, "Dhi-Ruv’s Adventure", "3-6", 2026, new BookStudio.Core.Publishing.AiDisclosure(), [drawing, drawing], "Back", "#1F5FA8", LogoImage.Prepare(Badge(400)));

        Assert.True(book.LogoCutOut);
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(ColouringBookLayout.Cover(book), 0, 4));
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(ColouringBookLayout.Interior(book), 0, 4));
    }
}
