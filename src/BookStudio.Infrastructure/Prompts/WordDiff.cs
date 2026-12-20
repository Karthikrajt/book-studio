namespace BookStudio.Infrastructure.Prompts;

/// <summary>How one word of a compared prompt changed.</summary>
public enum WordChange
{
    Same,
    Added,
    Removed,
}

/// <summary>A word-by-word comparison of two prompt versions, for Settings → AI prompts → Compare versions.</summary>
public static class WordDiff
{
    /// <summary>The words of <paramref name="before"/> and <paramref name="after"/> in reading order, each marked
    /// as kept, added or removed (longest common run of words). Very long texts fall back to "all removed, all added".</summary>
    public static List<(WordChange Change, string Word)> Compare(string before, string after)
    {
        var a = Words(before);
        var b = Words(after);
        if ((long)a.Length * b.Length > 4_000_000)
        {
            return [.. a.Select(w => (WordChange.Removed, w)), .. b.Select(w => (WordChange.Added, w))];
        }

        // lengths[i, j] = longest common run of a[i..] and b[j..].
        var lengths = new int[a.Length + 1, b.Length + 1];
        for (var i = a.Length - 1; i >= 0; i--)
        {
            for (var j = b.Length - 1; j >= 0; j--)
            {
                lengths[i, j] = a[i] == b[j] ? lengths[i + 1, j + 1] + 1 : Math.Max(lengths[i + 1, j], lengths[i, j + 1]);
            }
        }

        var result = new List<(WordChange, string)>();
        int x = 0, y = 0;
        while (x < a.Length && y < b.Length)
        {
            if (a[x] == b[y])
            {
                result.Add((WordChange.Same, a[x]));
                x++;
                y++;
            }
            else if (lengths[x + 1, y] >= lengths[x, y + 1])
            {
                result.Add((WordChange.Removed, a[x++]));
            }
            else
            {
                result.Add((WordChange.Added, b[y++]));
            }
        }

        result.AddRange(a[x..].Select(w => (WordChange.Removed, w)));
        result.AddRange(b[y..].Select(w => (WordChange.Added, w)));
        return result;
    }

    private static string[] Words(string text) =>
        (text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
}
