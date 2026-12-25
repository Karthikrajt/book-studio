namespace BookStudio.Core.Books;

/// <summary>The kinds of book Book Studio makes.</summary>
public enum BookType
{
    Colouring,
    PictureStory,
    StoryCollection,
    Activity,

    /// <summary>A "how to draw" book: each page teaches one drawing in numbered steps (see <see cref="HowToDraw"/>).</summary>
    HowToDraw,

    /// <summary>A comic story: panels with speech bubbles lettered by the app (see <see cref="BookStudio.Core.Comics.ComicRules"/>).</summary>
    Comic,

    /// <summary>A colouring book with a finished colour picture next to every page to colour (see <see cref="ColourExample"/>).</summary>
    ColourByExample,
}

/// <summary>Groups of book types that share a pipeline.</summary>
public static class BookTypes
{
    /// <summary>Books made by the story generator: the story first, the story picture chart, colour pages.</summary>
    public static bool IsStory(BookType type) => type is BookType.PictureStory or BookType.StoryCollection or BookType.Comic;
}
