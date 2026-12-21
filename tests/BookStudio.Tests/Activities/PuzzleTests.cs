using BookStudio.Core.Activities;
using BookStudio.Infrastructure.Activities;
using BookStudio.Infrastructure.Imaging;

namespace BookStudio.Tests.Activities;

/// <summary>The app-made puzzles of activity books (Phase 21): every one can be solved, with exactly one answer,
/// and the same seed always makes the same puzzle.</summary>
public sealed class PuzzleTests
{
    [Fact]
    public void Every_maze_has_exactly_one_path()
    {
        for (var seed = 0; seed < 1000; seed++)
        {
            var (columns, rows) = ActivityRules.MazeSize(3 + seed % 6);
            var maze = Maze.Make(columns, rows, seed);
            Assert.True(maze.HasOnePath(), $"seed {seed}");
            var path = maze.Solve();
            Assert.Equal((0, 0), path[0]);
            Assert.Equal((columns - 1, rows - 1), path[^1]);
        }
    }

    [Fact]
    public void A_maze_with_a_loop_is_caught()
    {
        var maze = Maze.Make(5, 5, 1);
        var closed = Enumerable.Range(0, 4).SelectMany(x => Enumerable.Range(0, 5).Select(y => (x, y))).First(c => !maze.OpenRight[c.x, c.y]);
        maze.OpenRight[closed.x, closed.y] = true;
        Assert.False(maze.HasOnePath());
    }

    [Fact]
    public void The_same_seed_makes_the_same_maze()
    {
        var a = Maze.Make(9, 11, 42);
        var b = Maze.Make(9, 11, 42);
        Assert.Equal(a.OpenRight.Cast<bool>(), b.OpenRight.Cast<bool>());
        Assert.Equal(a.OpenDown.Cast<bool>(), b.OpenDown.Cast<bool>());
    }

    [Fact]
    public void Every_word_search_hides_each_word_exactly_once()
    {
        string[] words = ["Kite", "Sun", "Cloud", "Rain", "Boat", "Frog", "Leaf", "Puddle", "Umbrella", "Duck"];
        for (var seed = 0; seed < 1000; seed++)
        {
            var age = 6 + seed % 4;
            var (size, count) = ActivityRules.WordSearchSize(age);
            var ws = WordSearch.Make(words, size, count, ActivityRules.Diagonals(age), seed);
            Assert.True(ws.Works(), $"seed {seed}");
            Assert.True(ws.Words.Count >= Math.Min(count, 6), $"seed {seed}: {ws.Words.Count} words");
            Assert.All(ws.Words, w => Assert.Equal(1, ws.Count(w.Word)));
        }
    }

