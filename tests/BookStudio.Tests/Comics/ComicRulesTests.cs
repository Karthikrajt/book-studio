using BookStudio.Core.Books;
using BookStudio.Core.Comics;

namespace BookStudio.Tests.Comics;

/// <summary>The pure rules of comic story books (Phase 22).</summary>
public sealed class ComicRulesTests
{
    private static ComicPageSpec Page(params ComicPanel[] panels) => new() { Layout = ComicLayouts.ThreeRows, Panels = [.. panels] };

    private static ComicPanel Panel(string words, string speaker = "Dishu", string? narration = null) => new()
    {
        Scene = "A scene",
        Narration = narration,
        Bubbles = [new ComicBubble { Speaker = speaker, Words = words }],
    };

    [Fact]
    public void Names_in_front_of_the_words_are_taken_out_of_a_new_script()
    {
        var clean = ComicRules.WithoutLabels([
            Page(Panel("அம்மா: வா, கணேசா!", "Mother"), Panel("Ganesha: My bowl!", "Ganesha", "அம்மா: The sun rose.")),
            Page(Panel("[அம்மா]: நல்லது!", "Mother"), Panel("Look: a mango!", "Ganesha"), Panel("It is 5: 30 now", "Ganesha")),
        ]);

        Assert.Equal(["வா, கணேசா!", "The sun rose.", "My bowl!"], clean[0].AllWords());
        Assert.Equal(["நல்லது!", "Look: a mango!", "It is 5: 30 now"], clean[1].AllWords());
        Assert.Equal("Mother", clean[0].Panels[0].Bubbles[0].Speaker);
    }

    [Fact]
    public void An_improved_line_may_not_bring_a_speakers_name_of_its_own()
    {
        var page = new Page { Number = 3, Text = Page(Panel("Come here!", "Mother", "Evening: the sun sets.")).ToJson() };

        Assert.Contains("\"தம்பி:\"", BookStudio.Core.Stories.StoryWords.Problem(page, ["Evening: the sky is red.", "தம்பி: நான் வந்தேன்!"]));
        Assert.Null(BookStudio.Core.Stories.StoryWords.Problem(page, ["Evening: the sky is red.", "வா, கணேசா!"]));
    }

    [Theory]
    [InlineData(ComicLayouts.ThreeRows, 3)]
    [InlineData(ComicLayouts.BigTop, 3)]
    [InlineData(ComicLayouts.BigBottom, 3)]
    [InlineData(ComicLayouts.Four, 4)]
    [InlineData(ComicLayouts.TwoRows, 2)]
    [InlineData(ComicLayouts.Splash, 1)]
    public void Every_layout_fills_the_page_with_its_panels(string name, int panels)
    {
        var layout = ComicLayouts.All.Single(l => l.Name == name);
        Assert.Equal(panels, layout.PanelCount);
        Assert.Equal(1.0, layout.Frames().Sum(f => f.Width * f.Height), 6);
        Assert.Equal(1.0, layout.Heights.Sum(), 6);
    }

    [Fact]
    public void A_layout_that_does_not_match_the_panels_falls_back_to_the_usual_one()
    {
        Assert.Equal(ComicLayouts.Four, ComicLayouts.For(ComicLayouts.ThreeRows, 4).Name);
        Assert.Equal(ComicLayouts.BigTop, ComicLayouts.For("BIG-TOP", 3).Name);
        Assert.Equal(ComicLayouts.Splash, ComicLayouts.For(null, 1).Name);
    }

    [Fact]
    public void Words_are_checked_against_the_age_range()
    {
        var shortPage = Page(Panel("Look at the kite!"), Panel("Wow!"), Panel("Let's go."));
        Assert.True(ComicRules.CheckWords(shortPage, "5-8").Passed);

        var longBubble = Page(Panel("one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen"));
        var check = ComicRules.CheckWords(longBubble, "5-8");
        Assert.False(check.Passed);
        Assert.Contains("16 words", check.Detail);

        // Little ones get one short bubble a panel.
        var two = Page(new ComicPanel { Scene = "s", Bubbles = [new() { Speaker = "Dishu", Words = "Hi" }, new() { Speaker = "Ruva", Words = "Hello" }] });
        Assert.False(ComicRules.CheckWords(two, "3-5").Passed);
        Assert.True(ComicRules.CheckWords(two, "5-8").Passed);
        Assert.False(ComicRules.CheckWords(new ComicPageSpec { Panels = [new ComicPanel { Scene = "s" }] }, "5-8").Passed);
    }

    [Fact]
    public void Dishu_and_ruva_must_both_speak_and_an_own_cast_comic_must_not_use_them()
    {
        string[] heroes = ["Dishu", "Ruva"];
        var both = Page(Panel("Hi", "Dishu"), Panel("Hello", "Ruva"));
        var one = Page(Panel("Hi", "Dishu"), Panel("Hello", "Grandma"));
        Assert.True(ComicRules.CheckCast([both], heroes, ownCast: false).Passed);
        Assert.Contains("Ruva", ComicRules.CheckCast([one], heroes, ownCast: false).Detail);

        var fable = Page(Panel("Quack!", "Goldie"), Panel("Hello, Goldie", "Mira"));
        Assert.True(ComicRules.CheckCast([fable], heroes, ownCast: true).Passed);
        Assert.False(ComicRules.CheckCast([both], heroes, ownCast: true).Passed);
    }

