using System.Text.Json;

namespace BookStudio.Core.Stories;

/// <summary>How a version's story was made, kept with the version as JSON (Phase 23): which stored
/// prompts and which model wrote the words, so stories can be compared fairly, and the outline of each story.</summary>
public sealed record StoryPlan
{
    /// <summary>The text prompts that wrote the words, one entry per prompt (and per story in a collection).</summary>
    public List<StoryPromptUse> Prompts { get; init; } = [];

    /// <summary>The outlines the words were written from: one, or one per story in a collection.</summary>
    public List<StoryOutline> Outlines { get; init; } = [];

    /// <summary>The AI rewrites of single pages that the owner asked for.</summary>
    public List<WordRewrite> Rewrites { get; init; } = [];

    /// <summary>How often the AI rewrote this page's words, with the last problem.</summary>
    public WordRewrite RewriteOf(int page) => Rewrites.FirstOrDefault(r => r.Page == page) ?? new WordRewrite(page, 0);

    /// <summary>The plan with this page's rewrites, replacing the earlier count.</summary>
    public StoryPlan With(WordRewrite rewrite) => this with
    {
        Rewrites = [.. Rewrites.Where(r => r.Page != rewrite.Page), rewrite],
    };

    /// <summary>The outline of a story (null: the book's only story), or null when it was written without one.</summary>
    public StoryOutline? OutlineFor(int? storyNumber) => Outlines.FirstOrDefault(o => o.StoryNumber == storyNumber);

    /// <summary>The plan with this outline, replacing the same story's earlier one.</summary>
    public StoryPlan With(StoryOutline outline) => this with
    {
        Outlines = [.. Outlines.Where(o => o.StoryNumber != outline.StoryNumber), outline],
    };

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
            return plan is null ? null : plan with { Prompts = (plan.Prompts ?? []).Where(p => !string.IsNullOrWhiteSpace(p?.Key)).ToList(), Outlines = (plan.Outlines ?? []).Where(o => o?.Pages is not null).ToList(), Rewrites = (plan.Rewrites ?? []).Where(r => r is not null).ToList() };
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
