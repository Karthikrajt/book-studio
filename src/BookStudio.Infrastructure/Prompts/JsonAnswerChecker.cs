using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace BookStudio.Infrastructure.Prompts;

/// <summary>
/// Checks an AI answer against the small part of JSON Schema the built-in prompts use: <c>type</c> (one or a list),
/// <c>required</c>, <c>properties</c>, <c>items</c>, <c>minItems</c>, <c>maxItems</c>, <c>minLength</c>,
/// <c>maxLength</c> and <c>enum</c>. Other keywords are ignored. Problems are written in plain words, such as
/// "pages must be a list". Written here instead of adding a package (constitution I).
/// </summary>
public static class JsonAnswerChecker
{
    private const int MaxProblems = 5;

    /// <summary>Problems with <paramref name="answer"/>; empty when it fits <paramref name="schema"/>.</summary>
    public static List<string> Check(string schema, string answer)
    {
        JsonNode? schemaNode;
        try
        {
            schemaNode = JsonNode.Parse(schema);
        }
        catch (JsonException)
        {
            return ["the expected format (JSON schema) of this prompt is not valid JSON"];
        }

        JsonNode? answerNode;
        try
        {
            answerNode = JsonNode.Parse(answer);
        }
        catch (JsonException)
        {
            return ["the answer is not JSON"];
        }

        var problems = new List<string>();
        Walk(schemaNode as JsonObject, answerNode, "", problems);
        return problems.Take(MaxProblems).ToList();
    }

    /// <summary>Null when <paramref name="schema"/> is a JSON object; otherwise the problem in plain words.</summary>
    public static string? SchemaProblem(string schema)
    {
        try
        {
            return JsonNode.Parse(schema) is JsonObject ? null : "The expected answer must be a JSON object such as {\"type\": \"object\"}.";
        }
        catch (JsonException ex)
        {
            return "The expected answer is not valid JSON: " + ex.Message;
        }
    }

    private static void Walk(JsonObject? schema, JsonNode? value, string path, List<string> problems)
    {
        if (schema is null || problems.Count >= MaxProblems)
        {
            return;
        }

        var name = path.Length == 0 ? "the answer" : path;
        var types = Types(schema["type"]);
        if (types.Count > 0 && !types.Any(t => IsType(value, t)))
        {
            problems.Add($"{name} must be {string.Join(" or ", types.Select(Describe))}");
            return;
        }

        if (schema["enum"] is JsonArray allowed && value is not null && !allowed.Any(a => JsonNode.DeepEquals(a, value)))
        {
            problems.Add($"{name} must be one of {string.Join(", ", allowed.Select(a => a?.ToJsonString()))}");
        }

        switch (value)
        {
            case JsonObject obj:
                foreach (var required in (schema["required"] as JsonArray ?? []).Select(r => r?.GetValue<string>()).OfType<string>())
                {
                    if (!obj.ContainsKey(required) || obj[required] is null)
                    {
                        problems.Add($"{Join(path, required)} is missing");
                    }
                }

                if (schema["properties"] is JsonObject properties)
                {
                    foreach (var (key, propertySchema) in properties)
                    {
                        if (obj.TryGetPropertyValue(key, out var child) && child is not null)
                        {
                            Walk(propertySchema as JsonObject, child, Join(path, key), problems);
                        }
                    }
                }

                break;

            case JsonArray list:
                if (Number(schema["minItems"]) is { } min && list.Count < min)
                {
                    problems.Add($"{name} needs at least {min} item(s), not {list.Count}");
                }

                if (Number(schema["maxItems"]) is { } max && list.Count > max)
                {
                    problems.Add($"{name} can have at most {max} item(s), not {list.Count}");
                }

                if (schema["items"] is JsonObject itemSchema)
                {
                    for (var i = 0; i < list.Count && problems.Count < MaxProblems; i++)
                    {
                        Walk(itemSchema, list[i], $"{name} item {i + 1}", problems);
                    }
                }

                break;

            case JsonValue text when text.TryGetValue<string>(out var s):
                if (Number(schema["minLength"]) is { } minLength && s.Trim().Length < minLength)
                {
                    problems.Add(minLength == 1 ? $"{name} is empty" : $"{name} needs at least {minLength} characters");
                }

                if (Number(schema["maxLength"]) is { } maxLength && s.Length > maxLength)
                {
                    problems.Add($"{name} is longer than {maxLength} characters");
                }

                break;
        }
    }

    private static List<string> Types(JsonNode? node) => node switch
    {
        JsonValue v when v.TryGetValue<string>(out var t) => [t],
        JsonArray a => a.Select(t => t?.GetValue<string>()).OfType<string>().ToList(),
        _ => [],
    };

    private static bool IsType(JsonNode? value, string type) => type switch
    {
        "null" => value is null,
        "object" => value is JsonObject,
        "array" => value is JsonArray,
        "string" => value is JsonValue v && v.GetValueKind() == JsonValueKind.String,
        "boolean" => value is JsonValue b && b.GetValueKind() is JsonValueKind.True or JsonValueKind.False,
        "number" => value is JsonValue n && n.GetValueKind() == JsonValueKind.Number,
        "integer" => value is JsonValue i && i.GetValueKind() == JsonValueKind.Number
            && decimal.TryParse(i.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && d == Math.Floor(d),
        _ => true,
    };

    private static string Describe(string type) => type switch
    {
        "object" => "an object",
        "array" => "a list",
        "string" => "text",
        "boolean" => "true or false",
        "number" => "a number",
        "integer" => "a whole number",
        "null" => "empty",
        _ => type,
    };

    private static int? Number(JsonNode? node) =>
        node is JsonValue v && v.TryGetValue<int>(out var n) ? n : null;

    private static string Join(string path, string key) => path.Length == 0 ? key : $"{path}.{key}";
}
