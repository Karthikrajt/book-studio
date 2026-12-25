using System.Text.Json;

namespace BookStudio.Core.Stories;

/// <summary>A real person a history story is about.</summary>
/// <param name="Died">The year they died, or null when it isn't known: then they can't be used.</param>
/// <param name="Source">The page that says so.</param>
/// <param name="Approved">The owner approved this name at Gate 1.</param>
public sealed record HistoryPerson(string Name, int? Died, string Source, bool Approved = false);

/// <summary>One true thing a history story may use.</summary>
/// <param name="Source">The page it was found on.</param>
/// <param name="Approved">The owner read it and ticked it. Only ticked facts are used and printed.</param>
public sealed record HistoryFact(string Text, string Source, bool Approved = false);

/// <summary>What one story of a history book is allowed to say about the past, kept with the story as JSON.</summary>
public sealed record HistorySheet
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public List<HistoryPerson> People { get; init; } = [];

    public List<HistoryFact> Facts { get; init; } = [];

    /// <summary>Why no facts could be used, in plain words, or null.</summary>
    public string? Problem { get; init; }

    public List<HistoryFact> Ticked => [.. Facts.Where(f => f.Approved)];

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    /// <summary>The stored sheet; null when there is none or it can't be read.</summary>
    public static HistorySheet? Parse(string? json)
    {
        try
        {
            return string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<HistorySheet>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
