using BookStudio.Core.Comics;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Imaging;
using BookStudio.Infrastructure.Layout;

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

        var (svg, problems) = ComicSvg.Page(new ComicLayoutPage(spec, panels));

        Assert.Empty(problems);
        Assert.Contains("Look at all the lights,", svg);
        Assert.Contains("WOOF!", svg);
        Assert.Contains("The festival was loud and bright.", svg);
        var preview = ComicSvg.Preview(svg, 100);
        Assert.True(ColourPicture.Size(preview).Width > 800);
        if (Environment.GetEnvironmentVariable("COMIC_PREVIEW") is { Length: > 0 } path)
        {
            File.WriteAllBytes(path, preview);
        }
    }
}
