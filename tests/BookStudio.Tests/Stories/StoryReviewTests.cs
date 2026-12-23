using System.Text.Json;
using BookStudio.Core.Books;
using BookStudio.Core.Comics;
using BookStudio.Core.Stories;

namespace BookStudio.Tests.Stories;

/// <summary>Phase 23, PR 4: the score, the four results and reading the AI's answers.</summary>
public sealed class StoryReviewTests
{
    private static readonly IReadOnlyList<PageText> Pages = [new(1, "Mira finds a kite."), new(2, "She gives it back.")];

    private static StoryReview Review(int score = 80, bool? safe = true, params string[] spelling) => new()
    {
        Words = StoryReview.Fingerprint(Pages),
        Safe = safe,
        Spelling = [.. spelling],
        Scores = [.. ReviewScoring.Parts.Select(p => new StoryScore(p, score, "Because."))],
    };

    [Theory]
    [InlineData(100, true, StoryResult.Passed)]
    [InlineData(75, true, StoryResult.Passed)]
    [InlineData(74, true, StoryResult.PassedWithWarnings)]
    [InlineData(50, true, StoryResult.PassedWithWarnings)]
    [InlineData(49, true, StoryResult.Failed)]
    [InlineData(100, false, StoryResult.Failed)]
    public void The_result_follows_safety_first_and_then_the_score(int score, bool safe, StoryResult expected)
    {
        var report = new ReviewScoring().Report(Review(score, safe), Pages, []);
        Assert.Equal((expected, score, !safe), (report.Result, report.Score, report.SafetyFailed));
    }

    [Fact]
    public void A_high_score_never_hides_missing_words_or_the_apps_own_safety_check()
    {
        var scoring = new ReviewScoring();
        Assert.Equal(StoryResult.Failed, scoring.Report(Review(100), Pages, [new(StoryChecks.MissingWords, "", 2)]).Result);
        var held = scoring.Report(Review(100), Pages, [], unsafeWords: true);
        Assert.True(held.SafetyFailed);
        Assert.Equal(StoryResult.Failed, held.Result);
    }

    [Fact]
    public void Warnings_and_spelling_are_advice_and_a_plain_fact_is_not_a_warning()
    {
        var scoring = new ReviewScoring();
        Assert.Equal(StoryResult.PassedWithWarnings, scoring.Report(Review(90, true, "kyte"), Pages, []).Result);
        Assert.Equal(StoryResult.PassedWithWarnings, scoring.Report(Review(90), Pages, [new(StoryChecks.LongSentences, "", 1)]).Result);
        Assert.Equal(StoryResult.Passed, scoring.Report(Review(90), Pages, [new(StoryChecks.ReadingLevel, "", Warning: false)]).Result);
    }

    [Fact]
    public void A_check_that_did_not_run_or_read_other_words_needs_the_owner()
    {
        var scoring = new ReviewScoring();
        Assert.Equal((StoryResult.ManualReview, true), (scoring.Report(null, Pages, []).Result, scoring.Report(null, Pages, []).CanCheck));
        Assert.Equal(StoryResult.ManualReview, scoring.Report(Review(90, safe: null), Pages, []).Result);
        Assert.Equal(StoryResult.ManualReview, scoring.Report(Review() with { Scores = [] }, Pages, []).Result);

        PageText[] edited = [Pages[0], new(2, "She keeps it.")];
        var old = scoring.Report(Review(100), edited, []);
        Assert.Equal((StoryResult.ManualReview, true, true), (old.Result, old.OutOfDate, old.CanCheck));
        // New words don't clear a safety failure: only a new check does.
        Assert.True(scoring.Report(Review(100, safe: false), edited, []).SafetyFailed);
        Assert.False(scoring.Report(Review(), Pages, []).CanCheck);
    }

    [Fact]
    public void The_shares_weigh_the_parts_and_must_add_up_to_100()
    {
        var review = Review(0) with { Scores = [.. ReviewScoring.Parts.Select(p => new StoryScore(p, p == "Story coherence" ? 100 : 0, "r"))] };
        var scoring = new ReviewScoring();
        Assert.Equal(20, scoring.Score(review));
        Assert.Null(scoring.Problem());
        Assert.Equal(scoring.Weights, ReviewScoring.ParseWeights(scoring.FormatWeights()));

        scoring.Weights = ReviewScoring.ParseWeights("story coherence | 100%");
        Assert.Null(scoring.Problem());
        Assert.Equal(100, scoring.Score(review));
        scoring.Weights = ReviewScoring.ParseWeights("Story coherence | 90");
        Assert.Contains("now 90", scoring.Problem());
        Assert.NotNull(new ReviewScoring { FailBelow = 80 }.Problem());
    }

