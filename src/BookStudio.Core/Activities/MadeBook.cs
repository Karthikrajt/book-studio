using BookStudio.Core.Books;

namespace BookStudio.Core.Activities;

/// <summary>Kinds of activity book whose page list the app fixes itself (docs/NEW-BOOK-TYPES.md).</summary>
public enum MadeBookKind
{
    /// <summary>Letters, numbers and first words to trace (Phase 55).</summary>
    Learning,

    /// <summary>Word searches, number sudoku and mazes (Phase 56).</summary>
    Puzzles,

    /// <summary>Children's journals and trackers (Phase 57).</summary>
    Journal,
}

/// <summary>What the made books share. Such a book is an activity book whose <see cref="Book.StoryKind"/> holds its
/// kind and the owner's choices, for example "Learning:letters,numbers,words". An activity book without a colon there
/// is a usual one: mixed (null) or with one activity ("Maze").</summary>
public static class MadeBook
{
    /// <summary>KDP prints a black-and-white book of 24 to 110 pages for one price, so a made book never has more.</summary>
    public const int MaxPrintedPages = 110;

    /// <summary>The longest text that fits in <see cref="Book.StoryKind"/>.</summary>
    public const int MaxLength = 40;

    /// <summary>The kind of made book, or null for every other book.</summary>
    public static MadeBookKind? Of(BookType type, string? storyKind)
    {
        if (type != BookType.Activity || storyKind?.IndexOf(':') is not > 0)
        {
            return null;
        }

        var name = storyKind[..storyKind.IndexOf(':')].Trim();
        foreach (var kind in Enum.GetValues<MadeBookKind>())
        {
            if (string.Equals(kind.ToString(), name, StringComparison.OrdinalIgnoreCase))
            {
                return kind;
            }
        }

        return null;
    }

    public static MadeBookKind? Of(Book book) => Of(book.Type, book.StoryKind);

    /// <summary>The owner's choices after the colon, in lower case and without repeats.</summary>
    public static IReadOnlyList<string> Choices(string? storyKind) => storyKind?.IndexOf(':') is > 0 and var at
        ? storyKind[(at + 1)..].ToLowerInvariant().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToList()
        : [];

    /// <summary>The text for <see cref="Book.StoryKind"/>.</summary>
    public static string Text(MadeBookKind kind, IEnumerable<string> choices)
    {
        var text = $"{kind}:{string.Join(',', choices)}";
        return text.Length <= MaxLength ? text : throw new ArgumentException($"\"{text}\" is longer than {MaxLength} characters.", nameof(choices));
    }

    /// <summary>What an activity book keeps in <see cref="Book.StoryKind"/>: a made book's choices, its one activity,
    /// or null for a mixed book.</summary>
    public static string? Keep(string? storyKind) => Of(BookType.Activity, storyKind) is { } kind
        ? Text(kind, Choices(storyKind))
        : ActivityRules.Parse(storyKind)?.ToString();

    /// <summary>Whether the backs of the pages stay blank. Made books are for pencils, so they are printed on both
    /// sides; every other book follows the setting.</summary>
    public static bool BlankBacks(BookType type, string? storyKind, bool setting) => setting && Of(type, storyKind) is null;
}
