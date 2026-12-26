using System.Text.RegularExpressions;
using BookStudio.Core.Books;

namespace BookStudio.Core.Characters;

/// <summary>Characters of old tales as the stars of a book (Phase 37): which books and characters can, and how a library
/// character is described to the writer and the drawing model.</summary>
public static partial class LibraryStars
{
    /// <summary>Characters in one book. More than this and the pictures get crowded.</summary>
    public const int Max = 4;

    /// <summary>The longest list of character IDs kept with a book.</summary>
    public const int MaxIdsLength = 100;

    /// <summary>Which books can star library characters.</summary>
    public static bool CanBe(BookType type) => type is BookType.PictureStory or BookType.Comic;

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
