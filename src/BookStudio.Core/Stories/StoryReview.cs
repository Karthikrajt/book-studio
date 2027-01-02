using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace BookStudio.Core.Stories;

/// <summary>The outcome of checking a story.</summary>
public enum StoryResult
{
    Passed,
    PassedWithWarnings,
    ManualReview,
    Failed,
}

/// <summary>One of the eight parts of the AI's review.</summary>
/// <param name="Score">0 to 100.</param>
/// <param name="Reason">Why it got this score.</param>
/// <param name="Issue">What is weak, or empty.</param>
/// <param name="Suggestion">How to improve it, or empty.</param>
/// <param name="Pages">The weak pages, or none.</param>
public sealed record StoryScore(string Part, int Score, string Reason, string Issue = "", string Suggestion = "", IReadOnlyList<int>? Pages = null);

/// <summary>Something a history story says about the past that its ticked facts don't.</summary>
public sealed record FactProblem(int? Page, string Text);

/// <summary>The AI's safety check and review of one story (Phase 23), kept with the version as JSON. It describes the
/// words it read (<see cref="Words"/>), so an edit makes it out of date.</summary>
public sealed record StoryReview
{
    /// <summary>The note on a book while a story is checked. Nothing about the story can be decided meanwhile.</summary>
    public const string CheckingNote = "Checking the story";

    /// <summary>The story it is about, in a story collection. Null for a book with one story.</summary>
    public int? StoryNumber { get; init; }

    /// <summary>A fingerprint of the words that were read.</summary>
    public string Words { get; init; } = "";

    /// <summary>The safety check's answer, or null when it did not run.</summary>
    public bool? Safe { get; init; }

    public List<string> SafetyIssues { get; init; } = [];

    /// <summary>The pages the safety check named.</summary>
    public List<int> UnsafePages { get; init; } = [];

    /// <summary>Mild moments, such as an unkind stepmother, that the owner may want to read again: a warning, never a safety
    /// failure.</summary>
    public List<string> SafetyNotes { get; init; } = [];

    /// <summary>Likely spelling mistakes: a warning, never a safety failure.</summary>
    public List<string> Spelling { get; init; } = [];

    /// <summary>In a history story: whether its words say only what the ticked facts say. Null when it was not checked, or
    /// is no history story.</summary>
    public bool? FactsOk { get; init; }

    public List<FactProblem> FactProblems { get; init; } = [];

    /// <summary>A fingerprint of the words the fact check read, or that the owner checked.</summary>
    public string? FactsWords { get; init; }

    /// <summary>The owner said they checked these words against the facts themselves.</summary>
    public bool FactsByOwner { get; init; }

    /// <summary>True when these words passed the fact check, or the owner checked them.</summary>
    public bool FactsHold(IEnumerable<PageText> pages) => (FactsOk == true || FactsByOwner) && FactsWords == Fingerprint(pages);

    /// <summary>The eight parts, or none when the review did not run.</summary>
    public List<StoryScore> Scores { get; init; } = [];

    /// <summary>Why a part of the check did not run, in plain words.</summary>
    public string? NotDone { get; init; }

    /// <summary>The owner changed a picture description after this check, so the check is out of date.</summary>
    public bool PicturesChanged { get; init; }

    /// <summary>The pages the app improved by itself after the first check.</summary>
    public List<int> ImprovedPages { get; init; } = [];

    public DateTimeOffset At { get; init; }

    public bool Complete => Safe is not null && Scores.Count > 0;

    /// <summary>A fingerprint of a story's words, in page order.</summary>
    public static string Fingerprint(IEnumerable<PageText> pages) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\f', pages.Select(p => p.Text)))))[..32];

    /// <summary>Reads the review prompt's answer. Pages the story doesn't have are left out.</summary>
    public static List<StoryScore> ReadScores(string json, IReadOnlyCollection<int> pages) =>
        Entries(json).Select(e => new StoryScore(
            ReviewScoring.PartNamed(Text(e["part"], 40))!,
            Number(e["score"]) ?? 0,
            Text(e["reason"]),
            Text(e["issue"]),
            Text(e["suggestion"]),
            Pages(e["pages"], pages))).ToList();

