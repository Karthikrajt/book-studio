using System.Text.RegularExpressions;

namespace BookStudio.Core.Prompts;

/// <summary>A versioned prompt stored in the database. Text uses {placeholders} or {{Placeholders}}.
/// A new wording (or a change to any of its settings) is a new version; old versions stay so each image and
/// text can be traced to the prompt that made it.</summary>
public sealed partial class PromptTemplate
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>Which step uses it, such as "colouring.page-list" or "colouring.line-art".</summary>
    public string Key { get; set; } = "";
    public int Version { get; set; } = 1;

    /// <summary>The prompt itself (for text models, the user part).</summary>
    public string Text { get; set; } = "";

    /// <summary>The version in use. Only one version per key is active.</summary>
    public bool Active { get; set; } = true;
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>A group for the Settings screen, such as "Planning" or "Checks". Null shows under "Other".</summary>
    public string? Category { get; set; }

    /// <summary>Standing instructions sent as a separate system message to text models. Null sends none (as before).</summary>
    public string? SystemText { get; set; }

    /// <summary>How free the text model is (0 = most predictable). Null leaves the provider's default.</summary>
    public decimal? Temperature { get; set; }

    /// <summary>Upper limit on the answer's length in tokens. Null uses the caller's default.</summary>
    public int? MaxOutputTokens { get; set; }

    /// <summary>What the answer is: one of <see cref="PromptOutputFormats"/>. Null means plain text or unknown.</summary>
    public string? OutputFormat { get; set; }

    /// <summary>The shape a JSON answer must have (a small subset of JSON Schema). Null skips the check.</summary>
    public string? JsonSchema { get; set; }

    /// <summary>Example fill-ins as a JSON object, used by "Try it" in Settings.</summary>
    public string? SampleValues { get; set; }

    /// <summary>Fills in {name} and {{Name}} placeholders. {{Name}} ignores capitals. Unknown placeholders are left
    /// as they are.</summary>
    public string Render(IReadOnlyDictionary<string, string> values) => Fill(Text, values);

    /// <summary>Renders a prompt written in sections, one per line. A line whose placeholders are all empty is left out
    /// with its label, so the model never reads "Feeling:" followed by nothing.</summary>
    public string RenderSections(IReadOnlyDictionary<string, string> values)
    {
        var filled = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, value) in values)
        {
            filled.TryAdd(name, value);
        }

        var lines = Text.ReplaceLineEndings("\n").Split('\n')
            .Where(line => Placeholders(line) is not { Count: > 0 } names || names.Any(n => !filled.TryGetValue(n, out var value) || !string.IsNullOrWhiteSpace(value)));
        return Fill(string.Join('\n', lines), values).Trim();
    }

    /// <summary>The system part with its placeholders filled in, or null when there is none.</summary>
    public string? RenderSystem(IReadOnlyDictionary<string, string> values) =>
        string.IsNullOrWhiteSpace(SystemText) ? null : Fill(SystemText, values);

    /// <summary>Fills {{Name}} first (so it never turns into {value}), then {name} exactly as before.</summary>
    public static string Fill(string text, IReadOnlyDictionary<string, string> values)
    {
        if (text.Contains("{{", StringComparison.Ordinal))
        {
            var lookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (name, value) in values)
            {
                lookup.TryAdd(name, value);
            }

            text = DoubleBraces().Replace(text, m => lookup.TryGetValue(m.Groups[1].Value, out var value) ? value : m.Value);
        }

        foreach (var (name, value) in values)
        {
            text = text.Replace("{" + name + "}", value, StringComparison.Ordinal);
        }

        return text;
    }

    /// <summary>The fill-in names a text uses, in order, without repeats: {{Name}} and {name} alike.</summary>
    public static List<string> Placeholders(string text) =>
        AnyBraces().Matches(text).Select(m => m.Groups[1].Value).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    [GeneratedRegex(@"\{\{\s*([A-Za-z][A-Za-z0-9_]*)\s*\}\}")]
    private static partial Regex DoubleBraces();

    [GeneratedRegex(@"\{\{?\s*([A-Za-z][A-Za-z0-9_]*)\s*\}?\}")]
    private static partial Regex AnyBraces();
}

/// <summary>The kinds of answer a prompt gives.</summary>
public static class PromptOutputFormats
{
    public const string Text = "text";
    public const string Json = "json";
    public const string Image = "image";
    public const string Vision = "vision";

    public static readonly IReadOnlyList<string> All = [Text, Json, Image, Vision];
}
