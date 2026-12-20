namespace BookStudio.Core.Prompts;

/// <summary>A versioned prompt stored in the database. Text uses {placeholders}.
/// A new wording is a new version; old versions stay so each image can be traced to its prompt.</summary>
public sealed class PromptTemplate
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>Which step uses it, such as "colouring.page-list" or "colouring.line-art".</summary>
    public string Key { get; set; } = "";
    public int Version { get; set; } = 1;
    public string Text { get; set; } = "";

    /// <summary>The version in use. Only one version per key is active.</summary>
    public bool Active { get; set; } = true;
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Fills in {name} placeholders. Unknown placeholders are left as they are.</summary>
    public string Render(IReadOnlyDictionary<string, string> values)
    {
        var text = Text;
        foreach (var (name, value) in values)
        {
            text = text.Replace("{" + name + "}", value, StringComparison.Ordinal);
        }

        return text;
    }
}
