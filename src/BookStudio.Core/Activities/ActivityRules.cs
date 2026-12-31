using BookStudio.Core.Books;

namespace BookStudio.Core.Activities;

/// <summary>The rules for activity books: which activities need a paid picture, which suit which ages, how big each
/// puzzle is for an age, and how a mixed book's pages are chosen.</summary>
public static class ActivityRules
{
    /// <summary>Every activity the owner can choose, in the order they are shown. The pages of made books
    /// (<see cref="MadeBook"/>) are not among them.</summary>
    public static IReadOnlyList<ActivityKind> All { get; } = Enum.GetValues<ActivityKind>().Where(k => !OnlyInMadeBooks(k)).ToList();

    /// <summary>True for the pages that only made books have.</summary>
    public static bool OnlyInMadeBooks(ActivityKind kind) => kind >= ActivityKind.TraceLetter;

    /// <summary>In a mixed book, at most this share of the pages needs a paid picture.</summary>
    public const double MaxPaidShare = 0.4;

    /// <summary>Answers printed on one answers page (2 across, 3 down).</summary>
    public const int AnswersPerPage = 6;

    /// <summary>How many small pictures the sticker sheet holds (4 across, 3 down).</summary>
    public const int Stickers = 12;
    public const int StickerColumns = 4;
    public const int StickerRows = 3;

    /// <summary>True when the activity is built on one AI drawing (a paid picture); false when the app makes it alone.</summary>
    public static bool NeedsPicture(ActivityKind kind) =>
        kind is ActivityKind.DotToDot or ActivityKind.SpotTheDifference or ActivityKind.HiddenThings or ActivityKind.ColourByNumber or ActivityKind.OtherHalf;

    /// <summary>True when the activity has an answer for the answers section at the back.</summary>
    public static bool HasAnswer(ActivityKind kind) =>
        kind is ActivityKind.Maze or ActivityKind.DotToDot or ActivityKind.SpotTheDifference or ActivityKind.WordSearch
            or ActivityKind.MatchPairs or ActivityKind.CountAndWrite or ActivityKind.WhatComesNext or ActivityKind.PictureSudoku
            or ActivityKind.MatchLetters or ActivityKind.NumberSudoku;

    /// <summary>The youngest age an activity suits.</summary>
    public static int MinAge(ActivityKind kind) => kind switch
    {
        ActivityKind.WordSearch => 6,
        ActivityKind.ColourByNumber or ActivityKind.PictureSudoku or ActivityKind.OtherHalf => 5,
        ActivityKind.DotToDot or ActivityKind.SpotTheDifference or ActivityKind.HiddenThings => 4,
        _ => 3,
    };

    /// <summary>The oldest age an activity is planned for in a mixed book (older children find it too easy).</summary>
    public static int MaxAge(ActivityKind kind) => kind switch
    {
        ActivityKind.Trace or ActivityKind.CountAndWrite or ActivityKind.WhatComesNext => 7,
        _ => 99,
    };

    /// <summary>Plain name for the owner.</summary>
    public static string Label(ActivityKind kind) => kind switch
    {
        ActivityKind.Maze => "Maze",
        ActivityKind.DotToDot => "Dot-to-dot",
        ActivityKind.SpotTheDifference => "Spot the difference",
        ActivityKind.WordSearch => "Word search",
        ActivityKind.MatchPairs => "Match the pairs",
        ActivityKind.CountAndWrite => "Count and write",
        ActivityKind.Trace => "Trace the lines",
        ActivityKind.WhatComesNext => "What comes next?",
        ActivityKind.HiddenThings => "Find the hidden things",
        ActivityKind.ColourByNumber => "Colour by number",
        ActivityKind.PictureSudoku => "Picture sudoku",
        ActivityKind.OtherHalf => "Draw the other half",
        ActivityKind.TraceLetter => "Trace the letter",
        ActivityKind.TraceNumber => "Trace the number",
        ActivityKind.TraceWords => "Trace the words",
        ActivityKind.MatchLetters => "Match the letters",
        ActivityKind.NumberSudoku => "Sudoku",
        ActivityKind.JournalPage => "Journal page",
        _ => kind.ToString(),
    };

    /// <summary>The activity named by <paramref name="text"/> (its enum name or its label), or null.</summary>
    public static ActivityKind? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var t = text.Trim();
        foreach (var kind in All)
        {
            if (string.Equals(kind.ToString(), t, StringComparison.OrdinalIgnoreCase) || string.Equals(Label(kind), t, StringComparison.OrdinalIgnoreCase))
            {
                return kind;
            }
        }

