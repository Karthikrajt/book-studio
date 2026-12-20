namespace BookStudio.Core.Books;

/// <summary>The languages a new book can be written in. English is the default; Tamil is offered since Phase 6, when
/// Noto Sans Tamil was embedded in the printed books as the fallback font. Adding a language here offers it on New idea and fills {{Language}} in
/// the prompts that write the book's words.</summary>
public static class BookLanguages
{
    public const string English = "English";
    public const string Tamil = "Tamil";

    public static readonly IReadOnlyList<string> Offered = [English, Tamil];

    /// <summary>The language as stored on the book: English when none is given. Null when it isn't offered yet.</summary>
    public static string? Normalise(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
        {
            return English;
        }

        return Offered.FirstOrDefault(l => string.Equals(l, language.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}
