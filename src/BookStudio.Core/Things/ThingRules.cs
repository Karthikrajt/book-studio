using BookStudio.Core.Books;
using BookStudio.Core.Characters;

namespace BookStudio.Core.Things;

/// <summary>Which things of the thing library can be in which book, and how they are described to the writer and the drawing
/// model.</summary>
public static class ThingRules
{
    /// <summary>Things in one story. More than this and the story turns into a list.</summary>
    public const int MaxInStory = 5;

    /// <summary>A real person must have died more than this many years ago, as in history books.</summary>
    public const int MinYearsSinceDeath = 60;

    /// <summary>Where Dishu and Ruva are in the plan of a drawing book with things of its own pages.</summary>
    public const string HeroPlan = "do not put them in the pages, which show only what is named below, with withHeroes false on every page; still name them in the blurb";

    /// <summary>What the cover shows when nothing in the book may be on it, because it has only flags and real people.</summary>
    public const string CoverScene = "happy children who colour pictures at a table, with crayons, a round globe without any lines or words, a kite and balloons";

    private static readonly string[] WithoutPeople =
        ["Animals", "Birds", "Sea animals", "Insects and small creatures", "Dinosaurs and animals of long ago", "Flowers", "Trees and plants", "Fruits", "Vegetables", "Food and sweets"];

    /// <summary>A page about this thing shows no people, as on other pages without the heroes.</summary>
    public static bool NoPeople(LibraryThing thing) => WithoutPeople.Contains(thing.Group);

    /// <summary>Flags and real people are never on a cover: an AI would paint a flag wrong, and a book must not sell with a real
    /// person's face.</summary>
    public static bool OnCover(LibraryThing thing) => !thing.IsFlag && !thing.IsPerson;

    /// <summary>The fewest flags in a book of flags only, because each has one page.</summary>
    public const int MinFlags = 10;

    public const string OnlyInThese = "Things from the library can be in picture stories, comics, colouring books (also with example) and How to draw books only.";

    public static bool CanBe(BookType type) => LibraryStars.CanBe(type);

    /// <summary>The most things a kind of book can have. In a drawing book, characters and things share the pages.</summary>
    public static int MaxIn(BookType type) => LibraryStars.HasOwnPages(type) ? LibraryStars.MaxInDrawingBook : MaxInStory;

    public static IReadOnlyList<string> Ids(string? stored) => LibraryStars.Ids(stored);

    /// <summary>Why this thing can't be in this kind of book, in words that follow its name, or null when it can.</summary>
    public static string? WhyNot(BookType type, LibraryThing thing, int year) =>
        thing.Died is { } died && died >= year - MinYearsSinceDeath ? $"died less than {MinYearsSinceDeath} years ago"
        : thing.IsPerson && !LibraryStars.HasOwnPages(type) ? "was a real person, and real people are only in history books, with checked facts"
        : thing.IsPerson && type == BookType.HowToDraw ? "was a real person, and a How to draw book would show them half-drawn"
        : thing.IsFlag && type is not (BookType.Colouring or BookType.ColourByExample) ? "can only be in a colouring book, where the app draws the real flag"
        : thing.IsCountry && type == BookType.HowToDraw ? "is a whole scene, too much to learn in a few steps"
        : null;

    /// <summary>Why these things can't be in this kind of book, in words for the owner, or null when they can.
    /// <paramref name="characters"/> is how many library characters the book has.</summary>
    public static string? Problem(BookType type, IReadOnlyList<LibraryThing> things, int characters, int year)
    {
        if (things.Count == 0)
        {
            return null;
        }

        if (!CanBe(type))
        {
            return OnlyInThese;
        }

        var taken = LibraryStars.HasOwnPages(type) ? characters : 0;
        if (things.Count + taken > MaxIn(type))
        {
            return $"Choose at most {MaxIn(type)} {(taken > 0 ? "characters and things together" : "things")} from the library for this kind of book.";
        }

        if (things.All(t => t.IsFlag) && taken == 0 && things.Count < MinFlags)
        {
            return $"Choose at least {MinFlags} flags, or put other things with them. Each flag has one page, and a book has at least {MinFlags}.";
        }

        return things.FirstOrDefault(t => WhyNot(type, t, year) is not null) is { } not
            ? $"Take out {not.Name}{(not.IsPerson ? ", who" : ", which")} {WhyNot(type, not, year)}."
            : null;
    }

    /// <summary>A thing as a member of the book's cast, so a drawing book gives it pages of its own.</summary>
    public static BibleCharacter Member(LibraryThing thing) => new()
    {
        Name = thing.Name,
        Look = thing.IsCountry ? $"a scene with {thing.Look}" : thing.Look,
    };

    /// <summary>The idea that a book of these things starts with. The owner can change it.</summary>
    public static string Idea(BookType type, IReadOnlyList<LibraryThing> things)
    {
        var names = things.Take(4).Select(t => t.Name).ToList();
        var list = $"{string.Join(", ", names)}{(things.Count > names.Count ? " and more" : "")}";
        return !LibraryStars.HasOwnPages(type) ? $"A new story with {list}"
            : things.Count == 1 ? $"{Verb(type)} {list}, in a new {(type == BookType.HowToDraw ? "pose" : "scene")} on every page"
            : $"{Verb(type)} {things.Count} things: {list}";
    }

    /// <summary>What the chosen things have in common, for the theme of the book.</summary>
    public static string Theme(IReadOnlyList<LibraryThing> things) =>
        things is [var only] ? only.Name
        : things.Select(t => t.Kind).Distinct().ToList() is [{ } kind] ? kind
        : things.Select(t => t.Group).Distinct().ToList() is [{ } group] ? group
        : string.Join(" and ", things.Select(t => t.Group).Distinct().Take(2));

    /// <summary>"1897–1945", or "304–232 BC".</summary>
    public static string? Years(LibraryThing thing) =>
        thing.Died is not { } died ? null : died < 0 ? $"{-thing.Born}–{-died} BC" : $"{thing.Born}–{died}";

    private static string Verb(BookType type) => type == BookType.HowToDraw ? "Learn to draw" : "Colour";
}
