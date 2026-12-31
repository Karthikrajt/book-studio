using BookStudio.Core.Activities;
using BookStudio.Core.Books;
using BookStudio.Infrastructure.Planning;

namespace BookStudio.Tests.Activities;

/// <summary>What learning, puzzle and journal books share (docs/NEW-BOOK-TYPES.md).</summary>
public sealed class MadeBookTests
{
    [Theory]
    [InlineData("Learning:letters,numbers,words", MadeBookKind.Learning)]
    [InlineData("Puzzles:words,sudoku,mazes,medium", MadeBookKind.Puzzles)]
    [InlineData("journal:happy", MadeBookKind.Journal)]
    [InlineData("Maze", null)]
    [InlineData("Something:else", null)]
    [InlineData(":letters", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void The_kind_is_read_from_the_books_text(string? text, MadeBookKind? expected)
    {
        Assert.Equal(expected, MadeBook.Of(BookType.Activity, text));
        Assert.Null(MadeBook.Of(BookType.StoryCollection, text));
    }

    [Theory]
    [InlineData("learning: Letters ,letters,WORDS", "Learning:letters,words")]
    [InlineData("Maze", "Maze")]
    [InlineData("Word search", "WordSearch")]
    [InlineData("TraceLetter", null)]
    [InlineData("nonsense", null)]
    [InlineData(null, null)]
    public void An_activity_book_keeps_only_what_the_app_knows(string? given, string? kept) => Assert.Equal(kept, MadeBook.Keep(given));

    [Fact]
    public void The_text_fits_its_column() =>
        Assert.Throws<ArgumentException>(() => MadeBook.Text(MadeBookKind.Learning, ["letters", "numbers", "words", "more", "and more"]));

    [Fact]
    public void Only_made_books_are_always_printed_on_both_sides()
    {
        Assert.False(MadeBook.BlankBacks(BookType.Activity, "Learning:letters", true));
        Assert.True(MadeBook.BlankBacks(BookType.Activity, "Maze", true));
        Assert.True(MadeBook.BlankBacks(BookType.Colouring, null, true));
        Assert.False(MadeBook.BlankBacks(BookType.Colouring, null, false));
        Assert.Equal(104, ProfitCalculator.PlannedPages(BookType.Activity, 100, MadeBook.BlankBacks(BookType.Activity, "Learning:letters", true)));
    }

    [Fact]
    public void Pages_of_made_books_stay_out_of_other_activity_books()
    {
        Assert.Equal(12, ActivityRules.All.Count);
        Assert.Equal(ActivityKind.OtherHalf, ActivityRules.All[^1]);
        Assert.DoesNotContain(ActivityRules.All, ActivityRules.OnlyInMadeBooks);
        Assert.Null(ActivityRules.Parse("Sudoku"));
    }
}
