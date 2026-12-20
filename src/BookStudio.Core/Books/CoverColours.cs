namespace BookStudio.Core.Books;

/// <summary>The cover colours the owner can pick from. Each one keeps white title text readable
/// (contrast of at least 4.5:1).</summary>
public static class CoverColours
{
    public static readonly IReadOnlyList<(string Name, string Hex)> All =
    [
        ("Ocean", "#1F5FA8"),
        ("Berry", "#B0306A"),
        ("Grape", "#5B3FA6"),
        ("Forest", "#2F6B3A"),
        ("Tomato", "#B8401F"),
        ("Teal", "#0E6B66"),
    ];

    /// <summary>The chosen colour if it is one of <see cref="All"/>; otherwise a colour picked from the title,
    /// so every book in a list looks different but stays the same each time it is laid out.</summary>
    public static string For(string? chosen, string title)
    {
        if (chosen is not null && All.Any(c => string.Equals(c.Hex, chosen, StringComparison.OrdinalIgnoreCase)))
        {
            return chosen.ToUpperInvariant();
        }

        var sum = 0;
        foreach (var ch in title)
        {
            sum = unchecked((sum * 31) + ch);
        }

        return All[(int)((uint)sum % (uint)All.Count)].Hex;
    }
}