        return null;
    }

    /// <summary>The age used for sizes: the youngest age of the range, or 4 when it can't be read.</summary>
    public static int Age(string? ageRange) => HowToDraw.YoungestAge(ageRange) ?? 4;

    /// <summary>True when the activity suits the age range. Word search needs English letters.</summary>
    public static bool Suits(ActivityKind kind, string? ageRange, string? language = BookLanguages.English)
    {
        var age = Age(ageRange);
        if (kind == ActivityKind.WordSearch && !LatinLetters(language))
        {
            return false;
        }

        return age >= MinAge(kind) - 1 && age <= MaxAge(kind);
    }

    /// <summary>True for languages written in the English alphabet (word search and letter tracing need it).</summary>
    public static bool LatinLetters(string? language) =>
        string.IsNullOrWhiteSpace(language) || string.Equals(language.Trim(), BookLanguages.English, StringComparison.OrdinalIgnoreCase);

    /// <summary>The activity of each page of a book, in order. A one-activity book (<paramref name="only"/>) gets
    /// that activity on every page. A mixed book takes the activities switched on in Settings that suit the ages,
    /// keeps paid pages to <see cref="MaxPaidShare"/>, and never puts the same activity on two pages in a row.</summary>
    public static List<ActivityKind> Plan(int pages, string? ageRange, string? language, IReadOnlyCollection<ActivityKind> enabled, ActivityKind? only, int seed)
    {
        pages = Math.Max(1, pages);
        if (only is { } one)
        {
            return Enumerable.Repeat(one, pages).ToList();
        }

        var suitable = All.Where(k => enabled.Contains(k) && Suits(k, ageRange, language)).ToList();
        if (suitable.Count == 0)
        {
            suitable = [ActivityKind.Maze, ActivityKind.MatchPairs];
        }

        var free = suitable.Where(k => !NeedsPicture(k)).ToList();
        var paid = suitable.Where(NeedsPicture).ToList();
        if (free.Count == 0)
        {
            free = [ActivityKind.Maze];
        }

        var paidPages = paid.Count == 0 ? 0 : (int)Math.Floor(pages * MaxPaidShare);
        var random = new Random(seed);
        var bag = new List<ActivityKind>();
        for (var i = 0; i < paidPages; i++)
        {
            bag.Add(paid[i % paid.Count]);
        }

        for (var i = 0; bag.Count < pages; i++)
        {
            bag.Add(free[i % free.Count]);
        }

        // Spread them out: shuffle, then swap away any two the same side by side.
        var plan = bag.OrderBy(_ => random.Next()).ToList();
        for (var pass = 0; pass < 3; pass++)
        {
            for (var i = 1; i < plan.Count; i++)
            {
                if (plan[i] != plan[i - 1])
                {
                    continue;
                }

                var swap = Enumerable.Range(0, plan.Count).FirstOrDefault(j => j != i && plan[j] != plan[i]
                    && (j == 0 || plan[j - 1] != plan[i]) && (j == plan.Count - 1 || plan[j + 1] != plan[i])
                    && (i == plan.Count - 1 || plan[i + 1] != plan[j]) && plan[i - 1] != plan[j], -1);
                if (swap >= 0)
                {
                    (plan[i], plan[swap]) = (plan[swap], plan[i]);
                }
            }
        }

        return plan;
    }

    /// <summary>How many answers pages the answers section needs.</summary>
    public static int AnswerPages(int answers) => answers <= 0 ? 0 : (answers + AnswersPerPage - 1) / AnswersPerPage;

    /// <summary>How many answers pages a version's pages need: one answer for each drawn activity page that has one.</summary>
    public static int AnswerPages(IEnumerable<Page> pages) =>
        AnswerPages(pages.Count(p => p.ImageAssetId is not null && ActivitySpec.Parse(p.Text)?.AnswerAssetId is not null));

    // Sizes by age -----------------------------------------------------------------------------------------------

    /// <summary>Maze cells across and down.</summary>
    public static (int Columns, int Rows) MazeSize(int age) => age switch
    {
        <= 3 => (5, 6),
        4 => (7, 9),
        5 => (9, 11),
        6 => (11, 14),
        7 => (13, 17),
        _ => (15, 19),
    };

    /// <summary>How many dots a dot-to-dot has.</summary>
    public static int Dots(int age) => age switch
    {
        <= 4 => 15,
        5 => 25,
        6 => 35,
        _ => 50,
    };

    /// <summary>How many differences a spot-the-difference has.</summary>
    public static int Differences(int age) => age switch
    {
        <= 4 => 3,
        5 => 5,
        6 => 6,
        _ => 7,
    };

    /// <summary>The word search's letters across (and down), and how many words.</summary>
    public static (int Size, int Words) WordSearchSize(int age) => age switch
    {
        <= 6 => (8, 6),
        7 => (10, 8),
        _ => (12, 10),
    };

    /// <summary>Word search directions: across and down for young readers; diagonals from 8.</summary>
    public static bool Diagonals(int age) => age >= 8;

    /// <summary>Picture sudoku size: 4 × 4 until 6, then 6 × 6.</summary>
    public static int SudokuSize(int age) => age <= 6 ? 4 : 6;

    /// <summary>The most things of one kind in a counting page.</summary>
    public static int MaxCount(int age) => age <= 4 ? 5 : 10;

    /// <summary>How many colours a colour-by-number page uses.</summary>
    public static int Colours(int age) => age <= 5 ? 4 : 6;
}
