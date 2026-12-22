using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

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

    public List<OutlinePage> Pages { get; init; } = [];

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
            Pages = (node["pages"] as JsonArray ?? []).OfType<JsonObject>().Select(p => new OutlinePage
            {
                Purpose = Text(p["purpose"]),
                Characters = (p["characters"] as JsonArray ?? []).Select(Text).Where(c => c.Length > 0).Take(8).ToList(),
                Place = Text(p["place"]),
                Action = Text(p["action"]),
                Mood = Text(p["mood"]),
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

    private static string Text(JsonNode? node)
    {
        var text = node is JsonValue value && value.TryGetValue<string>(out var s) ? s.ReplaceLineEndings(" ").Trim() : "";
        return text.Length <= MaxTextLength ? text : text[..MaxTextLength].TrimEnd();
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

    /// <summary>How it leads on to the next page.</summary>
    public string Link { get; init; } = "";
}
