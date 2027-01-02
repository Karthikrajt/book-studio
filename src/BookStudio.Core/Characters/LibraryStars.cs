using System.Text.RegularExpressions;
using BookStudio.Core.Books;

namespace BookStudio.Core.Characters;

/// <summary>Characters of old tales as the stars of a book (Phase 37): which books and characters can, and how a library
/// character is described to the writer and the drawing model.</summary>
public static partial class LibraryStars
{
    /// <summary>Characters in one story. More than this and the pictures get crowded.</summary>
    public const int Max = 4;

    /// <summary>Characters in one drawing book, where each has pages of its own.</summary>
    public const int MaxInDrawingBook = 30;

    /// <summary>The longest list of character IDs kept with a book.</summary>
    public const int MaxIdsLength = 400;

    /// <summary>Said to the owner when the chosen kind of book can't have library characters.</summary>
    public const string OnlyInThese = "Characters from the library can be in picture stories, comics, colouring books (also with example) and How to draw books only.";

    /// <summary>Which books can star library characters.</summary>
    public static bool CanBe(BookType type) => type is BookType.PictureStory or BookType.Comic || HasOwnPages(type);

    /// <summary>Books where every page shows one character, instead of a story they are all in.</summary>
    public static bool HasOwnPages(BookType type) => type is BookType.HowToDraw or BookType.Colouring or BookType.ColourByExample;

    /// <summary>The most characters a kind of book can have.</summary>
    public static int MaxIn(BookType type) => HasOwnPages(type) ? MaxInDrawingBook : Max;

    /// <summary>Why these characters can't be in this kind of book, in words for the owner, or null when they can.</summary>
    public static string? Problem(BookType type, IReadOnlyList<ClassicCharacter> characters, ContentSafety safety)
    {
        if (characters.Count == 0)
        {
            return null;
        }

        if (!CanBe(type))
        {
            return OnlyInThese;
        }

        if (characters.Count > MaxIn(type))
        {
            return $"Choose at most {MaxIn(type)} characters from the library for this kind of book.";
        }

        if (characters.FirstOrDefault(c => WhyNot(c, safety) is not null) is { } notAllowed)
        {
            return $"{notAllowed.Name} can't star in a book: {WhyNot(notAllowed, safety)}.";
        }

        // Every step of the lesson is printed, so a sacred figure would be shown half-drawn.
        return type == BookType.HowToDraw && characters.Where(c => c.Sacred).Select(c => c.Name).ToList() is { Count: > 0 } sacred
            ? $"Take out {string.Join(" and ", sacred)}: How to draw books don't have gods and sacred figures, because the steps would show them half-drawn."
            : null;
    }

    /// <summary>The most characters offered for one idea (see <see cref="NamedIn"/>).</summary>
    public const int MaxOffered = 4;

    /// <summary>Well-known library characters that the owner's idea names, such as "a colouring book of hanuman". Without
    /// them in the book, the rule against known characters makes the AI invent others in their place. A short name needs its
    /// capital letter, because "set" and "echo" are usually only words.</summary>
    public static IReadOnlyList<ClassicCharacter> NamedIn(string idea, BookType type, ClassicCharacters library, ContentSafety safety) =>
        !HasOwnPages(type) ? []
        : [.. library.Search(new CharacterSearch(ReadyOnly: true))
            .Where(c => c.Popularity is "World famous" or "Very well known" && !c.Name.StartsWith("The ", StringComparison.Ordinal)
                && new Regex($@"(?<![\p{{L}}\p{{M}}]){Regex.Escape(c.Name)}(?![\p{{L}}\p{{M}}])", (c.Name.Length < 5 ? RegexOptions.None : RegexOptions.IgnoreCase) | RegexOptions.CultureInvariant).IsMatch(idea)
                && Problem(type, [c], safety) is null)
            .DistinctBy(c => c.Name).Take(MaxOffered)];

    /// <summary>Which character each page shows, as positions in the chosen list: every character gets the same number of
    /// pages, side by side, and the first ones get the pages left over. There is at least one page for each. Those in
    /// <paramref name="once"/> (flags, which always look the same) get one page only.</summary>
    public static IReadOnlyList<int> PageShares(int characters, int pages, IReadOnlySet<int>? once = null)
    {
        var others = Enumerable.Range(0, Math.Max(0, characters)).Where(i => once?.Contains(i) != true).ToList();
        var left = Math.Max(pages, characters) - (characters - others.Count);
        return [.. Enumerable.Range(0, Math.Max(0, characters)).SelectMany(i => others.IndexOf(i) is >= 0 and var at
            ? Enumerable.Repeat(i, left / others.Count + (at < left % others.Count ? 1 : 0))
            : [i])];
    }

    /// <summary>The characters a page's words name. A name inside a longer one ("Crow" in "Crow King") doesn't count twice.</summary>
    public static IReadOnlyList<BibleCharacter> On(IReadOnlyList<BibleCharacter> cast, string? words)
    {
        var left = words ?? "";
        var named = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in cast.Select(c => c.Name).Where(n => n.Length > 0).OrderByDescending(n => n.Length))
        {
            // The whole name, not one word of it: two foxes, or a "Mouse Who Freed the Lion" and a lion, are told apart.
            var whole = new Regex($@"(?<![\p{{L}}\p{{M}}]){Regex.Escape(name)}(?![\p{{L}}\p{{M}}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (whole.IsMatch(left))
            {
                named.Add(name);
                left = whole.Replace(left, " ");
            }
        }

        return [.. cast.Where(c => named.Contains(c.Name))];
    }

