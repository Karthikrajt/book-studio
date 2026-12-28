namespace BookStudio.Core.Books;

/// <summary>Books for adults (the owner's decision of 2026-12-28): a grown-up style, grown-up words, and only the book's
/// own characters, without Dishu and Ruva, also on the cover.</summary>
public static class GrownUps
{
    /// <summary>The age range of a book for adults.</summary>
    public const string AgeRange = "Adults";

    public static bool Are(string? ageRange) => string.Equals(ageRange?.Trim(), AgeRange, StringComparison.OrdinalIgnoreCase);

    /// <summary>Books that leave Dishu and Ruva out when they are for adults. Stories have their own choice of characters.</summary>
    public static bool WithoutBrothers(BookType type, string? ageRange) => Are(ageRange) && !BookTypes.IsStory(type);

    /// <summary>A book made before this decision still has the brothers on its cover only: its next cover leaves them out.</summary>
    public static bool NewCoverWithoutBrothers(Book book) =>
        WithoutBrothers(book.Type, book.AgeRange) && !book.KiteSquad && !book.Superheroes && book.HeroPresence == HeroPresence.CoverOnly;

    /// <summary>The words on the round age badge: "Ages 4-8" or "For adults".</summary>
    public static (string Top, string Bottom) Badge(string ageRange) => Are(ageRange) ? ("For", "Adults") : ("Ages", ageRange);
}
