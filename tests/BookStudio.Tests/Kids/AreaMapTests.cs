using System.Net;
using System.Text.Json;
using BookStudio.Core.Books;
using BookStudio.Infrastructure.Imaging;
using BookStudio.Infrastructure.Kids;
using BookStudio.Tests.Shop;
using StbImageSharp;

namespace BookStudio.Tests.Kids;

/// <summary>The map of a page to colour: every dot belongs to an area, and colour stays inside the lines.</summary>
public sealed class AreaMapTests(ShopSite site) : IClassFixture<ShopSite>
{
    /// <summary>A white page with a round ball, and another ball with a gap in its line.</summary>
    private static GreyBitmap Page(int gap = 0)
    {
        var page = new GreyBitmap(600, 800);
        page.DrawEllipse(200, 200, 120, 120, 8);
        page.DrawEllipse(400, 550, 120, 120, 8);
        for (var y = 440; y < 450 && gap > 0; y++)
        {
            Array.Fill(page.Pixels, (byte)255, (y - 20) * 600 + 400, gap);
            Array.Fill(page.Pixels, (byte)255, y * 600 + 400, gap);
        }

        if (gap > 0)
        {
            for (var y = 420; y < 450; y++) Array.Fill(page.Pixels, (byte)255, y * 600 + 400, gap);
        }

        return page;
    }

    private static int At(AreaMap map, int x, int y) => map.Map[y * map.Lines.Width + x];

    [Fact]
    public void Each_ball_and_the_space_around_them_are_areas_of_their_own()
    {
        var map = AreaMap.Of(Page());
        Assert.Equal(3, map.Areas);
        Assert.Equal(3, new[] { At(map, 5, 5), At(map, 200, 200), At(map, 400, 550) }.Distinct().Count());
        Assert.DoesNotContain((ushort)0, map.Map); // Also under the lines.
        Assert.Equal(At(map, 5, 5), At(map, 595, 795));
        Assert.InRange(map.Largest, .7, .85);
    }

    [Fact]
    public void A_small_gap_is_closed_and_a_large_one_is_not()
    {
        var closed = AreaMap.Of(Page(gap: 3));
        Assert.Equal(3, closed.Areas);
        Assert.NotEqual(At(closed, 5, 5), At(closed, 400, 550));
        Assert.Equal(2, AreaMap.Of(Page(gap: 20)).Areas);
    }

    [Fact]
    public void What_is_too_small_for_a_finger_belongs_to_its_neighbour()
    {
        var page = Page();
        page.DrawEllipse(200, 200, 5, 5, 3);
        var map = AreaMap.Of(page);
        Assert.Equal(3, map.Areas);
        Assert.Equal(At(map, 160, 200), At(map, 200, 200));
    }

    [Fact]
    public void An_empty_page_and_a_black_one_have_one_area()
    {
        Assert.Equal((1, 1d), (AreaMap.Of(new GreyBitmap(50, 60)).Areas, AreaMap.Of(new GreyBitmap(50, 60)).Largest));
        Assert.Equal(1, AreaMap.Of(new GreyBitmap(50, 60, 0)).Areas);
    }

    [Fact]
    public void The_map_comes_back_from_its_picture_dot_for_dot()
    {
        var map = AreaMap.Of(Page());
        var back = ImageResult.FromMemory(map.MapPng(), ColorComponents.RedGreenBlue);
        for (var i = 0; i < map.Map.Length; i += 7) Assert.Equal(map.Map[i], back.Data[i * 3] * 256 + back.Data[i * 3 + 1]);
        Assert.Equal((AreaMap.Width, 1810), (AreaMap.Of(new GreyBitmap(2100, 2715).ToPng()).Lines.Width, AreaMap.Of(new GreyBitmap(2100, 2715).ToPng()).Lines.Height));
    }

    [Fact]
    public async Task A_phone_gets_the_lines_and_the_map_of_a_page_to_colour()
    {
        var phone = site.Browser(ownHeader: false);
        await site.RunAsync(async sp =>
        {
            var book = await KidsBooks.BookAsync(sp, BookType.Colouring, pages: 1, title: "Areas");
            var release = await KidsBooks.PublishAsync(sp, book);
            var page = (await phone.GetAsync($"/api/mobile/v1/books/{release.TitleId}", HttpStatusCode.OK)).GetProperty("pages")[0];
            var drawing = page.GetProperty("drawing");
            Assert.True(drawing.GetProperty("areas").GetInt32() >= 1);
            foreach (var name in new[] { "lines", "map" })
            {
                var file = await phone.GetAsync($"/api/mobile/v1/files/{drawing.GetProperty(name).GetString()}");
                Assert.Equal("image/png", file.Content.Headers.ContentType!.MediaType);
                Assert.Equal((drawing.GetProperty("width").GetInt32(), drawing.GetProperty("height").GetInt32()), ColourPicture.Size(await file.Content.ReadAsByteArrayAsync()));
            }

            var story = await KidsBooks.PublishAsync(sp, await KidsBooks.BookAsync(sp, pages: 1, title: "No areas"));
            Assert.Equal(JsonValueKind.Null, (await phone.GetAsync($"/api/mobile/v1/books/{story.TitleId}", HttpStatusCode.OK)).GetProperty("pages")[0].GetProperty("drawing").ValueKind);
        });
    }
}
