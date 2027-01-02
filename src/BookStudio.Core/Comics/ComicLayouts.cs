namespace BookStudio.Core.Comics;

/// <summary>A panel's frame on the page, as fractions (0 to 1) of the page's drawing area.</summary>
public sealed record ComicFrame(double X, double Y, double Width, double Height)
{
    public double Aspect(double areaAspect) => Width / Height * areaAspect;
}

/// <summary>A page layout: rows from top to bottom, each with a number of equal panels and a share of the height.
/// The same layout tells the picture model how to paint the page and tells the app where to cut it.</summary>
public sealed record ComicLayout(string Name, string Label, IReadOnlyList<int> Columns, IReadOnlyList<double> Heights)
{
    public int PanelCount => Columns.Sum();

    /// <summary>The panels' frames in reading order (rows top to bottom, panels left to right).</summary>
    public IReadOnlyList<ComicFrame> Frames()
    {
        var frames = new List<ComicFrame>();
        var top = 0.0;
        for (var row = 0; row < Columns.Count; row++)
        {
            var width = 1.0 / Columns[row];
            for (var col = 0; col < Columns[row]; col++)
            {
                frames.Add(new ComicFrame(col * width, top, width, Heights[row]));
            }

            top += Heights[row];
        }

        return frames;
    }

    /// <summary>For the picture prompt: how the scenes sit on the page.</summary>
    public string Describe()
    {
        if (PanelCount == 1)
        {
            return "one single big scene filling the whole page";
        }

        var rows = Columns.Select((n, i) =>
            $"row {i + 1} ({Math.Round(Heights[i] * 100)}% of the height): " + (n == 1 ? Heights[i] > 0.4 ? "one big scene, a single picture that is never split in two" : "one wide scene" : $"{n} scenes side by side"));
        return $"{PanelCount} separate scenes in {Columns.Count} rows, " + string.Join("; ", rows);
    }
}

/// <summary>The fixed set of comic page layouts.</summary>
public static class ComicLayouts
{
    public const string ThreeRows = "three-rows";
    public const string BigTop = "big-top";
    public const string BigBottom = "big-bottom";
    public const string Four = "four";
    public const string TwoRows = "two-rows";
    public const string Splash = "splash";

    public static readonly IReadOnlyList<ComicLayout> All =
    [
        new(ThreeRows, "3 wide panels", [1, 1, 1], [1 / 3.0, 1 / 3.0, 1 / 3.0]),
        new(BigTop, "1 big panel, then 2", [1, 2], [0.55, 0.45]),
        new(BigBottom, "2 panels, then 1 big", [2, 1], [0.45, 0.55]),
        new(Four, "4 panels", [2, 2], [0.5, 0.5]),
        new(TwoRows, "2 wide panels", [1, 1], [0.5, 0.5]),
        new(Splash, "1 big picture", [1], [1.0]),
    ];

    /// <summary>The layout by name when it holds <paramref name="panels"/> panels; otherwise the usual layout for
    /// that many panels.</summary>
    public static ComicLayout For(string? name, int panels)
    {
        var named = All.FirstOrDefault(l => string.Equals(l.Name, name?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (named is not null && named.PanelCount == panels)
        {
            return named;
        }

        return panels switch
        {
            <= 1 => All.First(l => l.Name == Splash),
            2 => All.First(l => l.Name == TwoRows),
            3 => All.First(l => l.Name == ThreeRows),
            _ => All.First(l => l.Name == Four),
        };
    }

    /// <summary>The layout named in a picture prompt ("Layout: big-top"), for the stand-in picture model.</summary>
    public static ComicLayout? Named(string prompt) =>
        All.OrderByDescending(l => l.Name.Length).FirstOrDefault(l => prompt.Contains($"Layout: {l.Name}", StringComparison.Ordinal));

    /// <summary>The layouts a page with <paramref name="panels"/> panels can switch to (same number of panels).</summary>
    public static IReadOnlyList<ComicLayout> Matching(int panels) =>
        All.Where(l => l.PanelCount == Math.Max(1, panels)).ToList();
}
