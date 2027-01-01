namespace BookStudio.Core.Kids;

/// <summary>The games of the kids' app. The name is what the phone knows a kind by, so it never changes.</summary>
public enum GameKind
{
    Jigsaw,
    Pictures,
    Words,
    Memory,
    Quiz,
    Counting,
    Numbers,
    Letters,
    Shapes,
    Colours,
    Hidden,
    Maze,
    Sort,
    Challenge,
}

/// <summary>A page of a book that is in the app. Games have no pictures of their own, so nothing gets past the three gates.</summary>
public sealed record GamePicture(Guid Title, int Page);

/// <param name="Place">Where it belongs, counted from 0. Only for sorting.</param>
public sealed record GameThing(string Word, GamePicture? Picture = null, int Place = 0);

/// <param name="Answers">The first one is right. The phone mixes them.</param>
public sealed record GameQuestion(string Text, IReadOnlyList<string> Answers, GamePicture? Picture = null);

/// <summary>What a game is made of. Each kind uses only its own part (<see cref="GameRules.Tidy"/>).</summary>
/// <param name="Across">A jigsaw has this many pieces across, and as many down.</param>
/// <param name="Level">1 to 3, for what the phone makes up by itself: mazes, counting, letters and so on.</param>
/// <param name="Rounds">How many questions of those.</param>
public sealed record GameSetup(int Across = 3, int Level = 1, int Rounds = 5)
{
    public GamePicture? Picture { get; init; }
    public IReadOnlyList<GameThing> Things { get; init; } = [];
    public IReadOnlyList<GameQuestion> Questions { get; init; } = [];
    public IReadOnlyList<string> Places { get; init; } = [];

    /// <summary>The games of a challenge, one after the other.</summary>
    public IReadOnlyList<Guid> Games { get; init; } = [];

    public IEnumerable<GamePicture> Pictures() =>
        new[] { Picture }.Concat(Things.Select(t => t.Picture)).Concat(Questions.Select(q => q.Picture)).OfType<GamePicture>();
}