    /// <summary>What is wrong with a review answer, in plain words. Empty when all eight parts are there.</summary>
    public static IReadOnlyList<string> ScoreProblems(string json)
    {
        List<JsonObject> entries;
        try
        {
            entries = Entries(json);
        }
        catch (JsonException)
        {
            return ["the answer is not JSON"];
        }

        var problems = new List<string>();
        foreach (var part in ReviewScoring.Parts)
        {
            var found = entries.Where(e => ReviewScoring.PartNamed(Text(e["part"], 40)) == part).ToList();
            if (found.Count != 1)
            {
                problems.Add(found.Count == 0 ? $"the part \"{part}\" is missing" : $"the part \"{part}\" is there {found.Count} times");
            }
            else if (Number(found[0]["score"]) is not (>= 0 and <= 100))
            {
                problems.Add($"the score of \"{part}\" must be a whole number from 0 to 100");
            }
            else if (Text(found[0]["reason"]).Length == 0)
            {
                problems.Add($"\"{part}\" has no reason");
            }
        }

        if (entries.Count > ReviewScoring.Parts.Count && problems.Count == 0)
        {
            problems.Add("there are parts that were not asked for");
        }

        return problems;
    }

    /// <summary>The review with the safety check's answer in it.</summary>
    public StoryReview WithSafety(string json, IReadOnlyCollection<int> pages)
    {
        var node = JsonNode.Parse(json) as JsonObject ?? [];
        return this with
        {
            Safe = node["safe"] is JsonValue v && v.TryGetValue<bool>(out var safe) && safe,
            SafetyIssues = Lines(node["issues"]),
            UnsafePages = Pages(node["pages"], pages),
            SafetyNotes = Lines(node["notes"]),
            Spelling = Lines(node["spelling"]),
        };
    }

    /// <summary>The review with the fact check's answer in it. The check passes only when it says so and names no problem.</summary>
    /// <param name="found">Problems the app found itself.</param>
    public StoryReview WithFacts(string json, IReadOnlyList<PageText> pages, IEnumerable<FactProblem>? found = null)
    {
        var node = JsonNode.Parse(json) as JsonObject ?? [];
        var known = pages.Select(p => p.Number).ToList();
        List<FactProblem> problems = [.. found ?? [], .. (node["problems"] as JsonArray ?? []).OfType<JsonObject>()
            .Select(o => new FactProblem(Number(o["page"]) is { } n && known.Contains(n) ? n : null, Text(o["problem"])))
            .Where(p => p.Text.Length > 0).Take(12)];
        return this with
        {
            FactsOk = problems.Count == 0 && node["passed"] is JsonValue v && v.TryGetValue<bool>(out var passed) && passed,
            FactProblems = problems,
            FactsWords = Fingerprint(pages),
            FactsByOwner = false,
        };
    }

    private static List<JsonObject> Entries(string json) => ((JsonNode.Parse(json) as JsonObject)?["scores"] as JsonArray ?? []).OfType<JsonObject>().ToList();

    private static int? Number(JsonNode? node) =>
        node is JsonValue v && v.GetValueKind() == JsonValueKind.Number && decimal.TryParse(v.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && n == decimal.Floor(n) && Math.Abs(n) < 100000
            ? (int)n
            : null;

    private static List<int> Pages(JsonNode? node, IReadOnlyCollection<int> known) =>
        (node as JsonArray ?? []).Select(Number).OfType<int>().Where(known.Contains).Distinct().Order().ToList();

    private static List<string> Lines(JsonNode? node) => (node as JsonArray ?? []).Select(n => Text(n)).Where(t => t.Length > 0).Take(12).ToList();

    private static string Text(JsonNode? node, int max = 400)
    {
        var text = node is JsonValue value && value.TryGetValue<string>(out var s) ? s.ReplaceLineEndings(" ").Trim() : "";
        return text.Length <= max ? text : text[..max].TrimEnd();
    }
}

/// <summary>Every story's review of one version: one, or one for each story in a collection.</summary>
public sealed record StoryReviews(List<StoryReview> Reviews)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public StoryReview? For(int? storyNumber) => Reviews.FirstOrDefault(r => r.StoryNumber == storyNumber);

    /// <summary>The reviews with this one, replacing the same story's earlier one.</summary>
    public StoryReviews With(StoryReview review) => new([.. Reviews.Where(r => r.StoryNumber != review.StoryNumber), review]);

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    /// <summary>The stored reviews; none when there are none or they can't be read.</summary>
    public static StoryReviews Parse(string? json)
    {
        try
        {
            var stored = string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<StoryReviews>(json, JsonOptions);
            return new([.. (stored?.Reviews ?? []).Where(r => r is not null)]);
        }
        catch (JsonException)
        {
            return new([]);
        }
    }
}
