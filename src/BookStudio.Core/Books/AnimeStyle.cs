namespace BookStudio.Core.Books;

/// <summary>Books about old tales drawn in an original anime style (Phase 54), chosen by the owner in New book. The tale's
/// own characters star without Dishu and Ruva, whose pictures are in another style; the logo stays. The style itself is the
/// stored prompt <c>anime.style</c>.</summary>
public static class AnimeStyle
{
    /// <summary>For the picture checks: an anime look must not become the look of an anime that exists.</summary>
    public const string CheckRule =
        "no character, costume, symbol or hairstyle that clearly copies a known anime, manga, cartoon or film character, also not one from a film or series of the same old tale (such as Disney's films or the 1989 Jungle Book anime)";

    /// <summary>Which books can have the style. A book for adults has its own grown-up style.</summary>
    public static bool CanBe(BookType type, string? ageRange) =>
        type is BookType.Colouring or BookType.ColourByExample or BookType.Comic && !GrownUps.Are(ageRange);

    /// <summary>Added after a comic picture's check question: empty in other books.</summary>
    public static string CheckLine(Book book) => book.AnimeStyle ? $" It must also pass this: {CheckRule}." : "";
}
