using BookStudio.Core.Books;

namespace BookStudio.Tests.Books;

public sealed class CoverColoursTests
{
    [Fact]
    public void Every_cover_colour_keeps_white_title_text_readable()
    {
        foreach (var (name, hex) in CoverColours.All)
        {
            Assert.True(Contrast(hex, "#FFFFFF") >= 4.5, $"{name} {hex} is too light for white text");
        }
    }

    [Fact]
    public void Unknown_colours_fall_back_to_a_stable_pick_from_the_title()
    {
        Assert.Equal("#2F6B3A", CoverColours.For("#2f6b3a", "Cows"));
        var picked = CoverColours.For("#123456", "Cows");
        Assert.Contains(CoverColours.All, c => c.Hex == picked);
        Assert.Equal(picked, CoverColours.For(null, "Cows"));
    }

    private static double Contrast(string a, string b)
    {
        var (la, lb) = (Luminance(a), Luminance(b));
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    private static double Luminance(string hex)
    {
        var v = Convert.ToInt32(hex.TrimStart('#'), 16);
        double Channel(int shift)
        {
            var c = ((v >> shift) & 0xFF) / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel(16) + 0.7152 * Channel(8) + 0.0722 * Channel(0);
    }
}
