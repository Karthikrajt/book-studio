using System.Globalization;

namespace BookStudio.Core.Stories;

/// <summary>How the eight parts of a story review become one score and one result (Phase 23). Settings data.</summary>
public sealed record ReviewScoring
{
    /// <summary>The parts, as named to the AI and shown to the owner.</summary>
    public static readonly IReadOnlyList<string> Parts =
    [
        "Story coherence", "Creativity", "Age appropriateness", "Character development",
        "Emotional engagement", "Page continuity", "Dialogue and vocabulary", "Ending quality",
    ];

    /// <summary>The share of each part, in the order of <see cref="Parts"/>. They total 100.</summary>
    public List<int> Weights { get; set; } = [20, 15, 15, 15, 10, 10, 10, 5];

    /// <summary>From this score a story passes without a warning.</summary>
    public int PassFrom { get; set; } = 75;

    /// <summary>Below this score a story fails.</summary>
    public int FailBelow { get; set; } = 50;

    /// <summary>The part with this name, ignoring capitals, or null.</summary>
    public static string? PartNamed(string? name) => Parts.FirstOrDefault(p => string.Equals(p, name?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>The weighted score, 0 to 100, or null when the review did not run.</summary>
    public int? Score(StoryReview? review)
    {
        if (review is null || review.Scores.Count == 0)
        {
            return null;
        }

        var total = Parts.Select((part, i) => Weights[i] * (review.Scores.FirstOrDefault(s => s.Part == part)?.Score ?? 0)).Sum();
        return (int)Math.Round(total / 100m, MidpointRounding.AwayFromZero);
    }

    /// <summary>The report of one story. The first matching rule wins: a safety or missing-words failure is never hidden
    /// by a high score, and a check that did not run is never a pass.</summary>
    /// <param name="review">The stored review, or null when the story was never checked.</param>
    /// <param name="pages">The story's words now.</param>
    /// <param name="unsafeWords">The app's own word list found something.</param>
    public StoryReport Report(StoryReview? review, IReadOnlyList<PageText> pages, IReadOnlyList<StoryFinding> findings, bool unsafeWords = false)
    {
        var outOfDate = review is not null && (review.PicturesChanged || review.Words != StoryReview.Fingerprint(pages));
        var score = Score(review);
        var safetyFailed = unsafeWords || review?.Safe == false;
        var factsFailed = !outOfDate && review is { FactsOk: false, FactsByOwner: false };
        var result = safetyFailed || factsFailed || findings.Any(f => f.Name is StoryChecks.MissingWords or StoryChecks.PageOrder) || (!outOfDate && score < FailBelow) ? StoryResult.Failed
            : outOfDate || review is not { Complete: true } ? StoryResult.ManualReview
            : score < PassFrom || review.Spelling.Count > 0 || review.SafetyNotes.Count > 0 || findings.Any(f => f.Warning) ? StoryResult.PassedWithWarnings
            : StoryResult.Passed;
        return new StoryReport(review, result, score, outOfDate, safetyFailed);
    }

    /// <summary>Reads the Settings box: one part per line, "Name | share". A part left out gets 0.</summary>
    public static List<int> ParseWeights(string? text)
    {
        var lines = (text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(l => l.Split('|', 2, StringSplitOptions.TrimEntries)).Where(l => l.Length == 2).ToList();
        return Parts.Select(part => lines.LastOrDefault(l => PartNamed(l[0]) == part) is { } line
            && int.TryParse(line[1].TrimEnd('%', ' '), NumberStyles.None, CultureInfo.InvariantCulture, out var share) ? share : 0).ToList();
    }

    public string FormatWeights() => string.Join("\n", Parts.Select((p, i) => $"{p} | {Weights.ElementAtOrDefault(i).ToString(CultureInfo.InvariantCulture)}"));

    /// <summary>What is wrong, in plain words, or null.</summary>
    public string? Problem() =>
        Weights is null || Weights.Count != Parts.Count || Weights.Any(w => w is < 0 or > 100) || Weights.Sum() != 100
            ? $"The shares of the story score must add up to 100 (now {Weights?.Sum() ?? 0})."
            : FailBelow < 0 || PassFrom > 100 || FailBelow >= PassFrom ? "The story score needs a fail limit below the pass limit, both from 0 to 100." : null;
}

/// <summary>A story's review with its result, for showing.</summary>
/// <param name="OutOfDate">The words or a picture description changed after the review.</param>
/// <param name="SafetyFailed">The story can't be approved until this is put right.</param>
public sealed record StoryReport(StoryReview? Review, StoryResult Result, int? Score, bool OutOfDate, bool SafetyFailed)
{
    /// <summary>The owner may ask for a (paid) check: only when there is no full, up-to-date one.</summary>
    public bool CanCheck => OutOfDate || Review is not { Complete: true };
}
