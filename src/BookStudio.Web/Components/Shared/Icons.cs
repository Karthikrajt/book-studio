namespace BookStudio.Web.Components.Shared;

/// <summary>The app's icon set: SVG path data for 24 x 24 stroke icons, used by <c>Icon</c> and the menus.</summary>
public static class Icons
{
    private static readonly Dictionary<string, string[]> All = new(StringComparer.Ordinal)
    {
        ["home"] = ["M3 10.5 12 3l9 7.5", "M5 9.5V21h14V9.5", "M10 21v-6h4v6"],
        ["idea"] = ["M9 18h6", "M10 21h4", "M12 3a6 6 0 0 0-4 10.5c.8.8 1 1.5 1 2.5h6c0-1 .2-1.7 1-2.5A6 6 0 0 0 12 3z"],
        ["plus"] = ["M12 5v14", "M5 12h14"],
        ["books"] = ["M4 4h6v16H4z", "M14 4.5l4.8-1.3 3.2 15.8-4.8 1.3z", "M10 4h4v16h-4"],
        ["book"] = ["M4 5a2 2 0 0 1 2-2h13v16H6a2 2 0 0 0-2 2z", "M4 19V5", "M19 19v2H6"],
        ["calendar"] = ["M3 5h18v16H3z", "M3 10h18", "M8 3v4", "M16 3v4"],
        ["money"] = ["M4 19V9", "M10 19V5", "M16 19v-7", "M22 19H2"],
        ["settings"] = ["M12 9a3 3 0 1 0 0 6 3 3 0 0 0 0-6z", "M12 2v3", "M12 19v3", "M2 12h3", "M19 12h3", "M4.9 4.9 7 7", "M17 17l2.1 2.1", "M4.9 19.1 7 17", "M17 7l2.1-2.1"],
        ["check"] = ["M5 12.5l4.5 4.5L19 7.5"],
        ["x"] = ["M6 6l12 12", "M18 6 6 18"],
        ["alert"] = ["M12 3 2 20h20z", "M12 10v4", "M12 17h.01"],
        ["info"] = ["M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18z", "M12 11v5", "M12 8h.01"],
        ["chevron-left"] = ["M15 6l-6 6 6 6"],
        ["chevron-right"] = ["M9 6l6 6-6 6"],
        ["arrow-right"] = ["M5 12h14", "M13 6l6 6-6 6"],
        ["download"] = ["M12 4v11", "M7 10l5 5 5-5", "M5 20h14"],
        ["expand"] = ["M4 9V4h5", "M20 9V4h-5", "M4 15v5h5", "M20 15v5h-5"],
        ["refresh"] = ["M20 11a8 8 0 0 0-14.5-4.5L4 8", "M4 4v4h4", "M4 13a8 8 0 0 0 14.5 4.5L20 16", "M20 20v-4h-4"],
        ["lock"] = ["M6 11h12v10H6z", "M8 11V7a4 4 0 0 1 8 0v4"],
        ["image"] = ["M4 4h16v16H4z", "M4 16l5-5 4 4 3-3 4 4", "M15 8.5h.01"],
        ["upload"] = ["M12 20V9", "M7 14l5-5 5 5", "M5 4h14"],
        ["pencil"] = ["M4 20h4L19 9l-4-4L4 16z", "M14 6l4 4"],
        ["sparkles"] = ["M12 3l1.8 4.7L18.5 9.5l-4.7 1.8L12 16l-1.8-4.7L5.5 9.5l4.7-1.8z", "M19 15l.8 2.2L22 18l-2.2.8L19 21l-.8-2.2L16 18l2.2-.8z"],
        ["clock"] = ["M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18z", "M12 7v5l3 2"],
        ["file"] = ["M6 3h8l4 4v14H6z", "M14 3v4h4"],
        ["trash"] = ["M4 7h16", "M10 11v6", "M14 11v6", "M6 7l1 14h10l1-14", "M9 7V4h6v3"],
        ["eye"] = ["M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12z", "M12 9a3 3 0 1 0 0 6 3 3 0 0 0 0-6z"],
        ["send"] = ["M4 12 20 4l-4 16-4-7z", "M12 13l8-9"],
        ["store"] = ["M4 9l1.5-5h13L20 9", "M4 9h16v11H4z", "M9 20v-6h6v6"],
        ["palette"] = ["M12 3a9 9 0 1 0 0 18c1.2 0 2-.8 2-2 0-.6-.2-1-.5-1.4-.3-.4-.5-.8-.5-1.3 0-1.1.9-2 2-2h2.3A3.7 3.7 0 0 0 21 10.6C21 6.4 17 3 12 3z", "M7.5 11h.01", "M10 7.5h.01", "M14.5 7.5h.01"],
        ["layers"] = ["M12 3 2 8l10 5 10-5z", "M2 13l10 5 10-5"],
        ["list"] = ["M9 6h11", "M9 12h11", "M9 18h11", "M4 6h.01", "M4 12h.01", "M4 18h.01"],
        ["grid"] = ["M4 4h7v7H4z", "M13 4h7v7h-7z", "M4 13h7v7H4z", "M13 13h7v7h-7z"],
        ["external"] = ["M14 4h6v6", "M20 4l-9 9", "M18 14v6H4V6h6"],
        ["copy"] = ["M8 8h12v12H8z", "M4 16V4h12"],
        ["bell"] = ["M6 16V11a6 6 0 0 1 12 0v5l2 2H4z", "M10 21h4"],
        ["menu"] = ["M4 6h16", "M4 12h16", "M4 18h16"],
        ["wand"] = ["M4 20 15 9", "M15 4v2", "M15 12v2", "M11 8h2", "M18 8h2", "M17.5 5.5l-1 1", "M12.5 5.5l1 1"],
    };

    /// <summary>The path data for an icon; an unknown name gives a small circle so a typo is visible, not a crash.</summary>
    public static IReadOnlyList<string> Paths(string name) =>
        All.TryGetValue(name, out var paths) ? paths : ["M12 9a3 3 0 1 0 0 6 3 3 0 0 0 0-6z"];

    public static bool Exists(string name) => All.ContainsKey(name);
}
