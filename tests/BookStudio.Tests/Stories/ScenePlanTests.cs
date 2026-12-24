using BookStudio.Core.Books;
using BookStudio.Core.Prompts;
using BookStudio.Core.Stories;

namespace BookStudio.Tests.Stories;

/// <summary>Planned scenes without repeated views, and prompts written in sections (Phase 25, step 5).</summary>
public sealed class ScenePlanTests
{
    private static List<string> ShotsOf(IReadOnlyList<string> scenes, params string[] planned) =>
        [.. ScenePlan.For(scenes, [.. planned.Select(s => new OutlinePage { Shot = s })]).Select(p => p.Shot)];

    [Fact]
    public void A_view_written_in_the_scene_always_stands()
    {
        Assert.Equal(["close", "low", "wide", "behind", "side", "high"], ShotsOf(
            ["Close view of Ruva", "Seen from below, they climb", "Seen from far away, Dishu runs", "Seen from behind, they tiptoe", "Side view of Dishu", "The lane seen from above"],
            "wide", "wide", "close", "close", "close", "close"));
    }

    [Fact]
    public void Planned_views_stand_and_a_repeated_one_is_changed()
    {
        var shots = ShotsOf(["a", "b", "c", "d"], "low", "wide", "wide", "Close");
        Assert.Equal("low", shots[0]);
        Assert.Equal("wide", shots[1]);
        Assert.NotEqual("wide", shots[2]);
        Assert.Equal("close", shots[3]);
    }

    [Fact]
    public void Without_a_plan_no_neighbours_share_a_view_and_a_book_uses_several()
    {
        var shots = ShotsOf([.. Enumerable.Repeat("a scene", 24)]);
        Assert.Equal("wide", shots[0]);
        Assert.All(shots.Zip(shots.Skip(1)), pair => Assert.NotEqual(pair.First, pair.Second));
        Assert.Equal(4, shots.Distinct().Count());
        Assert.All(ScenePlan.For(["a"]), p => Assert.NotEmpty(p.View));
    }

    [Fact]
    public void The_fixed_picture_test_scripts_keep_their_own_views()
    {
        var animal = PictureTestScripts.All.Single(s => s.Key == "animal");
        var plans = ScenePlan.For([.. animal.Pages.Select(p => p.Scene)], [.. animal.Pages.Select(p => p.Plan!)]);
        Assert.Equal("close", plans[1].Shot);
        Assert.Equal("wide", plans[2].Shot);
        Assert.Equal("sad and worried", plans[1].Mood);
        Assert.All(plans.Zip(plans.Skip(1)), pair => Assert.NotEqual(pair.First.Shot, pair.Second.Shot));
    }

    [Fact]
    public void A_section_with_nothing_to_say_is_left_out_with_its_label()
    {
        var template = new PromptTemplate { Text = "Draw for {age}.\nFeeling: {mood}. Show it.\nView: {view}\n{{Bible}}\nNever: text." };
        Assert.Equal("Draw for 4.\nView: wide\nNever: text.",
            template.RenderSections(new Dictionary<string, string> { ["age"] = "4", ["mood"] = "", ["view"] = "wide", ["Bible"] = " " }));
        Assert.Contains("{other}", new PromptTemplate { Text = "X {other}" }.RenderSections(new Dictionary<string, string>()));
    }
}
