using System.Text.RegularExpressions;

namespace BookStudio.Core.Books;

/// <summary>Dishu and Ruva's friends: the brand's own children, who join a book when the owner ticks it on New book. Their
/// names and looks are the owner's (Settings → Characters); the words below are the starting text.</summary>
public static partial class Friends
{
    /// <summary>The series the friends' characters are kept in. A book with friends does not join it.</summary>
    public const string SeriesName = "Dishu and Ruva's friends";

    /// <summary>The longest text about the friends kept with a book.</summary>
    public const int MaxLookLength = 1200;

    private const string Is = " looks like this: ";

    /// <summary>The first friends, with the start of the name of their picture files (the owner's own pictures).</summary>
    public static readonly (string Name, string Description, string Picture)[] Starters =
    [
        ("Prithvik", "An Indian boy of about 6, thin and playful: messy black hair, big brown eyes, a green t-shirt with a red, yellow and blue kite on it, beige shorts and dark-blue shoes. Full of funny ideas.", "prithvik"),
        ("Prithviksha", "An Indian girl of about 6, Prithvik's twin sister, strong and cheerful with a round face: black hair in two plaits with red bows, a tiny red bindi, a purple frock with pink flowers and a yellow sash and hem, purple shoes.", "prithviksha"),
        ("Chintu", "An Indian boy of about 3, the smallest of the friends: round baby cheeks, short straight black hair, big brown eyes, an orange t-shirt with a white star, green shorts and white shoes. Loves his brown teddy bear.", "little-boy"),
    ];

    /// <summary>Which books can have the friends: any with Dishu and Ruva in it, except a "how to draw" book (it teaches one
    /// simple thing a page).</summary>
    public static bool CanBe(BookType type, HeroPresence? presence) => type != BookType.HowToDraw && presence != HeroPresence.None;

    /// <summary>The friends in words, kept with the book from the day it was made. Null when there are none.</summary>
    public static string? Describe(IEnumerable<(string Name, string Description)> friends)
    {
        var list = friends.ToList();
        var each = list.Count == 0 ? 0 : (MaxLookLength / list.Count) - Is.Length - 2;
        var text = string.Join(" ", list.Select(f => $"{f.Name}{Is}{Cut(f.Description.Trim().TrimEnd('.'), each - f.Name.Length)}."));
        return text.Length is 0 or > MaxLookLength ? null : text;
    }

    /// <summary>Added after the heroes' looks in a book with friends.</summary>
    public static string LookLine(string look) =>
        $"Their friends are in this book too, called by their names. Each joins where it suits the book, and not everyone is in every picture. {look}";

    /// <summary>The names in a text made by <see cref="Describe"/>.</summary>
    public static IReadOnlyList<string> Names(string? look) => [.. NameBefore().Matches(look ?? "").Select(m => m.Groups[1].Value.Trim())];

    private static string Cut(string text, int most) => text.Length <= most ? text : text[..Math.Max(0, most)].TrimEnd();

    [GeneratedRegex(@"(?:^|\. )([^.]+?) looks like this: ")]
    private static partial Regex NameBefore();
}
