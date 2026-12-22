using System.Text.Json;

namespace BookStudio.Core.Stories;

/// <summary>How a version's story was made, kept with the version as JSON (Phase 23). For now it records which stored
/// prompts and which model wrote the words, so stories can be compared fairly; the outline joins it later.</summary>
public sealed record StoryPlan
{
    /// <summary>The text prompts that wrote the words, one entry per prompt (and per story in a collection).</summary>
    public List<StoryPromptUse> Prompts { get; init; } = [];

    /// <summary>The plan with one more prompt on record. Writing the same thing again replaces its entry.</summary>
    public StoryPlan With(StoryPromptUse use) => this with
    {
        Prompts = [.. Prompts.Where(p => p.Key != use.Key || p.StoryNumber != use.StoryNumber), use],
    };

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    /// <summary>The stored plan, or null when there is none or it can't be read (books made before Phase 23).</summary>
    public static StoryPlan? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            var plan = JsonSerializer.Deserialize<StoryPlan>(json, JsonOptions);
            return plan is null ? null : plan with { Prompts = (plan.Prompts ?? []).Where(p => !string.IsNullOrWhiteSpace(p?.Key)).ToList() };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
}

/// <summary>One stored prompt that wrote part of a book.</summary>
/// <param name="StoryNumber">The story it wrote, in a story collection. Null for the whole book.</param>
public sealed record StoryPromptUse(string Key, int Version, string Model, int? StoryNumber = null);
