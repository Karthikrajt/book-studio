using System.Text.Json;
using System.Text.Json.Serialization;

namespace BookStudio.Core.Activities;

/// <summary>What an activity page is, kept in the page's <c>Text</c> as JSON (activity pages have no story words),
/// so it is copied with every new version: the activity, the seed that makes the same puzzle again, the theme words,
/// the AI drawing it was built on (picture activities), the answer picture and the app's proof that it works.</summary>
public sealed record ActivitySpec
{
    public ActivityKind Kind { get; init; }

    /// <summary>The same seed always makes the same puzzle; "New puzzle" picks another.</summary>
    public int Seed { get; init; }

    /// <summary>Theme words: the word-search words, the hidden things to find, or words to trace.</summary>
    public List<string> Words { get; init; } = [];

    /// <summary>The places of this page's small pictures on the book's picture sheets, in the order of the page. Only the pages of a
    /// learning book choose their pictures; null for the others.</summary>
    public List<int>? Pictures { get; init; }

    /// <summary>For each place in <see cref="Pictures"/>, the sheet or single picture the page was made with, so its checks stay right when
    /// a picture is redrawn later.</summary>
    public List<Guid>? PictureAssetIds { get; init; }

    /// <summary>The AI drawing a picture activity is built on (the page's image is the finished puzzle).</summary>
    public Guid? SourceAssetId { get; init; }

    /// <summary>The answer picture for the answers section, or null when the activity has none.</summary>
    public Guid? AnswerAssetId { get; init; }

    /// <summary>True when the app proved the puzzle works (one maze path, every word placed, one sudoku answer…).</summary>
    public bool Works { get; init; }

    /// <summary>What the proof found, in plain words.</summary>
    public string? Proof { get; init; }

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    /// <summary>The spec in a page's text, or null when the page isn't an activity page.</summary>
    public static ActivitySpec? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || !text.TrimStart().StartsWith('{'))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<ActivitySpec>(text, Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>A new seed from an old one, for "New puzzle".</summary>
    public static int NextSeed(int seed) => unchecked(seed * 1103515245 + 12345) & 0x7FFFFFFF;
}
