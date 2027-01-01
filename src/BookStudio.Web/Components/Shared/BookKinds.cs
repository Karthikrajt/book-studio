using BookStudio.Core.Books;

namespace BookStudio.Web.Components.Shared;

/// <summary>One tile on the page New book: its value, its name, and a few words for larger screens.</summary>
public sealed record BookKind(string Value, string Name, string More);

/// <summary>The kinds of books the owner can start, in the order of the tiles. A learning book is an activity book with a page list of its own.</summary>
public static class BookKinds
{
    public const string Learning = "Learning";

    public static IReadOnlyList<BookKind> All { get; } =
    [
        new(nameof(BookType.Colouring), "Colouring book", "Black-and-white pictures"),
        new(nameof(BookType.ColourByExample), "Colouring with example", "A small one in colour beside it"),
        new(nameof(BookType.HowToDraw), "How to draw book", "Drawings in numbered steps"),
        new(nameof(BookType.Activity), "Activity book", "Mazes, dot-to-dot, puzzles"),
        new(Learning, "Learning book", "A–Z, numbers, first words"),
        new(nameof(BookType.PictureStory), "Picture story", "One story in full colour"),
        new(nameof(BookType.StoryCollection), "Story collection", "Several short stories"),
        new(nameof(BookType.Comic), "Comic story", "Panels and speech bubbles"),
    ];

    /// <summary>The name of a kind by its value, or the value itself when it has no tile.</summary>
    public static string Name(string kind) => All.FirstOrDefault(k => k.Value == kind)?.Name ?? kind;
}
