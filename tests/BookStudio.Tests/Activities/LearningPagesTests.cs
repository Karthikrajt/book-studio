using BookStudio.Core.Activities;
using BookStudio.Core.Books;
using BookStudio.Infrastructure.Activities;
using BookStudio.Infrastructure.Imaging;

namespace BookStudio.Tests.Activities;

/// <summary>The pages, words and letter shapes of learning books (Phase 55).</summary>
public sealed class LearningPagesTests
{
    private static List<string> Words(LearningParts parts = LearningParts.All, params string[] suggested) =>
        LearningRules.Words(parts, suggested, w => new ContentSafety().Check(w).Count == 0);

    [Theory]
    [InlineData(LearningParts.All, 100, 106)]
    [InlineData(LearningParts.Letters, 62, 68)]
    [InlineData(LearningParts.Numbers, 30, 36)]
    [InlineData(LearningParts.Words, 16, 24)]
    [InlineData(LearningParts.Letters | LearningParts.Numbers, 88, 94)]
    [InlineData(LearningParts.Letters | LearningParts.Words, 74, 80)]
    [InlineData(LearningParts.Numbers | LearningParts.Words, 42, 48)]
    public void Each_choice_of_parts_has_its_pages(LearningParts parts, int pages, int printed)
    {
        var plan = LearningRules.Plan(parts, Words(parts), 5);
        Assert.Equal(pages, plan.Count);
        Assert.Equal(pages, LearningRules.PageCount(parts));
        Assert.Equal(printed, LearningRules.PrintedPages(parts));
        Assert.InRange(printed, PrintSpec.MinPages, MadeBook.MaxPrintedPages);
        Assert.Equal(ActivityRules.AnswerPages(plan.Count(p => ActivityRules.HasAnswer(p.Spec.Kind))),
            ActivityRules.AnswerPages((parts.HasFlag(LearningParts.Letters) ? 6 : 0) + (parts.HasFlag(LearningParts.Numbers) ? 6 : 0)));
        Assert.Equal(parts, LearningRules.Parts(LearningRules.Text(parts)));
        Assert.Equal(LearningRules.Text(parts), MadeBook.Keep(LearningRules.Text(parts)));
    }

    [Fact]
    public void Every_letter_and_number_is_there_once_and_in_order()
    {
        var plan = LearningRules.Plan(LearningParts.All, Words(), 9);
        var letters = plan.Where(p => p.Spec.Kind == ActivityKind.TraceLetter).Select(p => p.Spec.Words[0]).ToList();
        Assert.Equal(LearningRules.Alphabet.SelectMany(c => new[] { c.ToString(), char.ToLowerInvariant(c).ToString() }), letters);
        Assert.Equal(Enumerable.Range(1, 20).Select(n => n.ToString()), plan.Where(p => p.Spec.Kind == ActivityKind.TraceNumber).Select(p => p.Spec.Words[0]));
        Assert.Equal(26, plan.Where(p => p.Spec.Kind == ActivityKind.MatchLetters).SelectMany(p => p.Spec.Words).Distinct().Count());
        Assert.Equal(Words(), plan.Where(p => p.Spec.Kind == ActivityKind.TraceWords).SelectMany(p => p.Spec.Words));
        Assert.Contains(plan, p => p.Name == "B is for Bee");
        Assert.Contains(plan, p => p.Name == "x is in fox");
    }

    [Fact]
    public void A_book_without_parts_is_refused() => Assert.Throws<ArgumentException>(() => LearningRules.Text(LearningParts.None));

    [Fact]
    public void Good_words_are_kept_and_bad_ones_replaced()
    {
        var words = Words(LearningParts.All, "Ant", "cat", "cow", "dragonfly", "e", "fox", "gun", "hen 2");
        Assert.Equal(["ant", "bee", "cow", "duck", "egg"], words.Take(5));
        // "fox" is needed for X, so F gets its own word back.
        Assert.Equal(["fish", "goat", "hat"], words.Skip(5).Take(3));
        Assert.Equal("fox", words[23]);
    }

