using BookStudio.Infrastructure.Prompts;

namespace BookStudio.Tests.Prompts;

/// <summary>Compare versions shows which words were added and removed between two prompt versions.</summary>
public sealed class WordDiffTests
{
    [Fact]
    public void Same_text_has_no_changes()
    {
        var diff = WordDiff.Compare("Draw a happy cow", "Draw a happy cow");
        Assert.All(diff, d => Assert.Equal(WordChange.Same, d.Change));
        Assert.Equal(4, diff.Count);
    }

    [Fact]
    public void Added_and_removed_words_are_marked_in_reading_order()
    {
        var diff = WordDiff.Compare("Draw a happy cow", "Draw a big happy dog");

        Assert.Equal(
            [
                (WordChange.Same, "Draw"),
                (WordChange.Same, "a"),
                (WordChange.Added, "big"),
                (WordChange.Same, "happy"),
                (WordChange.Removed, "cow"),
                (WordChange.Added, "dog"),
            ],
            diff);
    }

    [Fact]
    public void Line_breaks_and_extra_spaces_are_not_changes()
    {
        var diff = WordDiff.Compare("Thick\nlines  only", "Thick lines only");
        Assert.All(diff, d => Assert.Equal(WordChange.Same, d.Change));
    }

    [Fact]
    public void Empty_texts_compare_cleanly()
    {
        Assert.Empty(WordDiff.Compare("", ""));
        Assert.Equal([(WordChange.Added, "new")], WordDiff.Compare("", "new"));
    }
}
