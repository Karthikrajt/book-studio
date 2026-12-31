using BookStudio.Core.Activities;
using BookStudio.Infrastructure.Imaging;
using BookStudio.Infrastructure.Layout;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace BookStudio.Infrastructure.Activities;

/// <summary>What the app needs to make one activity page.</summary>
/// <param name="Stickers">The stickers cut from the book's sticker sheet, in sheet order.</param>
/// <param name="HeroStickers">True when the first two stickers are the brand's heroes (they lead the way in mazes).</param>
/// <param name="Source">The cleaned AI drawing a picture activity is built on; null for the others.</param>
/// <param name="ColourWords">The colour names for a colour-by-number key, in the book's language.</param>
public sealed record ActivityInput(
    ActivitySpec Spec,
    string AgeRange,
    string Language,
    IReadOnlyList<GreyBitmap> Stickers,
    bool HeroStickers,
    GreyBitmap? Source,
    IReadOnlyList<string> ColourWords);

/// <summary>A finished activity page: the puzzle picture, its answer picture (or null), whether the app proved it
/// works, and the seed it was made from (another seed is tried when a puzzle doesn't work).</summary>
public sealed record BuiltActivity(byte[] Puzzle, byte[]? Answer, bool Works, string Proof, int Seed);

/// <summary>Makes activity pages with no AI call: the puzzle from its seed and the stickers or AI drawing, the
/// app's proof that it works, and the puzzle and answer pictures (SVG drawn to PNG at 300 DPI).</summary>
public static partial class ActivityMaker
{
    /// <summary>App-made puzzles that fail their proof are made again from the next seed, up to this many times.</summary>
    private const int Tries = 12;

    public static BuiltActivity Build(ActivityInput input)
    {
        var seed = input.Spec.Seed;
        (string Puzzle, string? Answer, bool Works, string Proof) made = (Empty(), null, false, "");
        for (var attempt = 0; attempt < Tries; attempt++)
        {
            made = Make(input, seed);
            if (made.Works || ActivityRules.NeedsPicture(input.Spec.Kind))
            {
                break;
            }

            seed = ActivitySpec.NextSeed(seed);
        }

        return new BuiltActivity(Render(made.Puzzle), made.Answer is null ? null : Render(made.Answer), made.Works, made.Proof, seed);
    }