    /// <summary>Where Dishu and Ruva are in the plan of a drawing book. The usual words would keep every person off the pages,
    /// and many characters are people.</summary>
    public const string HeroPlan = "do not put them in the pages, which show only the characters of old tales named below, with withHeroes false on every page; still name them in the blurb";

    /// <summary>The idea that a drawing book starts with. The owner can change it.</summary>
    public static string DrawingIdea(BookType type, IReadOnlyList<ClassicCharacter> characters)
    {
        var verb = type == BookType.HowToDraw ? "Learn to draw" : "Colour";
        if (characters is [var only])
        {
            return $"{verb} {StoryName(only)} from \"{only.Story}\", in a new {(type == BookType.HowToDraw ? "pose" : "scene")} on every page";
        }

        var names = characters.Take(4).Select(StoryName).ToList();
        return $"{verb} {characters.Count} characters of old tales: {string.Join(", ", names)}{(characters.Count > names.Count ? " and more" : "")}";
    }

    /// <summary>The idea that a colouring book about one god or hero starts with, when its scenes come from old stories.</summary>
    public static string StoriesIdea(IReadOnlyList<ClassicCharacter> characters, IReadOnlyList<Stories.ClassicStory> stories) =>
        $"Colour {string.Join(" and ", characters.Select(StoryName))} in scenes from {(stories.Count == 1 ? "the old story" : $"{stories.Count} old stories")}: {string.Join(", ", stories.Take(4).Select(s => s.Name))}{(stories.Count > 4 ? " and more" : "")}";

    /// <summary>What the chosen characters have in common, for the theme of a drawing book.</summary>
    public static string DrawingTheme(IReadOnlyList<ClassicCharacter> characters) =>
        characters is [var only] ? only.Story
        : characters.Select(c => c.Subcategory).Distinct().ToList() is [{ Length: > 0 } group] ? group
        : characters.Select(c => c.Category).Distinct().ToList() is [{ Length: > 0 } category] ? category
        : "Characters of old tales";

    public static IReadOnlyList<string> Ids(string? stored) =>
        (stored ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>Why this character can't star in a book, in plain words, or null when it can.</summary>
    public static string? WhyNot(ClassicCharacter character, ContentSafety safety) =>
        !character.ReadyToUse ? character.Eligibility[(character.Eligibility.IndexOf(':', StringComparison.Ordinal) + 1)..].Trim()
        : safety.Check(character.Name).Count > 0 ? "its name has a word that children's books here don't use"
        : null;

    /// <summary>The idea that "Make a story" starts with. The owner can change it.</summary>
    public static string Idea(ClassicCharacter character) =>
        $"A new story about {character.Name}, from \"{character.Story}\". In the old tale: {character.Summary}";

    /// <summary>What the character is called in a story. The library's "The Tortoise of the Great Race" tells one tortoise from
    /// another; in its own story it is "Tortoise".</summary>
    public static string StoryName(ClassicCharacter character)
    {
        var name = character.Name;
        if (OfStory().Match(name) is { Success: true } of && Letters(character.Story).Contains(Letters(of.Groups["story"].Value), StringComparison.Ordinal))
        {
            name = of.Groups["name"].Value;
        }

        if (character.Kind == "Talking animal" && name.StartsWith("The ", StringComparison.Ordinal))
        {
            name = AnimalTail().Split(name)[0];
        }

        return name.StartsWith("The ", StringComparison.Ordinal) ? name[4..] : name;
    }

    /// <summary>The characters as the book's cast. Two with the same short name keep their whole names. Weapons and words
    /// that a children's book can't have are left out.</summary>
    public static List<BibleCharacter> Cast(IReadOnlyList<ClassicCharacter> characters, ContentSafety safety)
    {
        var names = characters.Select(StoryName).ToList();
        return [.. characters.Select((c, i) => new BibleCharacter
        {
            Name = names.Count(n => n.Equals(names[i], StringComparison.OrdinalIgnoreCase)) > 1 ? c.Name : names[i],
            Look = LookOf(c, safety),
            Clothes = c.Clothing == "None" ? "" : Fits(c.Clothing, safety),
            Always = string.Join(", ", c.Accessories.Where(a => !Weapon().IsMatch(a) && safety.Check(a).Count == 0)),
        })];
    }

    /// <summary>The look without what can't be drawn; when little is left, what the character is.</summary>
    private static string LookOf(ClassicCharacter character, ContentSafety safety) =>
        new[] { character.Look, character.Look.Split(" with ")[0], character.Species, character.Kind }
            .Select(text => Fits(text, safety)).FirstOrDefault(text => text.Length > 0) ?? "";

    private static string Fits(string text, ContentSafety safety) =>
        string.Join(", ", text.Split(", ").Where(part => !Weapon().IsMatch(part) && safety.Check(part).Count == 0));

    private static string Letters(string text) => string.Concat(text.Replace("the ", "", StringComparison.OrdinalIgnoreCase).Where(char.IsLetterOrDigit)).ToUpperInvariant();

    [GeneratedRegex("^(?<name>.+?) of (?:the )?(?<story>.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex OfStory();

    [GeneratedRegex(" (?:of|who|that|with|in|from|on|at|and the) ", RegexOptions.IgnoreCase)]
    private static partial Regex AnimalTail();

    [GeneratedRegex(@"\b(swords?|bow(?! tie)|arrows?|quiver|spears?|daggers?|axe|mace|club|lance|trident|shield|sling|whip|gun|knife|knives|weapons?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Weapon();
}
