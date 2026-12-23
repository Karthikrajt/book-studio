using System.Text.Json;
using System.Text.Json.Nodes;

namespace BookStudio.Infrastructure.Ai.OpenAi;

/// <summary>Turns a prompt's stored answer format into the strict form the AI service can follow exactly: every field
/// is listed as required (one that was optional may be empty instead), and no other fields are allowed. Lengths and
/// counts are left out, because not every service accepts them; the app checks those itself afterwards.</summary>
internal static class StrictSchema
{
    /// <summary>The strict format, or null when there is none or it can't be written strictly (for example an owner's
    /// own format without field names). Then only "JSON" is asked for.</summary>
    public static JsonObject? From(string? schema)
    {
        if (string.IsNullOrWhiteSpace(schema))
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(schema) is JsonObject root && Types(root) is ["object"] ? Convert(root, nullable: false) : null;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private static JsonObject? Convert(JsonObject schema, bool nullable)
    {
        var types = Types(schema);
        var empty = nullable || types.Contains("null");
        types.Remove("null");
        if (types.Count == 0)
        {
            return null;
        }

        // "An object or plain text" is only leniency towards loose answers; an exact answer uses the object.
        if (types.Contains("object"))
        {
            types = ["object"];
        }
        else if (types.Contains("array"))
        {
            types = ["array"];
        }

        var result = new JsonObject();
        switch (types[0])
        {
            case "object":
                if (schema["properties"] is not JsonObject { Count: > 0 } properties)
                {
                    return null;
                }

                var required = (schema["required"] as JsonArray ?? []).Select(r => r?.GetValue<string>()).ToHashSet();
                var fields = new JsonObject();
                var names = new JsonArray();
                foreach (var (name, value) in properties)
                {
                    if (value is not JsonObject field || Convert(field, nullable: !required.Contains(name)) is not { } strict)
                    {
                        return null;
                    }

                    fields[name] = strict;
                    names.Add(name);
                }

                result["properties"] = fields;
                result["required"] = names;
                result["additionalProperties"] = false;
                break;

            case "array":
                if (schema["items"] is not JsonObject items || Convert(items, nullable: false) is not { } item)
                {
                    return null;
                }

                result["items"] = item;
                break;
        }

        if (schema["enum"] is JsonArray allowed)
        {
            var values = (JsonArray)allowed.DeepClone();
            if (empty && !values.Any(v => v is null))
            {
                values.Add(null);
            }

            result["enum"] = values;
        }

        if (empty)
        {
            types.Add("null");
        }

        result["type"] = types.Count == 1 ? types[0] : new JsonArray([.. types.Select(t => (JsonNode)t)]);
        return result;
    }

    private static List<string> Types(JsonObject schema) => schema["type"] switch
    {
        JsonValue v => [v.GetValue<string>()],
        JsonArray a => a.Select(t => t!.GetValue<string>()).ToList(),
        _ => [],
    };
}