    private static (string Puzzle, string? Answer, bool Works, string Proof) Make(ActivityInput input, int seed)
    {
        var age = ActivityRules.Age(input.AgeRange);
        var all = input.Stickers.Count > 0 ? input.Stickers : [Blank()];
        var themeStart = input.HeroStickers && all.Count > 2 ? 2 : 0;
        var theme = all.Skip(themeStart).ToList();
        var random = new Random(seed);
        var kind = input.Spec.Kind;
        switch (kind)
        {
            case ActivityKind.Maze:
            {
                var (columns, rows) = ActivityRules.MazeSize(age);
                var maze = Maze.Make(columns, rows, seed);
                var start = input.HeroStickers && all.Count > 2 ? all[random.Next(2)] : theme[random.Next(theme.Count)];
                var finish = theme[random.Next(theme.Count)];
                var (puzzle, answer) = ActivitySvg.Maze(maze, start, finish);
                var works = maze.HasOnePath() && maze.Solve().Count > 0;
                return (puzzle, answer, works, works ? $"One path from start to finish through {columns} × {rows} squares." : "The maze has more than one path.");
            }

            case ActivityKind.WordSearch:
            {
                var (size, count) = ActivityRules.WordSearchSize(age);
                var ws = WordSearch.Make(input.Spec.Words, size, count, ActivityRules.Diagonals(age), seed);
                var (puzzle, answer) = ActivitySvg.WordSearch(ws);
                var works = ws.Works() && ws.Words.Count >= 3;
                return (puzzle, answer, works, works
                    ? $"All {ws.Words.Count} words are hidden, each exactly once."
                    : $"Only {ws.Words.Count} of the theme words fit; the page needs at least 3 short words.");
            }

            case ActivityKind.PictureSudoku:
            {
                var n = ActivityRules.SudokuSize(age);
                var sudoku = Sudoku.Make(n, seed);
                var picks = SmallPuzzles.PickStickers(n, theme.Count, seed).Select(i => theme[i]).ToList();
                var (puzzle, answer) = ActivitySvg.Sudoku(sudoku, picks);
                var works = sudoku.Works();
                return (puzzle, answer, works, works ? $"A {n} × {n} grid with exactly one answer." : "The grid has more than one answer.");
            }

            case ActivityKind.WhatComesNext:
            {
                var picks = SmallPuzzles.PickStickers(Math.Min(4, theme.Count), theme.Count, seed);
                var rows = SmallPuzzles.Patterns(age <= 4 ? 4 : 5, picks, age, seed);
                var (puzzle, answer) = ActivitySvg.Patterns(rows, theme);
                var works = rows.Count > 0 && rows.All(SmallPuzzles.PatternWorks);
                return (puzzle, answer, works, works ? $"{rows.Count} patterns, each with one clear next picture." : "A pattern could be read two ways.");
            }

            case ActivityKind.CountAndWrite:
            {
                var picks = SmallPuzzles.PickStickers(3, theme.Count, seed);
                var count = SmallPuzzles.Count(picks, age, seed);
                var (puzzle, answer) = ActivitySvg.Count(count, theme);
                var works = count.Works() && count.Groups.Select(g => g.Sticker).Distinct().Count() == count.Groups.Count;
                return (puzzle, answer, works, works ? $"{string.Join(", ", count.Groups.Select(g => g.Count))} things to count, none overlapping." : "Some pictures overlap or repeat.");
            }

            case ActivityKind.MatchPairs:
            {
                var pairs = age <= 4 ? 4 : 5;
                var picks = SmallPuzzles.PickStickers(pairs, theme.Count, seed);
                var match = SmallPuzzles.Match(picks, pairs, age, seed);
                var (puzzle, answer) = ActivitySvg.Match(match, theme);
                var works = match.Works();
                return (puzzle, answer, works, works ? $"{pairs} pairs, none straight across{(match.Shadows ? ", matched to their shadows" : "")}." : "The pairs repeat or sit straight across.");
            }

            case ActivityKind.Trace:
            {
                var words = ActivityRules.LatinLetters(input.Language) && age >= 4
                    ? input.Spec.Words.Select(w => w.Trim()).Where(w => w.Length is > 1 and <= 10).Take(2).ToList()
                    : [];
                var rows = SmallPuzzles.Trace(words.Count > 0 ? 4 : 5, Enumerable.Range(0, theme.Count).OrderBy(_ => random.Next()).ToList(), age, seed);
                return (ActivitySvg.Trace(rows, theme, words), null, true, $"{rows.Count} lines to trace{(words.Count > 0 ? $" and {words.Count} word(s)" : "")}.");
            }
        }

        if (kind is ActivityKind.TraceLetter or ActivityKind.TraceNumber or ActivityKind.TraceWords or ActivityKind.MatchLetters)
        {
            return MakeLearningPage(input, seed);
        }

        // Picture activities, built on the AI drawing.
        if (input.Source is not { } source)
        {
            return (Empty(), null, false, "The drawing for this page is missing.");
        }

        switch (kind)
        {
            case ActivityKind.DotToDot:
            {
                var dots = PicturePuzzles.DotToDot(source, ActivityRules.Dots(age));
                var (puzzle, answer) = ActivitySvg.DotToDot(dots, source);
                return (puzzle, answer, dots.Works, dots.Proof);
            }

            case ActivityKind.SpotTheDifference:
            {
                var differences = PicturePuzzles.Differences(source, ActivityRules.Differences(age), seed);
                var (puzzle, answer) = ActivitySvg.Differences(source, differences);
                return (puzzle, answer, differences.Works, differences.Proof);
            }

            case ActivityKind.ColourByNumber:
            {
                var numbers = PicturePuzzles.ColourByNumber(source, ActivityRules.Colours(age), seed);
                return (ActivitySvg.ColourByNumber(source, numbers, input.ColourWords), null, numbers.Works, numbers.Proof);
            }

            case ActivityKind.OtherHalf:
            {
                var half = PicturePuzzles.OtherHalf(source);
                return (ActivitySvg.OtherHalf(half), null, half.Works, half.Proof);
            }

            default:
            {
                var things = input.Spec.Words.Where(w => !string.IsNullOrWhiteSpace(w)).Take(6).ToList();
                return (ActivitySvg.HiddenThings(source, things), null, things.Count >= 3, things.Count >= 3
                    ? $"{things.Count} things to find; the picture check confirms they are in the scene."
                    : "The page needs at least 3 things to find.");
            }
        }
    }

    private static GreyBitmap Blank()
    {
        var b = new GreyBitmap(200, 200);
        b.DrawEllipse(100, 100, 80, 80, 8);
        return b;
    }

    private static string Empty() => $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{ActivitySvg.Width}\" height=\"{ActivitySvg.Height}\"></svg>";

    /// <summary>An SVG drawn to a PNG at 300 DPI, the size of the page's drawing area.</summary>
    public static byte[] Render(string svg)
    {
        ColouringBookLayout.EnsureFonts();
        var images = Document.Create(doc => doc.Page(page =>
        {
            page.Size(ActivitySvg.Width / 300f, ActivitySvg.Height / 300f, Unit.Inch);
            page.Margin(0);
            page.PageColor(QuestPDF.Helpers.Colors.White);
            page.Content().Svg(svg).FitArea();
        })).GenerateImages(new ImageGenerationSettings { RasterDpi = 300, ImageFormat = ImageFormat.Png });
        return images.First();
    }
}
