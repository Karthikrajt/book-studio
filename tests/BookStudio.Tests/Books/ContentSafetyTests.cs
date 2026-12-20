using BookStudio.Core.Books;

namespace BookStudio.Tests.Books;

public sealed class ContentSafetyTests
{
    private readonly ContentSafety safety = new();

    [Theory]
    [InlineData("a happy cow in a meadow")]
    [InlineData("Diwali lamps and rangoli")]
    [InlineData("a gunny sack of rice")] // "gun" inside a longer word is fine
    public void Safe_text_passes(string text) => Assert.Empty(safety.Check(text));

    [Theory]
    [InlineData("Elsa building a snowman")]
    [InlineData("a Pokemon in the garden")]
    [InlineData("Chhota Bheem eating laddoos")]
    public void Known_characters_are_flagged(string text) =>
        Assert.Contains(safety.Check(text), p => p.Contains("known character"));

    [Theory]
    [InlineData("a pirate with a gun")]
    [InlineData("a scary haunted house")]
    [InlineData("two bunnies kissing")]
    public void Unsuitable_content_is_flagged(string text) =>
        Assert.Contains(safety.Check(text), p => p.Contains("Not suitable"));

    [Fact]
    public void Repeated_subjects_are_found()
    {
        var subjects = new[] { "a cow in a meadow", "A cow in the meadow!", "a horse", "meadow cow in" };
        Assert.Equal([1, 3], ContentSafety.DuplicateIndexes(subjects));
    }

    [Fact]
    public void Word_lists_come_from_settings()
    {
        var custom = new ContentSafety(["acme"], ["spider"]);
        Assert.NotEmpty(custom.Check("Acme toys"));
        Assert.NotEmpty(custom.Check("a big spider"));
        Assert.Empty(custom.Check("Elsa"));
    }
}
