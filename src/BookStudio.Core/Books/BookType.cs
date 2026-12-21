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
}