    [Fact]
    public void There_are_always_36_different_words_that_fit()
    {
        var random = new Random(3);
        for (var run = 0; run < 300; run++)
        {
            var pool = LearningRules.OwnWords.Concat(["box", "tree", "", "bell", "Kiss", "café", "drum", "yo-yo"]).ToArray();
            var words = Words(LearningParts.All, Enumerable.Range(0, random.Next(40)).Select(_ => pool[random.Next(pool.Length)]).ToArray());
            Assert.Equal(LearningRules.AllWords, words.Distinct().Count());
            Assert.All(LearningRules.Alphabet.Select((c, i) => (c, i)), x => Assert.True(LearningRules.Fits(x.c, words[x.i])));
        }

        Assert.Equal(12, Words(LearningParts.Numbers, "tractor", "tractor").Distinct().Count());
    }

    [Fact]
    public void Every_letter_and_number_has_strokes_inside_its_box()
    {
        Assert.Equal(62, LetterStrokes.Characters.Count);
        foreach (var c in LetterStrokes.Characters)
        {
            var glyph = LetterStrokes.For(c);
            var points = glyph.Strokes.SelectMany(LetterStrokes.Points).ToList();
            Assert.All(points, p =>
            {
                Assert.InRange(p.X, -1, glyph.Width + 1);
                Assert.InRange(p.Y, -1, "gjpqy".Contains(c) ? LetterStrokes.Tail + 1 : LetterStrokes.Ground + 1);
            });
            // Letters stand on the ground line, and use the whole width they ask for.
            Assert.True(points.Max(p => p.Y) >= LetterStrokes.Ground - 1, $"{c} floats");
            Assert.True(glyph.Width <= 10 || points.Max(p => p.X) - points.Min(p => p.X) >= glyph.Width - 2, $"{c} is narrower than its box");
        }
    }

    private static List<GreyBitmap> Pictures(int count) => Enumerable.Range(0, count).Select(_ =>
    {
        var b = new GreyBitmap(60, 60);
        for (var i = 0; i < b.Pixels.Length; i++)
        {
            b.Pixels[i] = i % 60 is > 10 and < 50 && i / 60 is > 10 and < 50 && (i % 60 < 16 || i % 60 > 44 || i / 60 < 16 || i / 60 > 44) ? (byte)0 : (byte)255;
        }

        return b;
    }).ToList();

    private static BuiltActivity Build(ActivitySpec spec, int pictures = 36) =>
        ActivityMaker.Build(new ActivityInput(spec, "3-5", "English", Pictures(pictures), false, null, []));

    [Theory]
    [InlineData(ActivityKind.TraceLetter)]
    [InlineData(ActivityKind.TraceNumber)]
    [InlineData(ActivityKind.TraceWords)]
    [InlineData(ActivityKind.MatchLetters)]
    public void The_app_draws_each_kind_of_page(ActivityKind kind)
    {
        var page = LearningRules.Plan(LearningParts.All, Words(), 2).Last(p => p.Spec.Kind == kind);
        var built = Build(page.Spec);
        Assert.True(built.Works, built.Proof);
        Assert.Equal(ActivityRules.HasAnswer(kind), built.Answer is not null);
        var picture = GreyBitmap.FromImageBytes(built.Puzzle);
        Assert.Equal((ActivitySvg.Width, ActivitySvg.Height), (picture.Width, picture.Height));
        // Ink stays inside the page.
        var ink = picture.InkBounds()!.Value;
        Assert.True(ink.X > 5 && ink.Y > 5 && ink.X + ink.W < picture.Width - 5 && ink.Y + ink.H < picture.Height - 5, $"{ink}");
    }

    [Fact]
    public void A_page_that_cannot_be_right_says_so()
    {
        Assert.False(Build(new ActivitySpec { Kind = ActivityKind.TraceLetter, Words = ["B", "cat"], Pictures = [1] }).Works);
        Assert.False(Build(new ActivitySpec { Kind = ActivityKind.TraceLetter, Words = ["B", "bee"], Pictures = [40] }).Works);
        Assert.False(Build(new ActivitySpec { Kind = ActivityKind.TraceWords, Words = ["café"], Pictures = [1] }).Works);
        Assert.False(Build(new ActivitySpec { Kind = ActivityKind.TraceNumber, Words = ["21"], Pictures = [1] }).Works);
        Assert.False(Build(new ActivitySpec { Kind = ActivityKind.MatchLetters, Words = ["A", "A"], Pictures = [1, 2] }).Works);
    }
}
