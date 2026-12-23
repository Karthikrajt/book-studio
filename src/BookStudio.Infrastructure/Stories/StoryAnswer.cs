using System.Text.Json;
using System.Text.Json.Nodes;

namespace BookStudio.Infrastructure.Stories;

/// <summary>Checks a written story's answer before it is used: exactly the pages that were asked for, each with its
/// words and its picture description. A page is never dropped silently. Problems are in plain words: they are sent
/// back to the AI with the retry, and shown to the owner when the retry is wrong too.</summary>
internal static class StoryAnswer
{
    private const int MaxProblems = 5;

    /// <summary>An outline (<c>story.plan</c>): every page has a purpose and something happens on it.</summary>
    public static IReadOnlyList<string> Plan(string json, int count) =>
        Items(json, "pages", "page", count, (page, name, problems) =>
        {
            Need(page["purpose"], $"{name} has no purpose", problems);
            Need(page["action"], $"{name} has no action", problems);
        });

    /// <summary>A picture story (<c>story.write</c>).</summary>
    public static IReadOnlyList<string> Story(string json, int count) =>
        Items(json, "pages", "page", count, (page, name, problems) =>
        {
            Need(page["text"], $"{name} has no text", problems);
            Need(page["scene"], $"{name} has no scene", problems);
        });

    /// <summary>One story of a collection (<c>collection.write-story</c>).</summary>
    public static IReadOnlyList<string> CollectionStory(string json, int pictures) =>
        Items(json, "parts", "part", pictures, (part, name, problems) =>
        {
            if (part["paragraphs"] is not JsonArray paragraphs || paragraphs.Count == 0 || paragraphs.Any(p => !HasText(p)))
            {
                problems.Add($"{name} has a missing or empty paragraph");
            }

            Need(part["scene"], $"{name} has no scene", problems);
        });

    /// <summary>A comic script (<c>comic.script</c>).</summary>
    public static IReadOnlyList<string> Comic(string json, int count, int maxPanels) =>
        Items(json, "pages", "page", count, (page, name, problems) =>
        {
            if (page["panels"] is not JsonArray { Count: > 0 } panels)
            {
                problems.Add($"{name} has no panels");
                return;
            }

            if (panels.Count > maxPanels)
            {
                problems.Add($"{name} has {panels.Count} panels, but at most {maxPanels} are allowed");
            }

            var words = false;
            for (var i = 0; i < panels.Count; i++)
            {
                if (panels[i] is not JsonObject panel)
                {
                    problems.Add($"{name}, panel {i + 1} is not an object");
                    continue;
                }

                Need(panel["scene"], $"{name}, panel {i + 1} has no scene", problems);
                words |= HasText(panel["narration"]) || HasText(panel["sound"])
                    || (panel["bubbles"] as JsonArray ?? []).OfType<JsonObject>().Any(b => HasText(b["words"]));
            }

            if (!words)
            {
                problems.Add($"{name} has no words");
            }
        });

    private static IReadOnlyList<string> Items(string json, string list, string item, int count, Action<JsonObject, string, List<string>> check)
    {
        JsonNode? node;
        try
        {
            node = JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            return ["the answer is not JSON"];
        }

        if ((node as JsonObject)?[list] is not JsonArray items)
        {
            return [$"{list} is missing"];
        }

        var problems = new List<string>();
        if (items.Count != count)
        {
            problems.Add($"{list} must have exactly {count} items, not {items.Count}");
        }

        for (var i = 0; i < items.Count && problems.Count < MaxProblems; i++)
        {
            if (items[i] is JsonObject one)
            {
                check(one, $"{item} {i + 1}", problems);
            }
            else
            {
                problems.Add($"{item} {i + 1} is not an object");
            }
        }

        return problems.Take(MaxProblems).ToList();
    }

    private static void Need(JsonNode? node, string problem, List<string> problems)
    {
        if (!HasText(node))
        {
            problems.Add(problem);
        }
    }

    private static bool HasText(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text);
}
