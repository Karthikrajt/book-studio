namespace BookStudio.Core.Kids;

/// <summary>A badge: earned when something was done <paramref name="At"/> times. The phone counts by itself and has the words, so
/// a badge can be added here without a new app as long as its <paramref name="Count"/> is one the app knows.</summary>
public sealed record Badge(string Key, string Count, int At);

public static class BadgeRules
{
    /// <summary>In the order the app shows them. A key is never given to something else later: phones keep what was earned.</summary>
    public static readonly IReadOnlyList<Badge> All =
    [
        new("stories_1", "stories", 1), new("stories_5", "stories", 5), new("stories_15", "stories", 15), new("stories_40", "stories", 40),
        new("pictures_1", "pictures", 1), new("pictures_5", "pictures", 5), new("pictures_20", "pictures", 20),
        new("drawings_1", "drawings", 1), new("drawings_5", "drawings", 5), new("drawings_20", "drawings", 20),
        new("games_1", "games", 1), new("games_10", "games", 10), new("games_30", "games", 30),
        new("stars_25", "stars", 25), new("stars_100", "stars", 100),
    ];

    public static bool IsKnown(string? key) => All.Any(b => b.Key == key);
}

/// <summary>A badge somebody earned. It is never taken away.</summary>
public sealed class Achievement
{
    public string UserId { get; set; } = "";
    public string Key { get; set; } = "";
    public DateTimeOffset EarnedAt { get; set; }

    /// <summary>Two phones may earn the same badge: the first time counts.</summary>
    public void Merge(DateTimeOffset at) => EarnedAt = EarnedAt == default || at < EarnedAt ? at : EarnedAt;
}
