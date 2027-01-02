using System.Text.Json;
using System.Text.Json.Serialization;

namespace BookStudio.Core.Books;

/// <summary>The words of a printable PDF's welcome page, certificate and goodbye page that belong to one book, such as
/// "Junior Tiger Explorer". Written by the AI with the page list and changed by the owner at Gate 2. An empty one prints
/// the general wording of Settings, or nothing.</summary>
public sealed record PrintableWords
{
    /// <summary>Under the welcome heading: "Get ready for a ROAR-some adventure!".</summary>
    public string? Hello { get; init; }

    /// <summary>The welcome text. Empty prints the welcome line of Settings.</summary>
    public string? Welcome { get; init; }

    /// <summary>One line for grown-ups, such as "Real tigers are wild animals: always watch from a safe distance".</summary>
    public string? Note { get; init; }

    /// <summary>The title on the certificate: "Junior Tiger Explorer".</summary>
    public string? Award { get; init; }

    /// <summary>What else the certificate is for: "and discovering amazing facts about Bengal tigers!".</summary>
    public string? Learned { get; init; }

    /// <summary>The cheer at the foot of the certificate.</summary>
    public string? Cheer { get; init; }

    /// <summary>The text of the goodbye page. Empty prints the one of Settings.</summary>
    public string? Farewell { get; init; }

    public string? PromiseHeading { get; init; }

    /// <summary>The child's promise, one line each.</summary>
    public string? Promise { get; init; }

    /// <summary>Where the facts come from, one line each. Only the owner fills this in: an AI could make a source up.</summary>
    public string? Sources { get; init; }

    public const int MaxLength = 300;
    public const int MaxSourcesLength = 600;

    [JsonIgnore]
    public IReadOnlyList<(string Name, string? Text)> All =>
    [
        ("Line under the welcome", Hello), ("Welcome text", Welcome), ("Note for grown-ups", Note), ("Certificate title", Award), ("Certificate line", Learned),
        ("Certificate cheer", Cheer), ("Goodbye text", Farewell), ("Promise heading", PromiseHeading), ("Promise", Promise), ("Fact sources", Sources),
    ];

    [JsonIgnore]
    public bool Empty => All.All(w => w.Text is null);

    /// <summary>Trimmed, with empty words as null.</summary>
    public PrintableWords Clean() => new()
    {
        Hello = Tidy(Hello), Welcome = Tidy(Welcome), Note = Tidy(Note), Award = Tidy(Award), Learned = Tidy(Learned), Cheer = Tidy(Cheer),
        Farewell = Tidy(Farewell), PromiseHeading = Tidy(PromiseHeading), Promise = Tidy(Promise), Sources = Tidy(Sources),
    };

    public string? Problem() =>
        All.FirstOrDefault(w => w.Text?.Length > (w.Name == "Fact sources" ? MaxSourcesLength : MaxLength)) is { Name: { } name }
            ? $"\"{name}\" is too long: up to {(name == "Fact sources" ? MaxSourcesLength : MaxLength)} characters."
            : null;

    public string? ToJson() => Empty ? null : JsonSerializer.Serialize(this);

    public static PrintableWords Parse(string? json)
    {
        try
        {
            return string.IsNullOrWhiteSpace(json) ? new() : JsonSerializer.Deserialize<PrintableWords>(json) ?? new();
        }
        catch (JsonException)
        {
            return new();
        }
    }

    public static IReadOnlyList<string> Lines(string? text) =>
        (text ?? "").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    private static string? Tidy(string? text) => string.Join('\n', Lines(text)) is { Length: > 0 } tidy ? tidy : null;
}
