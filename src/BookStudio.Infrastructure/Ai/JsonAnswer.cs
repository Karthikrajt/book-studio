namespace BookStudio.Infrastructure.Ai;

/// <summary>Tidies a text model's JSON answer before it is checked: some models wrap the JSON in a Markdown code
/// fence (```json … ```) or put a sentence before or after it, even when JSON was asked for.</summary>
public static class JsonAnswer
{
    public static string Clean(string? text)
    {
        var answer = (text ?? "").Trim();
        if (answer.StartsWith("```", StringComparison.Ordinal))
        {
            var firstLine = answer.IndexOf('\n');
            answer = firstLine < 0 ? "" : answer[(firstLine + 1)..];
            var fence = answer.LastIndexOf("```", StringComparison.Ordinal);
            if (fence >= 0)
            {
                answer = answer[..fence];
            }

            answer = answer.Trim();
        }

        if (answer.Length > 0 && answer[0] is not ('{' or '['))
        {
            var start = answer.IndexOfAny(['{', '[']);
            var end = answer.LastIndexOfAny(['}', ']']);
            if (start >= 0 && end > start)
            {
                answer = answer[start..(end + 1)];
            }
        }

        return answer;
    }
}
