namespace BookStudio.Core.Books;

/// <summary>One test book drawn in two sets, side by side without saying which side is which (Phase 25, step 8).</summary>
/// <param name="First">The older set's letter.</param>
/// <param name="Second">The newer set's letter.</param>
/// <param name="FirstOnLeft">Which set is on the left: different from book to book, and always the same for one book.</param>
public sealed record PictureTestComparison(string First, string Second, PictureTestScript Script, Book FirstBook, Book SecondBook, bool FirstOnLeft)
{
    /// <summary>The answer when neither side is better.</summary>
    public const string Same = "same";

    public Book Left => FirstOnLeft ? FirstBook : SecondBook;
    public Book Right => FirstOnLeft ? SecondBook : FirstBook;
    public string LeftSet => FirstOnLeft ? First : Second;
    public string RightSet => FirstOnLeft ? Second : First;

    /// <summary>Stories also ask in which column the characters stay more alike. A "how to draw" book has none.</summary>
    public bool AsksCharacters => BookTypes.IsStory(Script.Type);

    /// <summary>The questions of this book: 0 is about the characters, the others are page numbers.</summary>
    public IEnumerable<int> Questions => Enumerable.Range(AsksCharacters ? 0 : 1, Script.Pages.Count + (AsksCharacters ? 1 : 0));

    public string Key(int question) => $"{First}{Second}:{Script.Key}:{question}";
}

/// <summary>What the owner's answers add up to for two sets.</summary>
public sealed record PictureTestScore(int FirstBetter, int SecondBetter, int Same)
{
    public static PictureTestScore Of(IEnumerable<string> answers, string first, string second)
    {
        var all = answers.ToList();
        return new(all.Count(a => a == first), all.Count(a => a == second), all.Count(a => a == PictureTestComparison.Same));
    }
}

/// <summary>What one set took, from the app's own records.</summary>
/// <param name="Pictures">Pages and charts.</param>
/// <param name="Inr">Everything paid for the set: drawings and checks.</param>
/// <param name="SecondsPerPicture">0 when it is not known.</param>
public sealed record PictureTestFacts(string Set, int Pictures, decimal Inr, double SecondsPerPicture, int Passed, int Checked);
