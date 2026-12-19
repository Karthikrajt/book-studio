namespace BookStudio.Web.Components.Layout;

/// <summary>One entry in the main menu.</summary>
/// <param name="Href">Where the entry goes.</param>
/// <param name="Label">The visible name.</param>
/// <param name="IconPath">SVG path data for a 24 x 24 stroke icon.</param>
/// <param name="ShowOnPhone">Whether the entry appears in the phone's bottom bar.</param>
public sealed record NavItem(string Href, string Label, string IconPath, bool ShowOnPhone);

/// <summary>The main menu, shared by the desktop sidebar and the phone bottom bar.</summary>
public static class MainMenu
{
    public static IReadOnlyList<NavItem> Items { get; } =
    [
        new("", "Today", "M3 11l9-7 9 7v9H3z", true),
        new("ideas", "Ideas", "M9 18h6M10 21h4M12 3a6 6 0 0 0-4 10.5c.8.8 1 1.5 1 2.5h6c0-1 .2-1.7 1-2.5A6 6 0 0 0 12 3z", true),
        new("books", "Books", "M4 4h7v16H4zM13 4h7v16h-7z", true),
        new("calendar", "Calendar", "M3 5h18v16H3zM3 10h18M8 3v4M16 3v4", false),
        new("money", "Money", "M4 19V9M10 19V5M16 19v-7M22 19H2", true),
        new("settings", "Settings", "M12 9a3 3 0 1 0 0 6 3 3 0 0 0 0-6zM12 2v3M12 19v3M2 12h3M19 12h3M4.9 4.9 7 7M17 17l2.1 2.1M4.9 19.1 7 17M17 7l2.1-2.1", false),
    ];
}
