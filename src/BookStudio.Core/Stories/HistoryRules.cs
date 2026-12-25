using System.Text.RegularExpressions;
using BookStudio.Core.Books;

namespace BookStudio.Core.Stories;

/// <summary>The limits for real people in history books ("History" in the configuration).</summary>
public sealed class HistoryOptions
{
    /// <summary>Only people who died at least this many full years ago.</summary>
    public int MinYearsSinceDeath { get; set; } = 60;

    /// <summary>The fewest ticked facts a story is written from.</summary>
    public int MinFacts { get; set; } = 5;

    public int MaxFacts { get; set; } = 12;

    /// <summary>Names a history book never uses. Empty means <see cref="DefaultLeaveOut"/> (kept out of the property,
    /// because configuration binding adds to a list's starting values).</summary>
    public List<string> LeaveOut { get; set; } = [];

    /// <summary>Protected for commercial use by India's Emblems and Names (Prevention of Improper Use) Act, 1950.</summary>
    public static readonly string[] DefaultLeaveOut = ["Gandhi", "Gandhiji", "Mahatma", "Nehru", "Shivaji"];

    public IReadOnlyList<string> NeverUsed => LeaveOut.Count > 0 ? LeaveOut : DefaultLeaveOut;
}

/// <summary>History books: story collections where Grandpa or Grandma tells Dishu and Ruva a true story. They are the only
/// books that may name real people, and only people of the past whom the owner approved at Gate 1.</summary>
public static class HistoryRules
{
    /// <summary>The kind of story collection that is a history book.</summary>
    public const string Kind = "History";

    /// <summary>The series history books join, so they share a look and the grandparents' reference pictures.</summary>
    public const string SeriesName = "Stories with Grandpa and Grandma";

    public const int DefaultStories = 6;
    public const string DefaultAgeRange = "7-9";

    /// <summary>The grandparents' starting looks, added to the heroes' looks in a history book. Their names are not
    /// followed by a comma: that would make each of them a hero every story must name.</summary>
    public const string DefaultGrandparentsLook =
        "Their grandparents tell the stories: Grandpa is a slim Indian man of about 68 with short neat white hair, a white moustache, round thin glasses, a cream cotton kurta and a white veshti with a thin green border. " +
        "Grandma is a small round-faced Indian woman of about 64 with grey hair in a low bun with a small jasmine garland, a round red bindi, a plum cotton saree with a thin gold border and a cream blouse. Both are warm, patient and playful.";

    /// <summary>The two characters added to Settings → Characters on the owner's tap, as drafts.</summary>
    public static readonly (string Name, string Description)[] Starters =
    [
        ("Grandpa", "Dishu and Ruva's grandfather: a slim Indian man of about 68 with short neat white hair, a white moustache, round thin glasses, a cream cotton kurta and a white veshti with a thin green border. Warm, patient and playful."),
        ("Grandma", "Dishu and Ruva's grandmother: a small round-faced Indian woman of about 64 with grey hair in a low bun with a small jasmine garland, a round red bindi, a plum cotton saree with a thin gold border and a cream blouse. Warm, patient and playful."),
    ];

    /// <summary>What the cover, the chart and the look of the book show: the family, never a real person.</summary>
    public const string CoverScene = "Grandpa and Grandma telling Dishu and Ruva a story at home, with old books, a brass lamp and a notebook around them";

    /// <summary>The storytellers' names, for pictures and checks.</summary>
    public static readonly IReadOnlyList<string> Grandparents = [.. Starters.Select(s => s.Name)];

    public static bool IsHistory(Book book) => book.Type == BookType.StoryCollection && IsHistoryKind(book.StoryKind);

    public static bool IsHistoryKind(string? kind) => string.Equals(kind?.Trim(), Kind, StringComparison.OrdinalIgnoreCase);

    /// <summary>The name in <paramref name="text"/> that history books never use, or null.</summary>
    public static string? NeverUsed(string? text, HistoryOptions options) =>
        options.NeverUsed.FirstOrDefault(name => Regex.IsMatch(text ?? "", $@"(?<![\p{{L}}\p{{M}}]){Regex.Escape(name)}(?![\p{{L}}\p{{M}}])", RegexOptions.IgnoreCase));

    /// <summary>Why this person can't be in a book, in plain words, or null when they can.</summary>
    public static string? PersonProblem(HistoryPerson person, int year, HistoryOptions options) =>
        NeverUsed(person.Name, options) is { } name ? $"{name} is a name the law keeps out of commercial books."
        : person.Died is not { } died ? $"The year {person.Name} died isn't known, so they can't be used."
        : died >= year - options.MinYearsSinceDeath ? $"{person.Name} died in {died}. Only people who died more than {options.MinYearsSinceDeath} years ago can be used."
        : null;

    /// <summary>What is still missing before this story may be written, in plain words, or null when it is ready.</summary>
    public static string? NotReady(StoryPart part, int year, HistoryOptions options)
    {
        var sheet = part.History;
        if (NeverUsed(part.Concept, options) is { } name)
        {
            return $"Story {part.Number}: {name} is a name the law keeps out of commercial books. Change the idea.";
        }

        if (sheet is null)
        {
            return $"Story {part.Number}: its facts are not looked up yet.";
        }

        if (sheet.Problem is { } problem)
        {
            return $"Story {part.Number}: {problem}";
        }

        if (sheet.People.Count == 0)
        {
            return $"Story {part.Number}: no person from the past was found.";
        }

        return sheet.People.Select(p => PersonProblem(p, year, options)).FirstOrDefault(p => p is not null) is { } person ? $"Story {part.Number}: {person} Change the idea."
            : sheet.People.FirstOrDefault(p => !p.Approved) is { } waiting ? $"Story {part.Number}: approve the name {waiting.Name}."
            : sheet.Ticked.Count < options.MinFacts ? $"Story {part.Number}: tick at least {options.MinFacts} facts ({sheet.Ticked.Count} ticked)."
            : null;
    }

    // ---- Notes on the book ----

    private const string LookingUp = "Looking up the facts";

    public static string LookingUpNote(int story) => $"{LookingUp} for story {story}";

    /// <summary>The app is looking up facts: nothing about the book can be changed meanwhile.</summary>
    public static bool IsLookingUp(Book book) => book.StatusNote?.StartsWith(LookingUp, StringComparison.Ordinal) == true;

    /// <summary>A later story's idea was changed, so its new facts wait for the owner.</summary>
    public static string FactsWaitingNote(int story) => $"Waiting for you: story {story} facts";
}
