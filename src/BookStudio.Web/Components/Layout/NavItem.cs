namespace BookStudio.Web.Components.Layout;

/// <summary>One entry in the main menu.</summary>
/// <param name="Href">Where the entry goes.</param>
/// <param name="Label">The visible name.</param>
/// <param name="Icon">The icon's name in <see cref="BookStudio.Web.Components.Shared.Icons"/>.</param>
/// <param name="ShowOnPhone">Whether the entry appears in the phone's bottom bar (the rest are in the top bar).</param>
/// <param name="Area">The colour of this part of the studio (<c>data-area</c> in app.css).</param>
public sealed record NavItem(string Href, string Label, string Icon, bool ShowOnPhone, string Area)
{
    /// <summary>The pages of this part, shown as buttons above them and under the entry in the sidebar.</summary>
    public IReadOnlyList<NavPage> Pages { get; init; } = [];
}

/// <summary>One page of a part of the studio.</summary>
public sealed record NavPage(string Href, string Label);

/// <summary>The main menu, shared by the desktop sidebar, the tablet rail and the phone bars.</summary>
public static class MainMenu
{
    public static IReadOnlyList<NavItem> Items { get; } =
    [
        new("", "Today", "home", true, "today"),
        new("ideas", "Ideas", "idea", true, "ideas")
        {
            Pages = [new("ideas", "Waiting"), new("ideas/daily", "Daily"), new("ideas/planner", "Planner"), new("ideas/stories", "Stories"), new("ideas/gods", "Gods"), new("ideas/characters", "Characters"), new("ideas/things", "Things")],
        },
        new("books", "Books", "books", true, "books") { Pages = [new("books", "All books"), new("books/kids", "Kids app")] },
        new("calendar", "Calendar", "calendar", false, "calendar"),
        new("money", "Money", "money", true, "money"),
        new("settings", "Settings", "settings", false, "settings"),
    ];

    /// <summary>The menu entry a page belongs to, from its path relative to the site root ("books/…/review" is
    /// Books). Today for the root and for unknown paths.</summary>
    public static NavItem SectionFor(string relativePath)
    {
        var first = relativePath.Split('?', '#')[0].Trim('/').Split('/')[0];
        return Items.FirstOrDefault(i => i.Href.Length > 0 && string.Equals(i.Href, first, StringComparison.OrdinalIgnoreCase)) ?? Items[0];
    }

    /// <summary>Whether a path is one of the pages the row of buttons leads to (a book or a character is not).</summary>
    public static bool IsPageOf(NavItem item, string relativePath)
    {
        var path = relativePath.Split('?', '#')[0].Trim('/');
        return item.Pages.Any(p => string.Equals(p.Href, path, StringComparison.OrdinalIgnoreCase));
    }
}
