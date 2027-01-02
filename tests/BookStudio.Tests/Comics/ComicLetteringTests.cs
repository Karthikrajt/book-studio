using BookStudio.Core.Comics;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Imaging;
using BookStudio.Infrastructure.Layout;
using BookStudio.Infrastructure.Settings;

namespace BookStudio.Tests.Comics;

/// <summary>Cutting a comic page picture into panels and lettering it (Phase 22).</summary>
public sealed class ComicLetteringTests
{
    private static ComicPageSpec Sample(string layout = ComicLayouts.ThreeRows) => new()
    {
        Layout = layout,
        Panels =
        [
            new ComicPanel
            {
                Scene = "Dishu and Ruva at the temple gate",
                Narration = "The festival was loud and bright.",
                Bubbles = [new ComicBubble { Speaker = "Dishu", Words = "Look at all the lights, Ruva!", Side = "left" }, new ComicBubble { Speaker = "Ruva", Words = "Wow!", Side = "right", Kind = BubbleKind.Shout }],
            },
            new ComicPanel
            {
                Scene = "A puppy under a cart",
                Bubbles = [new ComicBubble { Speaker = "Ruva", Words = "I think someone is hiding under there.", Side = "right", Kind = BubbleKind.Think }],
                Sound = "WOOF!",
            },
            new ComicPanel
            {
                Scene = "The puppy licks Dishu",
                Narration = "A tiny brown puppy!",
                Bubbles = [new ComicBubble { Speaker = "Dishu", Words = "Hello, little friend. Are you lost?", Side = "centre" }],
            },
        ],
    };

    [Theory]
    [InlineData(ComicLayouts.ThreeRows)]
    [InlineData(ComicLayouts.BigTop)]
    [InlineData(ComicLayouts.BigBottom)]
    [InlineData(ComicLayouts.Four)]
    [InlineData(ComicLayouts.TwoRows)]
    public void A_page_picture_with_white_gutters_is_cut_into_its_panels(string name)
    {
        var layout = ComicLayouts.All.First(l => l.Name == name);
        var png = FakeImageModel.ComicPage(1024, 1536, layout, new Random(3));

        var cut = PanelCutter.Panels(png, layout);

        Assert.True(cut.Found);
        Assert.Equal(layout.PanelCount, cut.Panels.Count);
        var frames = layout.Frames();
        for (var i = 0; i < frames.Count; i++)
        {
            Assert.InRange(cut.Panels[i].Width, frames[i].Width * 1024 - 40, frames[i].Width * 1024);
            Assert.InRange(cut.Panels[i].Height, frames[i].Height * 1536 - 40, frames[i].Height * 1536);
        }
    }

    [Fact]
    public void A_picture_without_gutters_is_cut_where_the_layout_says_and_reported()
    {
        var layout = ComicLayouts.All.First(l => l.Name == ComicLayouts.Four);
        var png = FakeImageModel.ComicPage(1024, 1536, null, new Random(3));

        var cut = PanelCutter.Panels(png, layout);

        Assert.False(cut.Found);
        Assert.Equal(4, cut.Panels.Count);
    }

    [Fact]
    public void A_lettered_page_draws_every_bubble_box_and_sound_word()
    {
        var spec = Sample();
        var layout = ComicLayouts.For(spec.Layout, spec.Panels.Count);
        var png = FakeImageModel.ComicPage(1024, 1536, layout, new Random(5));
        var frames = ComicSvg.Frames(layout);
        var panels = PanelCutter.Panels(png, layout).Panels.Select((p, i) => ComicSvg.FitPanel(p.Png, frames[i].Width, frames[i].Height)).ToList();

        var (sheet, problems) = ComicSvg.Page(new ComicLayoutPage(spec, panels));

        Assert.Empty(problems);
        var words = sheet.Words.Select(w => w.Words).ToList();
        Assert.Contains("Look at all the lights, Ruva!", string.Join(" ", words));
        Assert.Contains("WOOF!", words);
        Assert.Contains("The festival was loud and bright.", words);
        Assert.DoesNotContain("<text", sheet.Svg);
        var preview = ComicSvg.Preview(sheet, 100);
        Assert.True(ColourPicture.Size(preview).Width > 800);
        if (Environment.GetEnvironmentVariable("COMIC_PREVIEW") is { Length: > 0 } path)
        {
            File.WriteAllBytes(path, preview);
        }
    }