/// <summary>A game of the kids' app. Children play what was published; the owner changes the draft beside it.</summary>
public sealed class KidsGame
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public GameKind Kind { get; set; }
    public string Name { get; set; } = "";

    /// <summary>The language of its words. Null: a game without words, for everybody.</summary>
    public string? Language { get; set; }
    public int AgeFrom { get; set; } = 3;
    public int AgeTo { get; set; } = 8;

    /// <summary>The draft (<see cref="GameSetup"/>).</summary>
    public string SetupJson { get; set; } = "{}";

    /// <summary>What children play (<see cref="GameCopy"/>). Null: not in the app.</summary>
    public string? PublishedJson { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public string? PublishedBy { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
}

/// <summary>A game as the owner approved it.</summary>
public sealed record GameCopy(string Name, string? Language, int AgeFrom, int AgeTo, GameSetup Setup);

/// <summary>The best somebody did in a game, on whichever phone.</summary>
public sealed class GameResult
{
    public string UserId { get; set; } = "";
    public Guid GameId { get; set; }
    public int Stars { get; set; }
    public DateTimeOffset FirstAt { get; set; }

    /// <summary>The same news twice, or in another order, ends the same: the most stars and the earliest time.</summary>
    public void Merge(int stars, DateTimeOffset at)
    {
        Stars = Math.Max(Stars, Math.Clamp(stars, 1, 3));
        FirstAt = FirstAt == default || at < FirstAt ? at : FirstAt;
    }
}

public static class GameRules
{
    public const int MaxName = 60, MaxWord = 30, MaxQuestion = 120, MaxAnswer = 40;
    public static readonly IReadOnlyList<string> Languages = ["English", "Tamil", "Hindi"];

    public static string Label(GameKind kind) => kind switch
    {
        GameKind.Jigsaw => "Jigsaw",
        GameKind.Pictures => "Match the pictures",
        GameKind.Words => "Match words and pictures",
        GameKind.Memory => "Memory cards",
        GameKind.Quiz => "Quiz",
        GameKind.Counting => "Counting",
        GameKind.Numbers => "Number order",
        GameKind.Letters => "Letters",
        GameKind.Shapes => "Shapes",
        GameKind.Colours => "Colours",
        GameKind.Hidden => "Hidden things",
        GameKind.Maze => "Maze",
        GameKind.Sort => "Put things in their place",
        _ => "Challenge: games in a row",
    };

    public static bool HasWords(GameKind kind) => kind is GameKind.Words or GameKind.Quiz or GameKind.Sort or GameKind.Letters;

    /// <summary>The phone makes these up anew each time, from a level and a number of questions.</summary>
    public static bool MakesItself(GameKind kind) => kind is GameKind.Counting or GameKind.Numbers or GameKind.Letters or GameKind.Shapes or GameKind.Colours or GameKind.Maze;

    public static bool NeedsPicture(GameKind kind) => kind is GameKind.Jigsaw or GameKind.Hidden;

    public static bool HasThings(GameKind kind) => kind is GameKind.Pictures or GameKind.Words or GameKind.Memory or GameKind.Sort;

    /// <summary>Why this game can't be played, in words for the owner, or null when it can.</summary>
    public static string? WhyNot(GameKind kind, string name, string? language, int ageFrom, int ageTo, GameSetup setup) =>
        string.IsNullOrWhiteSpace(name) || name.Length > MaxName ? $"Give the game a name of at most {MaxName} letters."
        : HasWords(kind) && (language is null || !Languages.Contains(language)) ? "Choose the language of its words."
        : kind == GameKind.Letters && language == "Hindi" ? "Letters are there in English and Tamil."
        : ageFrom < 0 || ageTo < ageFrom || ageTo > 18 ? "The ages go from the younger to the older one, 18 at most."
        : kind switch
        {
            GameKind.Jigsaw or GameKind.Hidden when setup.Picture is null => "Choose a picture.",
            GameKind.Jigsaw when setup.Across is < 2 or > 6 => "A jigsaw has 2 to 6 pieces across.",
            GameKind.Pictures or GameKind.Words or GameKind.Memory => Pairs(kind, setup.Things),
            GameKind.Sort => Sorting(setup),
            GameKind.Quiz => Questions(setup.Questions),
            GameKind.Challenge when setup.Games.Distinct().Count() is < 2 or > 6 => "Choose 2 to 6 games.",
            _ when MakesItself(kind) && (setup.Level is < 1 or > 3 || setup.Rounds is < 3 or > 10) => "Choose a level and 3 to 10 questions.",
            _ => null,
        };

    private static string? Pairs(GameKind kind, IReadOnlyList<GameThing> things) =>
        things.Count is < 2 or > 10 ? "Choose 2 to 10 pictures."
        : things.Any(t => t.Picture is null) ? "Every pair needs a picture."
        : things.Select(t => t.Picture).Distinct().Count() < things.Count ? "Each picture can be there only once."
        : kind != GameKind.Words ? null
        : things.FirstOrDefault(t => !Fits(t.Word, MaxWord)) is not null ? $"Every picture needs a word of at most {MaxWord} letters."
        : Twice(things.Select(t => t.Word)) is { } word ? $"“{word}” is there twice, so nobody could tell the right one." : null;

    private static string? Sorting(GameSetup setup) =>
        setup.Places.Count is < 2 or > 4 ? "Name 2 to 4 places."
        : setup.Places.Any(p => !Fits(p, MaxWord)) ? $"Every place needs a name of at most {MaxWord} letters."
        : Twice(setup.Places) is { } place ? $"The place “{place}” is there twice."
        : setup.Things.Count is < 2 or > 12 ? "Choose 2 to 12 things."
        : setup.Things.Any(t => !Fits(t.Word, MaxWord)) ? $"Every thing needs a word of at most {MaxWord} letters."
        : Twice(setup.Things.Select(t => t.Word)) is { } thing ? $"“{thing}” is there twice."
        : setup.Things.Any(t => t.Place < 0 || t.Place >= setup.Places.Count) ? "Every thing needs one of the places." : null;

    private static string? Questions(IReadOnlyList<GameQuestion> questions)
    {
        if (questions.Count is < 1 or > 10)
        {
            return "Write 1 to 10 questions.";
        }

        foreach (var (question, number) in questions.Select((q, i) => (q, i + 1)))
        {
            var problem =
                !Fits(question.Text, MaxQuestion) ? $"needs words, {MaxQuestion} letters at most."
                : question.Answers.Count is < 2 or > 4 ? "needs 2 to 4 answers."
                : question.Answers.Any(a => !Fits(a, MaxAnswer)) ? $"has an answer that is empty or longer than {MaxAnswer} letters."
                : Twice(question.Answers) is { } answer ? $"has the answer “{answer}” twice."
                : null;
            if (problem is not null)
            {
                return $"Question {number} {problem}";
            }
        }

        return null;
    }

    private static bool Fits(string? text, int most) => !string.IsNullOrWhiteSpace(text) && text.Trim().Length <= most;

    private static string? Twice(IEnumerable<string> words) => words.GroupBy(w => w.Trim(), StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1)?.Key;

    /// <summary>A setup with only what its kind uses.</summary>
    public static GameSetup Tidy(GameKind kind, GameSetup setup) => new(
        kind == GameKind.Jigsaw ? setup.Across : 3, MakesItself(kind) ? setup.Level : 1, MakesItself(kind) ? setup.Rounds : 5)
    {
        Picture = NeedsPicture(kind) ? setup.Picture : null,
        Things = HasThings(kind) ? [.. setup.Things.Select(t => t with { Word = (t.Word ?? "").Trim(), Place = kind == GameKind.Sort ? t.Place : 0 })] : [],
        Questions = kind == GameKind.Quiz ? [.. setup.Questions.Select(q => q with { Text = q.Text.Trim(), Answers = [.. q.Answers.Select(a => a.Trim()).Where(a => a.Length > 0)] })] : [],
        Places = kind == GameKind.Sort ? [.. setup.Places.Select(p => p.Trim()).Where(p => p.Length > 0)] : [],
        Games = kind == GameKind.Challenge ? [.. setup.Games.Distinct()] : [],
    };

    /// <summary>Every word a child would read or hear.</summary>
    public static IEnumerable<string> WordsOf(string name, GameSetup setup) =>
        [name, .. setup.Things.Select(t => t.Word), .. setup.Places, .. setup.Questions.SelectMany(q => q.Answers.Prepend(q.Text))];

    /// <summary>A first set of games that need no picture and no words: the phone makes them up.</summary>
    public static IEnumerable<(GameKind Kind, string Name, string? Language, int From, int To, GameSetup Setup)> Ready() =>
    [
        (GameKind.Counting, "Count to 5", null, 3, 5, new(Level: 1)),
        (GameKind.Counting, "Count to 10", null, 4, 7, new(Level: 2)),
        (GameKind.Numbers, "Which number is missing?", null, 4, 7, new(Level: 1)),
        (GameKind.Letters, "English letters", "English", 3, 6, new(Level: 1)),
        (GameKind.Letters, "தமிழ் எழுத்துகள்", "Tamil", 3, 7, new(Level: 1)),
        (GameKind.Shapes, "Find the shape", null, 3, 5, new(Level: 1)),
        (GameKind.Colours, "Find the colour", null, 3, 5, new(Level: 1)),
        (GameKind.Maze, "Little maze", null, 4, 6, new(Level: 1)),
        (GameKind.Maze, "Big maze", null, 6, 10, new(Level: 3)),
    ];
}
