using BookStudio.Core.Books;
using BookStudio.Core.Characters;

namespace BookStudio.Core.Stories;

/// <summary>Books made from the story library (Phase 50): which stories fit which kind of book, and what a new book starts
/// with. True stories go into history books only, because real people are allowed nowhere else.</summary>
public static class StoryLibrary
{
    /// <summary>The two sizes, as the owner calls them.</summary>
    public const string Big = "big", Small = "small";

    /// <summary>The longest list of story IDs kept with a book.</summary>
    public const int MaxIdsLength = 200;

    /// <summary>The kind of story collection that old tales start with.</summary>
    public const string CollectionKind = "Custom";

    public static readonly IReadOnlyList<(string Value, string Label)> Parts = [("Indian", "Indian stories"), ("World", "World stories"), ("True", "True stories")];
    public static readonly IReadOnlyList<string> Ages = ["3-5", "6-8", "9-12", "adults"];
    public static readonly IReadOnlyList<string> Kinds = ["picture story", "comic", "colouring book"];

    /// <summary>Which books can be made from a library story.</summary>
    public static bool CanBe(BookType type) => type is BookType.StoryCollection || OneStory(type);

    /// <summary>Books that tell one story from beginning to end.</summary>
    private static bool OneStory(BookType type) => type is BookType.PictureStory or BookType.Comic or BookType.Colouring or BookType.ColourByExample;

    public static IReadOnlyList<string> Ids(string? stored) => LibraryStars.Ids(stored);

    /// <summary>Why this story can't become a book, in plain words, or null when it can.</summary>
    public static string? WhyNot(ClassicStory story) =>
        story.Ready ? null : story.Rights.Replace("CHECK: ", "", StringComparison.Ordinal);

    /// <summary>Whether these stories can be the pages of one colouring book: somebody the owner chose is in all of them, such as
    /// Krishna (Phase 87).</summary>
    private static bool AboutOne(BookType type, IReadOnlyList<ClassicStory> stories, IReadOnlyList<string>? characterIds) =>
        type is BookType.Colouring or BookType.ColourByExample
        && characterIds is not null && characterIds.Any(id => stories.All(s => s.Characters.Contains(id, StringComparer.OrdinalIgnoreCase)));

    /// <summary>Why these stories can't be this book, in words for the owner, or null when they can. The chosen characters
    /// matter for a colouring book with several stories.</summary>
    public static string? Problem(BookType type, string? storyKind, IReadOnlyList<ClassicStory> stories, IReadOnlyList<string>? characterIds = null)
    {
        if (stories.Count == 0)
        {
            return null;
        }

        if (stories.FirstOrDefault(s => !s.Ready) is { } notReady)
        {
            return $"\"{notReady.Name}\" can't be made into a book yet: {WhyNot(notReady)}.";
        }

        if (!CanBe(type))
        {
            return "A story from the library can be a picture story, comic, colouring book (also with example) or story collection.";
        }

        var history = type == BookType.StoryCollection && HistoryRules.IsHistoryKind(storyKind);
        if (stories.Any(s => s.True) && !history)
        {
            return $"\"{stories.First(s => s.True).Name}\" is a true story. Real people can only be in a story collection of the kind History, where you approve each name and tick the facts.";
        }

        if (history && stories.FirstOrDefault(s => !s.True) is { } tale)
        {
            return $"\"{tale.Name}\" is an old tale, not history. Choose another kind of stories, or take it out.";
        }

        return OneStory(type) && stories.Count > 1 && !AboutOne(type, stories, characterIds) ? "This kind of book tells one story. Keep one, or make a story collection."
            : stories.Count > StoryPartRules.MaxStories ? $"One book has at most {StoryPartRules.MaxStories} stories."
            : null;
    }

    /// <summary>The characters of a story who keep their names and looks: those that may star in a book, at most
    /// <see cref="LibraryStars.Max"/>, the most important first.</summary>
    public static IReadOnlyList<ClassicCharacter> Stars(ClassicStory story, ClassicCharacters characters, ContentSafety safety) =>
        [.. story.Characters.Select(characters.Find).OfType<ClassicCharacter>().Where(c => LibraryStars.WhyNot(c, safety) is null).Take(LibraryStars.Max)];

    /// <summary>Whether this story can be ticked beside those already chosen: true stories and old tales don't mix.</summary>
    public static bool GoesWith(ClassicStory story, IReadOnlyList<ClassicStory> chosen) =>
        story.Ready && (story.True || !story.Big) && chosen.Count < StoryPartRules.MaxStories && chosen.All(c => c.True == story.True);

    /// <summary>The books one old tale can start as, by their word in the address of New book.</summary>
    public const string AsStory = "story", AsComic = "comic", AsColouring = "colouring";

    /// <summary>The book a new idea starts with: for one old tale the book the owner tapped (<paramref name="wanted"/>), or else
    /// the kind that suits it; several stories and true stories start a collection.</summary>
    public static BookType StartType(IReadOnlyList<ClassicStory> stories, string? wanted = null) =>
        stories.Count != 1 || stories[0].True ? BookType.StoryCollection
        : wanted switch
        {
            AsStory => BookType.PictureStory,
            AsComic => BookType.Comic,
            AsColouring => BookType.Colouring,
            _ => stories[0].Kind switch { "comic" => BookType.Comic, "colouring book" => BookType.Colouring, _ => BookType.PictureStory },
        };

    /// <summary>The age range a new book starts with: the oldest one of its stories, so none is too hard for its reader.</summary>
    public static string AgeRange(IReadOnlyList<ClassicStory> stories) =>
        stories.Select(s => s.Age).MaxBy(a => Ages.ToList().IndexOf(a)) switch { "adults" => GrownUps.AgeRange, null => "", var ages => ages };

    /// <summary>The idea a new book starts with. The owner can change it.</summary>
    public static string Idea(IReadOnlyList<ClassicStory> stories) =>
        stories is [{ True: false } one] ? $"The old story \"{one.Name}\", told in new words: {one.Story}"
        : stories.All(s => s.True) ? "True stories from history, told by Grandpa and Grandma"
        : $"Old stories told in new words: {string.Join(", ", stories.Take(4).Select(s => s.Name))}{(stories.Count > 4 ? " and more" : "")}";

    public static string Theme(IReadOnlyList<ClassicStory> stories) =>
        stories is [{ True: false } one] ? one.Lesson
        : stories.Select(s => s.Group).Distinct().ToList() is [var group] ? group : stories.All(s => s.True) ? "True stories" : "Old stories";

    /// <summary>One story's line in a collection. It starts with the story's name, by which <see cref="In"/> finds it again.</summary>
    public static string Concept(ClassicStory story)
    {
        var text = $"{story.Name}: {story.Story}";
        return text.Length <= StoryPart.MaxConceptLength ? text : text[..(text.LastIndexOf(". ", StoryPart.MaxConceptLength - 1, StringComparison.Ordinal) + 1)];
    }

    /// <summary>The story that a line of a collection is about, or null when the owner wrote another idea in its place.</summary>
    public static ClassicStory? In(string? concept, IReadOnlyList<ClassicStory> stories) =>
        stories.OrderByDescending(s => (concept ?? "").StartsWith($"{s.Name}:", StringComparison.OrdinalIgnoreCase)).ThenByDescending(s => s.Name.Length)
            .FirstOrDefault(s => (concept ?? "").Contains(s.Name, StringComparison.OrdinalIgnoreCase));
}