    [Fact]
    public void Word_search_words_are_capital_english_letters_only()
    {
        Assert.Equal("ICECREAM", WordSearch.Clean("Ice-cream!"));
        var ws = WordSearch.Make(["Ice-cream", "a", "Supercalifragilistic"], 8, 6, false, 1);
        Assert.Equal(["ICECREAM"], ws.Words.Select(w => w.Word));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    public void Every_picture_sudoku_has_one_answer(int size)
    {
        for (var seed = 0; seed < (size == 4 ? 1000 : 200); seed++)
        {
            var sudoku = Sudoku.Make(size, seed);
            Assert.True(sudoku.Works(), $"seed {seed}");
            Assert.Contains(0, sudoku.Puzzle.Cast<int>());
        }
    }

    [Fact]
    public void Every_pattern_has_one_clear_next_picture()
    {
        for (var seed = 0; seed < 1000; seed++)
        {
            var rows = SmallPuzzles.Patterns(5, [0, 1, 2, 3], 3 + seed % 6, seed);
            Assert.NotEmpty(rows);
            Assert.All(rows, r => Assert.True(SmallPuzzles.PatternWorks(r), $"seed {seed}: {string.Join(",", r.Shown)} → {r.Answer}"));
        }
    }

    [Fact]
    public void A_wrong_pattern_answer_is_caught()
    {
        Assert.False(SmallPuzzles.PatternWorks(new PatternRow([0, 1, 0, 1, 0], 0)));
        Assert.True(SmallPuzzles.PatternWorks(new PatternRow([0, 1, 0, 1, 0], 1)));
    }

    [Fact]
    public void Counting_pages_never_overlap_and_match_their_counts()
    {
        for (var seed = 0; seed < 1000; seed++)
        {
            var age = 3 + seed % 6;
            var puzzle = SmallPuzzles.Count([0, 1, 2], age, seed);
            Assert.True(puzzle.Works(), $"seed {seed}");
            Assert.All(puzzle.Groups, g => Assert.InRange(g.Count, 1, ActivityRules.MaxCount(age)));
        }
    }

    [Fact]
    public void Matching_pairs_are_never_straight_across()
    {
        for (var seed = 0; seed < 1000; seed++)
        {
            var match = SmallPuzzles.Match([3, 5, 7, 9, 11], 5, 6, seed);
            Assert.True(match.Works(), $"seed {seed}");
        }
    }

    [Fact]
    public void A_mixed_plan_keeps_paid_pages_down_and_never_repeats_side_by_side()
    {
        for (var seed = 0; seed < 200; seed++)
        {
            var plan = ActivityRules.Plan(30, "4-6", "English", ActivityRules.All.ToList(), null, seed);
            Assert.Equal(30, plan.Count);
            Assert.True(plan.Count(ActivityRules.NeedsPicture) <= 30 * ActivityRules.MaxPaidShare);
            Assert.DoesNotContain(ActivityKind.WordSearch, plan); // ages 4-6 don't read well enough yet
            for (var i = 1; i < plan.Count; i++)
            {
                Assert.NotEqual(plan[i - 1], plan[i]);
            }
        }
    }

    [Fact]
    public void A_one_activity_book_has_that_activity_on_every_page()
    {
        var plan = ActivityRules.Plan(24, "4-6", "English", ActivityRules.All.ToList(), ActivityKind.Maze, 1);
        Assert.All(plan, k => Assert.Equal(ActivityKind.Maze, k));
    }

    [Fact]
    public void Word_search_is_left_out_of_books_in_other_letters()
    {
        Assert.True(ActivityRules.Suits(ActivityKind.WordSearch, "6-9", "English"));
        Assert.False(ActivityRules.Suits(ActivityKind.WordSearch, "6-9", "Tamil"));
        var plan = ActivityRules.Plan(30, "6-9", "Tamil", ActivityRules.All.ToList(), null, 3);
        Assert.DoesNotContain(ActivityKind.WordSearch, plan);
    }

    [Fact]
    public void Switched_off_activities_are_not_planned()
    {
        var plan = ActivityRules.Plan(30, "5-8", "English", [ActivityKind.Maze, ActivityKind.DotToDot, ActivityKind.CountAndWrite], null, 9);
        Assert.All(plan, k => Assert.Contains(k, new[] { ActivityKind.Maze, ActivityKind.DotToDot, ActivityKind.CountAndWrite }));
    }

    [Fact]
    public void The_spec_survives_the_page_text()
    {
        var spec = new ActivitySpec { Kind = ActivityKind.SpotTheDifference, Seed = 7, Words = ["kite"], SourceAssetId = Guid.NewGuid(), Works = true, Proof = "ok" };
        var back = ActivitySpec.Parse(spec.ToJson());
        Assert.Equal(spec.Kind, back!.Kind);
        Assert.Equal(spec.SourceAssetId, back.SourceAssetId);
        Assert.Equal(["kite"], back.Words);
        Assert.Null(ActivitySpec.Parse("Once upon a time"));
        Assert.Equal(3, ActivityRules.AnswerPages(13));
        Assert.Equal(0, ActivityRules.AnswerPages(0));
    }

    // ---- Picture puzzles on synthetic drawings ----

    /// <summary>A friendly test drawing: a big round body with eyes, a mouth, and three separate stars around it.</summary>
    internal static GreyBitmap Drawing(bool symmetric = false)
    {
        var b = new GreyBitmap(1050, 1425);
        b.DrawEllipse(525, 700, 330, 300, 12);
        b.FillEllipse(420, 620, 30, 30);
        b.FillEllipse(630, 620, 30, 30);
        b.DrawEllipse(525, 800, 90, 40, 10);
        b.DrawEllipse(380, 900, 60, 50, 10);
        b.DrawEllipse(670, 900, 60, 50, 10);
        if (!symmetric)
        {
            foreach (var (x, y) in new[] { (150f, 200f), (900f, 230f), (160f, 1250f), (880f, 1260f), (525f, 160f) })
            {
                b.DrawEllipse(x, y, 45, 45, 9);
            }
        }

        return b;
    }

    [Fact]
    public void Dot_to_dot_dots_follow_the_outline_without_crossing()
    {
        var picture = Drawing(symmetric: true);
        var puzzle = PicturePuzzles.DotToDot(picture, 25);
        Assert.True(puzzle.Works, puzzle.Proof);
        Assert.Equal(25, puzzle.Dots.Count);
        // Dots sit on the body's outline (radius about 330 × 300 around the centre).
        Assert.All(puzzle.Dots, d =>
        {
            var r = Math.Sqrt(Math.Pow((d.X - 525) / 336.0, 2) + Math.Pow((d.Y - 700) / 306.0, 2));
            Assert.InRange(r, 0.95, 1.05);
        });
        // The first dot is the top of the shape.
        Assert.True(puzzle.Dots[0].Y < 410);
        // The eyes are kept as inside details.
        Assert.True(puzzle.Details[420, 620] < 128);
    }

    [Fact]
    public void Spot_the_difference_changes_whole_small_parts_far_apart()
    {
        var picture = Drawing();
        var puzzle = PicturePuzzles.Differences(picture, 5, 3);
        Assert.True(puzzle.Works, puzzle.Proof);
        Assert.Equal(5, puzzle.Changes.Count);
        var changed = picture.Pixels.Zip(puzzle.Changed.Pixels).Count(p => p.First != p.Second);
        Assert.True(changed > 0);
        foreach (var a in puzzle.Changes)
        {
            foreach (var b in puzzle.Changes.Where(c => c != a))
            {
                Assert.True(Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2)) >= picture.Width * 0.12);
            }
        }
    }

    [Fact]
    public void Spot_the_difference_says_so_when_there_are_too_few_small_parts()
    {
        var plain = new GreyBitmap(800, 1000);
        plain.DrawEllipse(400, 500, 300, 300, 10);
        var puzzle = PicturePuzzles.Differences(plain, 5, 1);
        Assert.False(puzzle.Works);
    }

    [Fact]
    public void Colour_by_number_numbers_the_closed_areas()
    {
        var puzzle = PicturePuzzles.ColourByNumber(Drawing(), 4, 2);
        Assert.True(puzzle.Works, puzzle.Proof);
        Assert.All(puzzle.Numbers, n => Assert.InRange(n.Number, 1, 4));
    }

    [Fact]
    public void Other_half_needs_a_symmetric_drawing()
    {
        var good = PicturePuzzles.OtherHalf(Drawing(symmetric: true));
        Assert.True(good.Works, good.Proof);
        Assert.True(good.Half[700, 700] > 128 && good.Half[874, 700] > 128); // the right side is gone

        var lopsided = new GreyBitmap(1000, 1000);
        lopsided.DrawEllipse(300, 500, 200, 300, 10);
        lopsided.DrawLine(300, 200, 900, 900, 10);
        Assert.False(PicturePuzzles.OtherHalf(lopsided).Works);
    }

    [Fact]
    public void Stickers_are_cut_from_a_four_by_three_sheet_and_trimmed()
    {
        var sheet = new GreyBitmap(1200, 900);
        for (var i = 0; i < 12; i++)
        {
            sheet.DrawEllipse(150 + i % 4 * 300, 150 + i / 4 * 300, 40 + i * 5, 40 + i * 5, 6);
        }

        var stickers = StickerSheet.Cut(sheet);
        Assert.Equal(12, stickers.Count);
        Assert.True(stickers[11].Width > stickers[0].Width);
        Assert.All(stickers, s => Assert.Equal(s.Width, s.Height));
        var shadow = StickerSheet.Shadow(stickers[0]);
        Assert.True(shadow[shadow.Width / 2, shadow.Height / 2] < 128);
    }

    [Theory]
    [InlineData(ActivityKind.Maze)]
    [InlineData(ActivityKind.WordSearch)]
    [InlineData(ActivityKind.PictureSudoku)]
    [InlineData(ActivityKind.WhatComesNext)]
    [InlineData(ActivityKind.CountAndWrite)]
    [InlineData(ActivityKind.MatchPairs)]
    [InlineData(ActivityKind.Trace)]
    [InlineData(ActivityKind.DotToDot)]
    [InlineData(ActivityKind.SpotTheDifference)]
    [InlineData(ActivityKind.HiddenThings)]
    [InlineData(ActivityKind.ColourByNumber)]
    [InlineData(ActivityKind.OtherHalf)]
    public void Every_activity_is_drawn_as_a_page_picture(ActivityKind kind)
    {
        var stickers = Enumerable.Range(0, 12).Select(i =>
        {
            var s = new GreyBitmap(200, 200);
            s.DrawEllipse(100, 100, 40 + i * 4, 70 - i * 2, 8);
            return s;
        }).ToList();
        var spec = new ActivitySpec { Kind = kind, Seed = 5, Words = ["kite", "sun", "rain", "boat", "frog", "duck"] };
        var source = ActivityRules.NeedsPicture(kind) ? Drawing(symmetric: kind is ActivityKind.DotToDot or ActivityKind.OtherHalf) : null;
        var built = ActivityMaker.Build(new ActivityInput(spec, "6-8", "English", stickers, true, source, ["red", "yellow", "blue", "green", "orange", "purple"]));
        Assert.True(built.Works, built.Proof);
        var page = GreyBitmap.FromImageBytes(built.Puzzle);
        Assert.Equal(ActivitySvg.Width, page.Width);
        Assert.Equal(ActivitySvg.Height, page.Height);
        Assert.True(page.InkShare() > 0.002, "the page has something on it");
        Assert.Equal(ActivityRules.HasAnswer(kind), built.Answer is not null);
        if (Environment.GetEnvironmentVariable("ACTIVITY_PREVIEW") is { Length: > 0 } folder)
        {
            File.WriteAllBytes(Path.Combine(folder, $"{kind}.png"), built.Puzzle);
            if (built.Answer is not null)
            {
                File.WriteAllBytes(Path.Combine(folder, $"{kind}-answer.png"), built.Answer);
            }
        }
    }
}
