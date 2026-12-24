using BookStudio.Infrastructure.Imaging;

namespace BookStudio.Tests.Books;

/// <summary>The app's own free checks of a colour picture (Phase 25, step 6).</summary>
public sealed class PictureInspectorTests
{
    private static byte[] Picture(int size, Func<int, int, (int R, int G, int B)> colour)
    {
        var rgb = new byte[size * size * 3];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var (r, g, b) = colour(x, y);
                (rgb[(y * size + x) * 3], rgb[(y * size + x) * 3 + 1], rgb[(y * size + x) * 3 + 2]) = ((byte)r, (byte)g, (byte)b);
            }
        }

        return PngWriter.WriteRgb(size, size, rgb, 72);
    }

    private static string Failed(byte[] picture, int min = 200, bool fills = true) =>
        string.Join(",", PictureInspector.Check(picture, min, min, fills).Where(c => !c.Passed).Select(c => c.Name));

    private static readonly byte[] Scene = Picture(200, (x, y) => (x, y, 120));

    private static readonly byte[] Framed = Picture(200, (x, y) => x is < 10 or >= 190 || y is < 10 or >= 190 ? (255, 255, 255) : (x, y, 120));

    [Fact]
    public void A_full_picture_passes() => Assert.Equal("", Failed(Scene));

    [Fact]
    public void A_white_frame_fails_on_a_story_page_but_not_on_a_comic_page()
    {
        Assert.Equal(PictureInspector.EdgesCheck, Failed(Framed));
        Assert.Equal("", Failed(Framed, fills: false));
    }

    [Fact]
    public void A_white_sky_alone_is_not_a_frame() =>
        Assert.Equal("", Failed(Picture(200, (x, y) => y < 80 ? (255, 255, 255) : (x, y, 90))));

    [Fact]
    public void Empty_and_broken_files_are_unusable_and_a_small_one_is_only_flagged()
    {
        var blank = PictureInspector.Check(Picture(200, (_, _) => (240, 240, 240)), 200, 200, true);
        var broken = PictureInspector.Check([1, 2, 3], 200, 200, true);
        var small = PictureInspector.Check(Scene, 1024, 1024, true);
        Assert.True(PictureInspector.Unusable(blank));
        Assert.True(PictureInspector.Unusable(broken));
        Assert.False(PictureInspector.Unusable(small));
        Assert.False(Assert.Single(small).Passed);
    }
}
