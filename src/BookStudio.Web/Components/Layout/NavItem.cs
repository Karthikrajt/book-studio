namespace BookStudio.Web.Components.Layout;

/// <summary>One entry in the main menu.</summary>
/// <param name="Href">Where the entry goes.</param>
/// <param name="Label">The visible name.</param>
/// <param name="Icon">The icon's name in <see cref="BookStudio.Web.Components.Shared.Icons"/>.</param>
/// <param name="ShowOnPhone">Whether the entry appears in the phone's bottom bar (the rest are in the top bar).</param>
/// <param name="Group">The sidebar group the entry sits in.</param>
public sealed record NavItem(string Href, string Label, string Icon, bool ShowOnPhone, string Group);

/// <summary>The main menu, shared by the desktop sidebar, the tablet rail and the phone bars.</summary>
public static class MainMenu
{
    public const string Workspace = "Workspace";
    public const string Business = "Business";
    public const string System = "System";

    public static IReadOnlyList<NavItem> Items { get; } =
    [
        new("", "Today", "home", true, Workspace),
        new("ideas", "Ideas", "idea", true, Workspace),
        new("books", "Books", "books", true, Workspace),
        new("calendar", "Calendar", "calendar", false, Workspace),
        new("money", "Money", "money", true, Business),
        new("settings", "Settings", "settings", false, System),
    ];

    /// <summary>The menu entry a page belongs to, from its path relative to the site root ("books/…/review" is
    /// Books). Today for the root and for unknown paths.</summary>
    public static NavItem SectionFor(string relativePath)
    {
        var first = relativePath.Split('?', '#')[0].Trim('/').Split('/')[0];
        return Items.FirstOrDefault(i => i.Href.Length > 0 && string.Equals(i.Href, first, StringComparison.OrdinalIgnoreCase)) ?? Items[0];
    }
}
