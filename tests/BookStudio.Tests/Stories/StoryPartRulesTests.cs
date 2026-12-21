using BookStudio.Core.Books;
using BookStudio.Infrastructure.Settings;

namespace BookStudio.Tests.Stories;

public sealed class StoryPartRulesTests
{
    [Theory]
    [InlineData(StoryPartState.Waiting, StoryPartState.WritingWords, true)]
    [InlineData(StoryPartState.WritingWords, StoryPartState.WordsReady, true)]
    [InlineData(StoryPartState.WordsReady, StoryPartState.DrawingPictures, true)]
    [InlineData(StoryPartState.WordsReady, StoryPartState.WritingWords, true)]
    [InlineData(StoryPartState.DrawingPictures, StoryPartState.PicturesReady, true)]
    [InlineData(StoryPartState.PicturesReady, StoryPartState.DrawingPictures, true)]
    [InlineData(StoryPartState.PicturesReady, StoryPartState.Approved, true)]
    [InlineData(StoryPartState.Waiting, StoryPartState.DrawingPictures, false)]
    [InlineData(StoryPartState.Waiting, StoryPartState.Approved, false)]
    [InlineData(StoryPartState.WordsReady, StoryPartState.Approved, false)]
    [InlineData(StoryPartState.WritingWords, StoryPartState.DrawingPictures, false)]
    public void Stories_move_only_words_first_then_pictures_then_approval(StoryPartState from, StoryPartState to, bool allowed)
    {
        Assert.Equal(allowed, StoryPartRules.CanMove(from, to));
        var part = new StoryPart { Number = 1, State = from };
        if (allowed)
        {
            StoryPartRules.MoveTo(part, to);
            Assert.Equal(to, part.State);
        }
        else
        {
            Assert.Throws<InvalidOperationException>(() => StoryPartRules.MoveTo(part, to));
        }
    }

    [Fact]
    public void The_current_story_is_the_first_not_approved_so_a_later_one_never_starts_early()
    {
        List<StoryPart> parts =
        [
            new() { Number = 3, State = StoryPartState.Waiting },
            new() { Number = 1, State = StoryPartState.Approved },
            new() { Number = 2, State = StoryPartState.WordsReady },
        ];
        Assert.Equal(2, StoryPartRules.Current(parts)!.Number);
        Assert.True(StoryPartRules.WaitsForOwner(StoryPartRules.Current(parts)));
        Assert.Equal("Waiting for you: story 2 words", StoryPartRules.WaitingNote(parts[2]));

        parts.ForEach(p => p.State = StoryPartState.Approved);
        Assert.Null(StoryPartRules.Current(parts));
    }

    [Fact]
    public void Concepts_are_one_per_line_with_numbers_removed_and_empty_slots_for_suggestions()
    {
        var concepts = StoryPartRules.SplitConcepts("1. Ruva's teddy\n\n- The Pongal kolam\n", 5);
        Assert.Equal(["Ruva's teddy", "", "The Pongal kolam", "", ""], concepts);
        Assert.Equal(StoryPartRules.MaxStories, StoryPartRules.SplitConcepts(string.Join("\n", Enumerable.Range(1, 30).Select(i => $"Story {i}")), 40).Count);
        Assert.Equal(StoryPartRules.MinStories, StoryPartRules.SplitConcepts("", 1).Count);
    }

    [Theory]
    [InlineData("3-6", 150, false)]
    [InlineData("3-6", 400, true)]
    [InlineData("3-6", 800, false)]
    [InlineData("6-10", 600, true)]
    public void A_story_length_fits_the_age_range(string ages, int words, bool passes)
    {
        var text = string.Join(" ", Enumerable.Repeat("word", words));
        var check = StoryPartRules.CheckLength(text, ages);
        Assert.Equal("Story length", check.Name);
        Assert.Equal(passes, check.Passed);
    }

    [Fact]
    public void Story_kinds_are_settings_data_that_round_trip_through_the_settings_box()
    {
        var kinds = StoryKind.Defaults();
        Assert.Equal(["Bedtime", "Good habits and values", "Festivals", "Everyday adventures", "First learning", "Custom"], kinds.Select(k => k.Name));
        Assert.Equal("Goodnight", kinds[0].Closing);
        Assert.Null(StoryKind.ListProblem(kinds));

        var text = StoryKind.Format(kinds) + "\nSea stories | splashy and fun | nobody swims alone | Splash!";
        var parsed = StoryKind.Parse(text);
        Assert.Equal(7, parsed.Count);
        Assert.Equal(new StoryKind { Name = "Sea stories", Tone = "splashy and fun", Check = "nobody swims alone", Closing = "Splash!" }, parsed[^1]);
        Assert.Equal(kinds, parsed.Take(6));

        Assert.NotNull(StoryKind.ListProblem([]));
        Assert.NotNull(StoryKind.ListProblem([new() { Name = "Bedtime" }, new() { Name = "bedtime" }]));
        Assert.Equal("Sea stories", new BookDefaults { StoryKinds = parsed }.KindFor("sea stories").Name);
        Assert.Equal("Bedtime", new BookDefaults().KindFor("gone").Name);
    }
}