    [Fact]
    public void An_answer_needs_all_eight_parts_with_a_score_and_a_reason()
    {
        static string Answer(Func<string, int, object?> part) => JsonSerializer.Serialize(new { scores = ReviewScoring.Parts.Select(part).Where(p => p is not null) });
        Assert.Empty(StoryReview.ScoreProblems(Answer((p, _) => new { part = p.ToLowerInvariant(), score = 70, reason = "r" })));
        Assert.Contains("the part \"Creativity\" is missing", StoryReview.ScoreProblems(Answer((p, _) => p == "Creativity" ? null : new { part = p, score = 70, reason = "r" })));
        Assert.Equal(8, StoryReview.ScoreProblems(Answer((p, _) => new { part = p, score = 101, reason = "r" })).Count);
        Assert.Equal(8, StoryReview.ScoreProblems(Answer((p, _) => new { part = p, score = 7, reason = " " })).Count);
        Assert.Equal(["the answer is not JSON"], StoryReview.ScoreProblems("oops"));
        Assert.Equal(8, StoryReview.ScoreProblems("[]").Count);

        var scores = StoryReview.ReadScores(Answer((p, _) => new { part = p, score = 70, reason = "r", pages = new[] { 2, 9, 2 } }), [1, 2]);
        Assert.Equal([2], scores[0].Pages!);
    }

    [Fact]
    public void Stored_reviews_are_read_back_and_broken_ones_count_as_none()
    {
        var stored = StoryReviews.Parse(new StoryReviews([]).With(Review() with { StoryNumber = 2 }).With(Review(60) with { StoryNumber = 2 }).ToJson());
        Assert.Equal(60, Assert.Single(stored.Reviews).Scores[0].Score);
        Assert.Null(stored.For(1));
        Assert.Empty(StoryReviews.Parse("oops").Reviews);
        Assert.Empty(StoryReviews.Parse("{}").Reviews);
        Assert.Empty(StoryReviews.Parse(null).Reviews);
    }

    [Fact]
    public void Only_a_comics_captions_and_bubbles_can_be_rewritten()
    {
        var spec = new ComicPageSpec
        {
            Panels =
            [
                new() { Scene = "A tree", Narration = "One day", Bubbles = [new() { Speaker = "Mira", Words = "Look!" }], Sound = "WHOOSH" },
                new() { Scene = "A kite", Bubbles = [new() { Speaker = "Kite", Words = "Hello!" }] },
            ],
        };
        var page = new Page { Number = 3, Text = spec.ToJson() };
        Assert.Equal(["One day", "Look!", "Hello!"], StoryWords.Lines(page));
        Assert.Contains("(panel 1, Mira says) Look!", StoryWords.Describe(page));
        Assert.NotNull(StoryWords.Problem(page, ["One", "Two"]));
        Assert.Null(StoryWords.Problem(page, ["A", "B", "C"]));

        var after = ComicPageSpec.Parse(StoryWords.Replace(page, ["A", "B", "C"]))!;
        Assert.Equal(["A", "B", "C"], StoryWords.Lines(new Page { Text = after.ToJson() }));
        Assert.Equal(["A tree", "A kite"], after.Panels.Select(p => p.Scene));
        Assert.Equal(("WHOOSH", "Mira"), (after.Panels[0].Sound, after.Panels[0].Bubbles[0].Speaker));
    }

    [Fact]
    public void A_collection_page_is_rewritten_paragraph_by_paragraph()
    {
        var page = new Page { Number = 1, StoryNumber = 1, Text = "One.\n\nTwo." };
        Assert.Equal(["One.", "Two."], StoryWords.Lines(page));
        Assert.Null(StoryWords.Problem(page, ["A.", "B.", "C."]));
        Assert.NotNull(StoryWords.Problem(page, ["A.", " "]));
        Assert.Equal("A.\n\nB.", StoryWords.Replace(page, ["A.", "B."]));
    }
}
