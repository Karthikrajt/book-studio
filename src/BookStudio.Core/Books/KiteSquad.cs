using BookStudio.Core.Stories;

namespace BookStudio.Core.Books;

/// <summary>The brand's own anime-style team (Phase 35): five children of the hill town Megham, each with a kite, and
/// their pet squirrel. They star in comics and colouring books without Dishu and Ruva, and must never look like a known
/// anime's characters (constitution: no known characters). The words below are the starting text; the owner changes
/// names and looks in Settings → Characters.</summary>
public static class KiteSquad
{
    /// <summary>The series the team's books join, and the one its characters belong to.</summary>
    public const string SeriesName = "Sky Kite Squad";

    /// <summary>The age range a new team book starts with.</summary>
    public const string AgeRange = "7-12";

    /// <summary>The five children, added to Settings → Characters on the owner's tap, as drafts.</summary>
    public static readonly (string Name, string Description)[] Starters =
    [
        ("Tejas", "an Indian boy of 11, the tallest, lean, warm brown skin, windswept black hair sweeping to one side, big amber-brown eyes and a bold grin; " +
            "a cream kurta-style jacket with a rust-red waistband, dark blue trousers, cream shoes and a long red scarf; his kite is red and orange with a sun"),
        ("Mithra", "an Indian girl of 11, deep brown skin, dark-brown hair with a middle parting in two thick plaits tied with yellow bands, big green eyes and a calm, clever smile; " +
            "a pale yellow shirt under green overalls with tools in the front pocket, brown boots and a yellow hair clip; her kite is two greens with a leaf"),
        ("Zoya", "an Indian girl of 10, light brown skin, short purple-tinted hair with a small tuft on top, big violet eyes and a cheeky open smile; " +
            "a purple tunic with one yellow star, dark knee-length trousers, yellow shoes and a big orange drum on her back with a strap across her chest; her kite is purple and pink with a star"),
        ("Kavin", "an Indian boy of 9, slim, brown skin, straight dark-blue-black hair falling over his left eye, one big blue eye showing and a small shy smile; " +
            "a long blue raincoat with a wide collar and yellow buttons, grey trousers and yellow rain boots; his kite is two blues with a cloud"),
        ("Nila", "an Indian girl of 8, the smallest, tan skin, a round dark-brown bob with a straight fringe, a pink bow, big golden-brown eyes and a curious look; " +
            "a yellow dress with a white collar, white socks, pink shoes and a brown bag full of rolled maps; her kite is yellow and orange with a moon"),
    ];

    /// <summary>The team's pet. It has no reference pictures of its own unless the owner adds a character with its name.</summary>
    public static readonly (string Name, string Description) Pet =
        ("Chikku", "a small brown Indian palm squirrel with three cream stripes on its back, big dark eyes and a bushy striped tail, often holding a nut; no clothes");

    /// <summary>For the picture checks of a team book.</summary>
    public const string CheckRule =
        "no character, costume, symbol or hairstyle that clearly copies a known anime, manga or cartoon character (no ninja headbands, whisker marks, straw hats, spiral or cloud emblems, or orange fighting suits)";

    /// <summary>Added after a comic picture's check question: empty in other books.</summary>
    public static string CheckLine(Book book) => book.KiteSquad ? $" It must also pass this: {CheckRule}." : "";

    /// <summary>Which books can star the team.</summary>
    public static bool CanBe(BookType type) => type is BookType.Colouring or BookType.ColourByExample or BookType.Comic;

    /// <summary>The team members named in a page's picture description.</summary>
    public static IReadOnlyList<BibleCharacter> On(IEnumerable<BibleCharacter> cast, string? scene) =>
        [.. cast.Where(c => c.Name.Length > 0 && PageCast.Mentions(scene ?? "", c.Name))];

    /// <summary>The look of the book with the team's drawing style first, once.</summary>
    public static VisualBible InStyle(VisualBible bible, string style) =>
        style.Length == 0 || bible.Style.Contains(style, StringComparison.Ordinal) ? bible : bible with { Style = $"{style} {bible.Style}".Trim() };

    private static readonly string[] Words = ["kite squad", "anime", "manga"];

    /// <summary>True when an idea or theme asks for the team.</summary>
    public static bool IsSuggested(string? theme, string? idea)
    {
        var text = $"{theme} {idea}".ToLowerInvariant();
        return Words.Any(w => text.Contains(w, StringComparison.Ordinal));
    }
}