    [Theory]
    [InlineData("ராவணன் மந்திர நெருப்பை அனுமனின் வாலில்", true)]
    [InlineData("பத்திரமாக வைத்துக்கொள்கிறேன்.", true)]
    [InlineData("Look at all the lights, Ruva!", false)]
    public void Words_are_as_wide_on_the_page_as_the_app_reckons(string words, bool tamil)
    {
        var sheet = new ComicSheet(ComicSvg.Head(0, 0, ComicSvg.PageWidth, ComicSvg.PageHeight) + "</svg>", [new ComicLine(words, 30, 200, 20, Centred: false, "#000000")], ComicSvg.PageWidth, ComicSvg.PageHeight);

        var (left, top, right, bottom) = Ink(ComicSvg.Preview(sheet, 72));

        // A few points are the letters' own side room.
        Assert.InRange(right - left, BubblePlacer.Measure(words, 20, tamil) - 6, BubblePlacer.Measure(words, 20, tamil) + 3);
        Assert.InRange(left, 28, 35);
        Assert.True(top < 190 && bottom is > 197 and < 212, $"the letters stand on the line: {top} to {bottom}");
    }

    [Fact]
    public void Tamil_words_stay_inside_their_bubbles()
    {
        var panel = new ComicPanel { Scene = "s", Narration = "அனுமன் வளர்ந்தார், வளர்ந்துகொண்டே இருந்தார்!", Bubbles = [new() { Speaker = "Ruva", Words = "பத்திரமாக வைத்துக்கொள்கிறேன்.", Side = "left" }, new() { Speaker = "Dishu", Words = "அது உதவலாம்!", Side = "right" }] };

        var placed = BubblePlacer.Place(panel, 0, 0, 262, 320, tamil: true);

        Assert.Empty(placed.Problems);
        Assert.All(placed.Boxes, b =>
        {
            Assert.All(b.Lines, l => Assert.True(BubblePlacer.Measure(l, b.FontSize, true) <= b.Width - 10, l));
            Assert.True(b.X >= 0 && b.X + b.Width <= 262);
        });
    }

    [Fact]
    public void A_bubble_moves_to_open_sky_instead_of_hiding_a_face()
    {
        // The left third is busy from top to bottom, the rest is sky.
        var busy = new BusyMap(12, 6, [.. Enumerable.Range(0, 72).Select(i => i % 12 < 4 ? 1.0 : 0)]);
        ComicPanel Panel(string? place) => new() { Scene = "s", Bubbles = [new() { Speaker = "Dishu", Words = "Look at that!", Side = "left", Place = place }] };

        var box = BubblePlacer.Place(Panel(null), 0, 0, 520, 230, busy: busy).Boxes[0];
        var chosen = BubblePlacer.Place(Panel("top-left"), 0, 0, 520, 230, busy: busy).Boxes[0];

        Assert.True(box.X >= 520 / 3.0 - 20, $"the bubble starts at {box.X}");
        Assert.True(chosen.X < 20, "the owner's place is kept");
    }

    [Fact]
    public void Two_pictures_drawn_in_one_panel_are_noticed_and_only_the_bigger_one_is_kept()
    {
        // The model drew three rows where the layout has one big panel over two small ones.
        var layout = ComicLayouts.All.First(l => l.Name == ComicLayouts.BigTop);
        var drawn = layout with { Name = "wrong", Columns = [1, 1, 2], Heights = [0.33, 0.22, 0.45] };
        var cut = PanelCutter.Panels(FakeImageModel.ComicPage(1024, 1536, drawn, new Random(3)), layout);

        Assert.Equal([true, false, false], cut.Panels.Select(p => p.Doubled));
        Assert.InRange(cut.Panels[0].Height, 1536 * 0.33 - 50, 1536 * 0.33);
    }

    [Fact]
    public void Home_paper_leaves_out_the_page_margin()
    {
        var (sheet, _) = ComicSvg.Page(new ComicLayoutPage(Sample(), []));
        var small = sheet.WithoutMargin();

        Assert.True(small.Width < sheet.Width - 80);
        Assert.Equal(sheet.Words[0].X - (sheet.Width - small.Width) / 2, small.Words[0].X, 1e-6);
        Assert.DoesNotContain("viewBox=\"0 0", small.Svg);
    }

    [Fact]
    public void A_Tamil_book_has_Tamil_headings_except_the_ones_the_owner_wrote()
    {
        var texts = new StoryTexts { TheEnd = "Bye!" };

        Assert.Equal("முற்றும்", new StoryTexts().For("Tamil").TheEnd);
        Assert.Equal("Bye!", texts.For("Tamil").TheEnd);
        Assert.Equal(texts, texts.For("English"));
    }

    /// <summary>The box around everything dark in a picture.</summary>
    private static (int Left, int Top, int Right, int Bottom) Ink(byte[] png)
    {
        var image = StbImageSharp.ImageResult.FromMemory(png, StbImageSharp.ColorComponents.Grey);
        var dark = Enumerable.Range(0, image.Data.Length).Where(i => image.Data[i] < 128).Select(i => (X: i % image.Width, Y: i / image.Width)).ToList();
        return (dark.Min(d => d.X), dark.Min(d => d.Y), dark.Max(d => d.X) + 1, dark.Max(d => d.Y) + 1);
    }
}
