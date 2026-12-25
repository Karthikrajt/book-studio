using BookStudio.Core.Stories;

namespace BookStudio.Core.Books;

/// <summary>Where one story of a story collection is on its way (Phase 15). Stories are made one at a time: words,
/// the owner's OK, pictures, the owner's OK, then the next story.</summary>
public enum StoryPartState
{
    /// <summary>Not started: only the owner's concept exists.</summary>
    Waiting = 0,

    /// <summary>The app is writing the words.</summary>
    WritingWords = 1,

    /// <summary>The words wait for the owner: approve, rewrite with a note, or edit them.</summary>
    WordsReady = 2,

    /// <summary>The owner approved the words; the app is drawing the pictures.</summary>
    DrawingPictures = 3,

    /// <summary>The pictures wait for the owner: approve, or redraw one with a note.</summary>
    PicturesReady = 4,

    /// <summary>Words and pictures approved: the story is locked and the next one may start.</summary>
    Approved = 5,
}

/// <summary>One story of a story collection book: the owner's concept, its title and how far it has got. Its words
/// and pictures are the version's pages with the same <see cref="Page.StoryNumber"/>. Every version copies its
/// stories, as it copies its pages.</summary>
public sealed class StoryPart
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid BookVersionId { get; set; }

    /// <summary>1 for the first story.</summary>
    public int Number { get; set; }

    /// <summary>The owner's one-line idea for this story (or a suggestion the owner kept).</summary>
    public string Concept { get; set; } = "";

    /// <summary>The story's title, written with the words. Empty before then.</summary>
    public string Title { get; set; } = "";

    public StoryPartState State { get; set; }

    /// <summary>How many times the owner asked for the words to be written again (at most <see cref="Page.MaxRedos"/>).</summary>
    public int WordsRedoCount { get; set; }

    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }

    /// <summary>In a history book: the real people and facts this story may use (<see cref="HistorySheet"/>) as JSON.
    /// Null in other books, and until the facts are looked up.</summary>
    public string? HistoryJson { get; set; }

    public HistorySheet? History => HistorySheet.Parse(HistoryJson);

    public const int MaxConceptLength = 300;
    public const int MaxTitleLength = 120;

    public StoryPart Copy() => new()
    {
        Number = Number,
        Concept = Concept,
        Title = Title,
        State = State,
        WordsRedoCount = WordsRedoCount,
        ApprovedBy = ApprovedBy,
        ApprovedAt = ApprovedAt,
        HistoryJson = HistoryJson,
    };
}

/// <summary>The rules for story collections: how many stories, how long a story is for the age range, how a story
/// moves from state to state, and which story is next. Pure, so tests cover them.</summary>
public static class StoryPartRules
{
    public const int MinStories = 3;
    public const int MaxStories = 15;
    public const int DefaultStories = 10;

    public const int MinPicturesPerStory = 1;
    public const int MaxPicturesPerStory = 3;
    public const int DefaultPicturesPerStory = 2;

    /// <summary>Pages before the stories: title page, copyright and dedication, "Meet the characters", contents.</summary>
    public const int FrontMatterPages = 4;

    public static int ClampStories(int stories) => Math.Clamp(stories, MinStories, MaxStories);

    public static int ClampPictures(int pictures) => Math.Clamp(pictures, MinPicturesPerStory, MaxPicturesPerStory);

    private static readonly Dictionary<StoryPartState, StoryPartState[]> Moves = new()
    {
        [StoryPartState.Waiting] = [StoryPartState.WritingWords],
        [StoryPartState.WritingWords] = [StoryPartState.WordsReady, StoryPartState.Waiting],
        [StoryPartState.WordsReady] = [StoryPartState.WritingWords, StoryPartState.DrawingPictures],
        [StoryPartState.DrawingPictures] = [StoryPartState.PicturesReady, StoryPartState.WordsReady],
        [StoryPartState.PicturesReady] = [StoryPartState.DrawingPictures, StoryPartState.Approved],
        [StoryPartState.Approved] = [StoryPartState.WordsReady],
    };

    public static bool CanMove(StoryPartState from, StoryPartState to) => Moves.TryGetValue(from, out var next) && next.Contains(to);

    /// <summary>Moves a story on, or throws when the move is not allowed.</summary>
    public static void MoveTo(StoryPart part, StoryPartState next)
    {
        if (!CanMove(part.State, next))
        {
            throw new InvalidOperationException($"Story {part.Number} can't go from {part.State} to {next}.");
        }

        part.State = next;
    }

    /// <summary>The story being worked on or waiting for the owner: the first one not approved. Null when every story
    /// is approved. A later story can never start while an earlier one is not approved.</summary>
    public static StoryPart? Current(IEnumerable<StoryPart> parts) =>
        parts.OrderBy(p => p.Number).FirstOrDefault(p => p.State != StoryPartState.Approved);

    /// <summary>True when the owner's OK is needed before anything else happens.</summary>
    public static bool WaitsForOwner(StoryPart? part) => part?.State is StoryPartState.WordsReady or StoryPartState.PicturesReady;

    /// <summary>"Waiting for you: story 3 words" (or pictures), shown on the book and Today.</summary>
    public static string WaitingNote(StoryPart part) =>
        $"Waiting for you: story {part.Number} {(part.State == StoryPartState.PicturesReady ? "pictures" : "words")}";

    /// <summary>The words a story should have for the age range: a short read for the youngest children.</summary>
    public static (int Min, int Max) WordRange(string? ageRange)
    {
        if (StoryRules.IsOlderReaders(ageRange))
        {
            return (700, 1400);
        }

        var top = System.Text.RegularExpressions.Regex.Matches(ageRange ?? "", @"\d+")
            .Select(m => int.Parse(m.Value, System.Globalization.CultureInfo.InvariantCulture))
            .DefaultIfEmpty(8)
            .Max();
        return top switch
        {
            <= 5 => (200, 500),
            <= 8 => (350, 750),
            _ => (500, 1000),
        };
    }

    /// <summary>The name of a story's length check.</summary>
    public const string LengthCheck = "Story length";

    /// <summary>A whole story's length check, shown on its first page.</summary>
    public static PageCheck CheckLength(string storyText, string? ageRange)
    {
        var words = StoryRules.WordCount(storyText);
        var (min, max) = WordRange(ageRange);
        return new PageCheck
        {
            Name = LengthCheck,
            Passed = words >= min && words <= max,
            Detail = words < min ? $"{words} words: short for ages {ageRange} ({min} to {max})"
                : words > max ? $"{words} words: long for ages {ageRange} ({min} to {max})"
                : $"{words} words ({min} to {max} for ages {ageRange})",
        };
    }

    /// <summary>The owner's concepts, one per line, cleaned: numbering and bullets removed, empty lines kept as empty
    /// slots for suggestions, at most <paramref name="stories"/> lines.</summary>
    public static List<string> SplitConcepts(string? text, int stories)
    {
        var lines = (text ?? "").Replace("\r", "", StringComparison.Ordinal).Split('\n')
            .Select(l => System.Text.RegularExpressions.Regex.Replace(l.Trim(), @"^(\d+[.)]|[-•*])\s*", "").Trim())
            .Select(l => l.Length > StoryPart.MaxConceptLength ? l[..StoryPart.MaxConceptLength] : l)
            .ToList();
        while (lines.Count > 0 && lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        var count = ClampStories(stories);
        return [.. lines.Take(count), .. Enumerable.Repeat("", Math.Max(0, count - lines.Count))];
    }
}