    [Fact]
    public void A_comic_book_has_at_least_24_pages_and_an_even_count()
    {
        Assert.Equal(24, ComicRules.InteriorPages(12));
        Assert.Equal(24, ComicRules.InteriorPages(16));
        Assert.Equal(32, ComicRules.InteriorPages(24));
        Assert.Equal(StoryRules.SpineWidth(24) + 17.25, ComicRules.CoverSize(24).Width, 6);
    }

    [Fact]
    public void The_spec_survives_json_and_translation_keeps_every_place()
    {
        var spec = Page(
            Panel("Look!", narration: "Morning came."),
            new ComicPanel { Scene = "b", Bubbles = [new() { Speaker = "Ruva", Words = "Wait!", Kind = BubbleKind.Shout, Side = ComicRules.Right }], Sound = "WHOOSH!" });
        var back = ComicPageSpec.Parse(spec.ToJson())!;
        Assert.Equal(spec.ToJson(), back.ToJson());
        Assert.Equal(["Morning came.", "Look!", "Wait!", "WHOOSH!"], back.Texts());

        var translated = back.WithTexts(["காலை", "பார்!", "நில்!", "வூஷ்!"]);
        Assert.Equal("காலை", translated.Panels[0].Narration);
        Assert.Equal("நில்!", translated.Panels[1].Bubbles[0].Words);
        Assert.Equal(BubbleKind.Shout, translated.Panels[1].Bubbles[0].Kind);
        Assert.Null(translated.Panels[1].Narration);
        Assert.Null(ComicPageSpec.Parse("Just words on a story page"));
    }

    [Fact]
    public void Bubbles_sit_above_their_speakers_in_reading_order_and_never_overlap()
    {
        var panel = new ComicPanel
        {
            Scene = "s",
            Narration = "The festival was loud and bright.",
            Bubbles =
            [
                new() { Speaker = "Dishu", Words = "Look at all the lights, Ruva!", Side = ComicRules.Left },
                new() { Speaker = "Ruva", Words = "Wow, so many!", Side = ComicRules.Right },
            ],
            Sound = "BOOM!",
        };

        var result = BubblePlacer.Place(panel, 40, 40, 520, 230);

        Assert.Empty(result.Problems);
        var bubbles = result.Boxes.Where(b => b.Role == LetteredBox.Bubble).ToList();
        Assert.True(bubbles[0].X + bubbles[0].Width / 2 < 40 + 260, "Dishu's bubble is on the left");
        Assert.True(bubbles[1].X + bubbles[1].Width / 2 > 40 + 260, "Ruva's bubble is on the right");
        Assert.All(bubbles, b => Assert.True(b.TailY > b.Y + b.Height, "the tail points down to the speaker"));
        foreach (var a in result.Boxes)
        {
            Assert.True(a.X >= 40 && a.X + a.Width <= 560 && a.Y >= 40 && a.Y + a.Height <= 270, $"{a.Role} is inside the panel");
            Assert.DoesNotContain(result.Boxes, b => !ReferenceEquals(a, b) && a.Overlaps(b, 0));
        }
    }

    [Fact]
    public void Words_that_cannot_fit_even_at_the_smallest_size_are_reported()
    {
        var panel = new ComicPanel { Scene = "s", Bubbles = [new() { Speaker = "Dishu", Words = string.Join(" ", Enumerable.Repeat("elephant", 60)) }] };
        var result = BubblePlacer.Place(panel, 0, 0, 200, 120);
        Assert.Contains(result.Problems, p => p.Contains("too full"));

        var fitted = BubblePlacer.Fit("Hello, little friend. Are you lost?", 150, 100, BubblePlacer.EnglishSize, BubblePlacer.EnglishMinimum, false, bubble: true);
        Assert.True(fitted.Fits);
        Assert.True(fitted.Lines.Count >= 2);
    }

    [Fact]
    public void Owner_limits_replace_the_starting_ones_and_bad_values_are_refused()
    {
        var table = new ComicRules.LimitTable { UpToSix = new ComicRules.Limits(2, 1, 5, 6) };
        Assert.Equal(2, ComicRules.LimitsFor("3-6", table).Panels);
        Assert.Equal(new ComicRules.LimitTable().UpToEight, ComicRules.LimitsFor("5-8", table));
        Assert.Null(new ComicRules.LimitTable().Problem());
        Assert.NotNull(new ComicRules.LimitTable { Older = new ComicRules.Limits(5, 1, 10, 10) }.Problem());
        Assert.NotNull(new ComicRules.LimitTable { UpToEight = new ComicRules.Limits(3, 1, 2, 10) }.Problem());

        var page = new ComicPageSpec { Panels = [new ComicPanel { Scene = "s", Bubbles = [new ComicBubble { Speaker = "Mira", Words = "one two three four five six" }] }] };
        Assert.True(ComicRules.CheckWords(page, "3-6").Passed);
        Assert.False(ComicRules.CheckWords(page, "3-6", table).Passed);
    }

    [Fact]
    public void A_page_can_switch_only_to_layouts_with_the_same_number_of_panels()
    {
        Assert.Equal([ComicLayouts.ThreeRows, ComicLayouts.BigTop, ComicLayouts.BigBottom], ComicLayouts.Matching(3).Select(l => l.Name));
        Assert.Single(ComicLayouts.Matching(4));
        Assert.All(ComicLayouts.Matching(2), l => Assert.Equal(2, l.PanelCount));
    }
}
