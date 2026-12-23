using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Settings;
using BookStudio.Infrastructure.Stories;

namespace BookStudio.Tests.Stories;

/// <summary>Each age range gets the writing style it overlaps most.</summary>
public sealed class AgeProfileTests
{
    [Theory]
    [InlineData("3-5", "3-5")]
    [InlineData("3-6", "3-5")]
    [InlineData("4-8", "5-7")]
    [InlineData("5-7", "5-7")]
    [InlineData("5-8", "5-7")]
    [InlineData("6-10", "7-9")]
    [InlineData("7-9", "7-9")]
    [InlineData("9-12", "9-12")]
    [InlineData("1-2", "3-5")]
    [InlineData("14-16", "9-12")]
    [InlineData("Adults", "9-12")]
    [InlineData("", "5-7")]
    [InlineData(null, "5-7")]
    public void An_age_range_uses_the_style_it_overlaps_most(string? ages, string expected) =>
        Assert.Equal(expected, AgeProfile.For(ages, AgeProfile.Defaults()).Ages);

    [Theory]
    [InlineData("3-6", false)]
    [InlineData("6-10", false)]
    [InlineData("", false)]
    [InlineData("7-9", true)]
    [InlineData("9-12", true)]
    [InlineData("Adults", true)]
    public void Gentle_sadness_needs_a_youngest_reader_of_seven(string ages, bool allowed)
    {
        Assert.Equal(allowed, AgeProfile.AllowsSadness(ages));
        Assert.Equal(allowed, AgeProfile.Feelings(ages).Contains("resolved safely"));
    }

    [Fact]
    public void The_settings_box_reads_back_what_it_shows_and_refuses_bad_lines()
    {
        var profiles = AgeProfile.Defaults();
        Assert.Equal(profiles, AgeProfile.Parse(AgeProfile.Format(profiles)));
        Assert.Null(AgeProfile.ListProblem(profiles));
        Assert.Null(new BookDefaults().Problem());

        Assert.NotNull(AgeProfile.ListProblem([]));
        Assert.NotNull(AgeProfile.ListProblem(AgeProfile.Parse("children | 10 | Simple words")));
        Assert.NotNull(AgeProfile.ListProblem(AgeProfile.Parse("3-5 | many | Simple words")));
        Assert.NotNull(AgeProfile.ListProblem(AgeProfile.Parse("3-5 | 10 |")));
        Assert.NotNull(AgeProfile.ListProblem(AgeProfile.Parse("3-5 | 10 | One\n3-5 | 12 | Two")));
        Assert.NotNull(new BookDefaults { AgeProfiles = [] }.Problem());
    }

    [Fact]
    public void An_outline_needs_a_purpose_and_an_action_for_every_page()
    {
        const string page = """{"purpose":"Meet Ruva","action":"He wakes","characters":["Ruva"],"place":"home","mood":"sleepy","link":"A noise"}""";
        Assert.Empty(StoryAnswer.Plan($$"""{"pages":[{{page}}]}""", 1));
        Assert.Contains("pages must have exactly 2 items, not 1", StoryAnswer.Plan($$"""{"pages":[{{page}}]}""", 2));
        Assert.Contains("page 1 has no action", StoryAnswer.Plan("""{"pages":[{"purpose":"Meet Ruva"}]}""", 1));

        var outline = StoryOutline.FromAnswer($$"""{"goal":"Find the kite","refrain":null,"ending":"They laugh","pages":[{{page}}]}""", 2);
        Assert.Equal(2, outline.StoryNumber);
        var text = outline.ForWriter("Part");
        Assert.Contains("Goal: Find the kite", text);
        Assert.Contains("Part 1: Meet Ruva; with Ruva; place: home; He wakes; mood: sleepy; leads on: A noise", text);
        Assert.DoesNotContain("Refrain", text);

        var kept = StoryPlan.Parse(new StoryPlan().With(outline).With(outline with { Goal = "New" }).ToJson())!;
        Assert.Equal("New", kept.OutlineFor(2)!.Goal);
        Assert.Null(kept.OutlineFor(null));
    }
}
