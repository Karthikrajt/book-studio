using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using BookStudio.Core.Books;

namespace BookStudio.Core.Stories;

/// <summary>The outline a story is written from (Phase 23): what the hero wants, what is in the way, how it turns and
/// ends, and what each page is for. In English, for the AI and for the owner at Gate 1; it is never printed.</summary>
public sealed record StoryOutline
{
    /// <summary>The story it plans, in a story collection. Null for a book with one story.</summary>
    public int? StoryNumber { get; init; }

    public string Goal { get; init; } = "";
    public string Setting { get; init; } = "";
    public string Challenge { get; init; } = "";
    public string TurningPoint { get; init; } = "";
    public string Ending { get; init; } = "";

    /// <summary>A phrase repeated on purpose, or empty.</summary>
    public string Refrain { get; init; } = "";

    /// <summary>The story's own characters beside the brand's heroes, with the look they keep in every picture
    /// (Phase 25). Empty in older plans.</summary>
    public List<BibleCharacter> Cast { get; init; } = [];

    public List<OutlinePage> Pages { get; init; } = [];

    /// <summary>The most characters a plan describes.</summary>
    public const int MaxCast = 5;

    /// <summary>Reads the AI's answer. Long texts are clipped.</summary>
    public static StoryOutline FromAnswer(string json, int? storyNumber)
    {
        var node = JsonNode.Parse(json) as JsonObject ?? [];
        return new StoryOutline
        {
            StoryNumber = storyNumber,
            Goal = Text(node["goal"]),
            Setting = Text(node["setting"]),
            Challenge = Text(node["challenge"]),
            TurningPoint = Text(node["turningPoint"]),
            Ending = Text(node["ending"]),
            Refrain = Text(node["refrain"]),
            Cast = (node["cast"] as JsonArray ?? []).OfType<JsonObject>().Select(c => new BibleCharacter
            {
                Name = Text(c["name"], 60),
                Look = Text(c["look"], 300),
                Face = Text(c["face"], 160),
                Clothes = Text(c["clothes"], 160),
                Size = Text(c["size"], 160),
                Always = Text(c["always"], 160),
            }).Where(c => c.Name.Length > 0 && c.Look.Length > 0).Take(MaxCast).ToList(),
            Pages = (node["pages"] as JsonArray ?? []).OfType<JsonObject>().Select(p => new OutlinePage
            {
                Purpose = Text(p["purpose"]),
                Characters = (p["characters"] as JsonArray ?? []).Select(c => Text(c)).Where(c => c.Length > 0).Take(8).ToList(),
                Place = Text(p["place"]),
                Action = Text(p["action"]),
                Mood = Text(p["mood"]),
                Time = Text(p["time"], 80),
                Shot = Text(p["shot"], 20),
                Link = Text(p["link"]),
            }).ToList(),
        };
    }

    /// <summary>The outline as sent to the writer. <paramref name="unit"/> is what one entry is: "Page" or "Part".</summary>
    public string ForWriter(string unit)
    {
        var text = new StringBuilder("Story plan. Follow it, but never copy its wording into the story:\n");
        Line(text, "Goal", Goal);
        Line(text, "Setting", Setting);
        Line(text, "Challenge", Challenge);
        Line(text, "Turning point", TurningPoint);
        Line(text, "Ending", Ending);
        Line(text, "Refrain, repeated on purpose", Refrain);
        Line(text, "Other characters, who always look like this", string.Join(" ", Cast.Select(c => c.Describe())));
        for (var i = 0; i < Pages.Count; i++)
        {
            var page = Pages[i];
            string?[] parts =
            [
                page.Purpose,
                page.Characters.Count == 0 ? null : "with " + string.Join(", ", page.Characters),
                page.Place.Length == 0 ? null : "place: " + page.Place,
                page.Action,
                page.Mood.Length == 0 ? null : "mood: " + page.Mood,
                page.Time.Length == 0 ? null : "time: " + page.Time,
                page.Shot.Length == 0 ? null : "picture: " + page.Shot + " view",
                page.Link.Length == 0 ? null : "leads on: " + page.Link,
            ];
            Line(text, $"{unit} {(i + 1).ToString(CultureInfo.InvariantCulture)}", string.Join("; ", parts.Where(p => !string.IsNullOrEmpty(p))));
        }

        return text.ToString().TrimEnd();
    }

    private static void Line(StringBuilder text, string label, string value)
    {
        if (value.Length > 0)
        {
            text.Append(label).Append(": ").Append(value).Append('\n');
        }
    }

    private static string Text(JsonNode? node) => Text(node, MaxTextLength);

    private static string Text(JsonNode? node, int max)
    {
        var text = node is JsonValue value && value.TryGetValue<string>(out var s) ? s.ReplaceLineEndings(" ").Trim() : "";
        return text.Length <= max ? text : text[..max].TrimEnd();
    }

    private const int MaxTextLength = 400;
}

/// <summary>What one page (or one part of a collection story) is for.</summary>
public sealed record OutlinePage
{
    public string Purpose { get; init; } = "";
    public List<string> Characters { get; init; } = [];
    public string Place { get; init; } = "";
    public string Action { get; init; } = "";
    public string Mood { get; init; } = "";

    /// <summary>The time of day, such as "early morning". Empty in older plans.</summary>
    public string Time { get; init; } = "";

    /// <summary>From where we look: one of <see cref="ScenePlan.Shots"/>. Empty in older plans.</summary>
    public string Shot { get; init; } = "";

    /// <summary>How it leads on to the next page.</summary>
    public string Link { get; init; } = "";
}
