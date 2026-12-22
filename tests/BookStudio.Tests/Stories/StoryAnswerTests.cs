using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Stories;

namespace BookStudio.Tests.Stories;

/// <summary>A written story is used only when every page that was asked for is there, with words and a scene.</summary>
public sealed class StoryAnswerTests
{
    private const string Good = """{"text":"Hello.","scene":"A cow."}""";

    [Theory]
    [InlineData($$"""{"pages":[{{Good}},{{Good}}]}""", null)]
    [InlineData($$"""{"pages":[{{Good}}]}""", "pages must have exactly 2 items, not 1")]
    [InlineData($$"""{"pages":[{{Good}},{{Good}},{{Good}}]}""", "pages must have exactly 2 items, not 3")]
    [InlineData($$"""{"pages":[{{Good}},{"text":" ","scene":"A cow."}]}""", "page 2 has no text")]
    [InlineData($$"""{"pages":[{"text":"Hello."},{{Good}}]}""", "page 1 has no scene")]
    [InlineData($$"""{"pages":[{{Good}},"oops"]}""", "page 2 is not an object")]
    [InlineData("""{"title":"T"}""", "pages is missing")]
    [InlineData("oops", "the answer is not JSON")]
    public void A_picture_story_has_exactly_its_pages(string json, string? problem) => Expect(problem, StoryAnswer.Story(json, 2));

    [Theory]
    [InlineData("""{"parts":[{"paragraphs":["a"],"scene":"s"}]}""", null)]
    [InlineData("""{"parts":[]}""", "parts must have exactly 1 items, not 0")]
    [InlineData("""{"parts":[{"paragraphs":["a",""],"scene":"s"}]}""", "part 1 has a missing or empty paragraph")]
    [InlineData("""{"parts":[{"paragraphs":["a"],"scene":""}]}""", "part 1 has no scene")]
    public void A_collection_story_has_exactly_its_parts(string json, string? problem) => Expect(problem, StoryAnswer.CollectionStory(json, 1));

    [Theory]
    [InlineData("""{"pages":[{"panels":[{"scene":"s","narration":"n"},{"scene":"s"}]}]}""", null)]
    [InlineData("""{"pages":[{"panels":[]}]}""", "page 1 has no panels")]
    [InlineData("""{"pages":[{"panels":[{"scene":"","narration":"n"}]}]}""", "page 1, panel 1 has no scene")]
    [InlineData("""{"pages":[{"panels":[{"scene":"s","bubbles":[{"speaker":"A","words":" "}]}]}]}""", "page 1 has no words")]
    [InlineData("""{"pages":[{"panels":[{"scene":"s","sound":"POP!"},{"scene":"s"},{"scene":"s"}]}]}""", "page 1 has 3 panels, but at most 2 are allowed")]
    public void A_comic_script_has_exactly_its_pages_and_no_extra_panels(string json, string? problem) => Expect(problem, StoryAnswer.Comic(json, 1, 2));

    [Fact]
    public void The_prompts_that_wrote_a_story_are_kept_once_each_and_old_versions_have_none()
    {
        var plan = new StoryPlan()
            .With(new StoryPromptUse("collection.write-story", 1, "a", 1))
            .With(new StoryPromptUse("collection.write-story", 1, "a", 2))
            .With(new StoryPromptUse("collection.write-story", 2, "b", 1));

        Assert.Equal(plan.Prompts, StoryPlan.Parse(plan.ToJson())!.Prompts);
        Assert.Equal(2, plan.Prompts.Count);
        Assert.Contains(new StoryPromptUse("collection.write-story", 2, "b", 1), plan.Prompts);
        Assert.Null(StoryPlan.Parse(null));
        Assert.Null(StoryPlan.Parse("not json"));
    }

    private static void Expect(string? problem, IReadOnlyList<string> problems)
    {
        if (problem is null)
        {
            Assert.Empty(problems);
        }
        else
        {
            Assert.Contains(problem, problems);
        }
    }
}
