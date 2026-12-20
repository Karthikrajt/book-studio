using BookStudio.Core.Books;
using BookStudio.Infrastructure.Imaging;

namespace BookStudio.Tests.Books;

/// <summary>KDP's cover rules: size, spine, barcode area and picture sharpness.</summary>
public sealed class CoverRulesTests
{
    [Fact]
    public void A_standard_ai_picture_is_enlarged_to_print_at_300_dpi()
    {
        // 1024 × 1536 fits the 7.3 × 6.9 in picture card at about 222 DPI.
        Assert.Equal(222, CoverRules.EffectiveDpi(1024, 1536));
        Assert.Equal(2, CoverRules.UpscaleFactor(1024, 1536));
        Assert.Equal(1, CoverRules.UpscaleFactor(2400, 3600));
        Assert.Equal(3, CoverRules.UpscaleFactor(300, 300));
    }

    [Fact]
    public void Checks_explain_the_spine_and_flag_a_picture_that_is_too_small()
    {
        var thin = CoverRules.Check(34, 1024, 1536);
        Assert.All(thin, c => Assert.True(c.Passed));
        Assert.Contains("left plain", thin.Single(c => c.Name == "Spine").Detail);
        Assert.Contains("enlarged", thin.Single(c => c.Name == "Picture sharpness").Detail);

        var thick = CoverRules.Check(106, null, null);
        Assert.Contains("title on it", thick.Single(c => c.Name == "Spine").Detail);

        var tiny = CoverRules.Check(34, 400, 600);
        Assert.False(tiny.Single(c => c.Name == "Picture sharpness").Passed);
    }

    [Fact]
    public void Enlarging_a_picture_keeps_its_colours_and_multiplies_its_size()
    {
        var rgb = new byte[4 * 4 * 3];
        for (var i = 0; i < rgb.Length; i += 3)
        {
            (rgb[i], rgb[i + 1], rgb[i + 2]) = ((byte)200, (byte)100, (byte)50);
        }

        var png = PngWriter.WriteRgb(4, 4, rgb, 72);
        var big = ColourPicture.Enlarge(png, 2, 300);
        Assert.Equal((8, 8), ColourPicture.Size(big));
        var decoded = StbImageSharp.ImageResult.FromMemory(big, StbImageSharp.ColorComponents.RedGreenBlue);
        Assert.Equal(new byte[] { 200, 100, 50 }, decoded.Data[..3]);
        Assert.Same(png, ColourPicture.Enlarge(png, 1, 300));
    }
}
