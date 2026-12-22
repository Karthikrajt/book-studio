using BookStudio.Core.Stories;

namespace BookStudio.Core.Books;

public enum QualityLevel
{
    Pass,
    Warning,
    Failed,
}

/// <summary>One line of a quality report.</summary>
/// <param name="Page">The page number, or null for the whole book.</param>
public sealed record QualityItem(string Area, string Name, QualityLevel Level, string Detail, int? Page = null, bool Overridden = false);

/// <summary>The facts about one page's drawing the report needs, read from the stored file.</summary>
public sealed record DrawingFacts(int Page, string? FileHash, int Width, int Height);

/// <summary>One quality report per version: deterministic checks first (missing pages, repeated pictures and
/// subjects, sharpness, print files), then the page checks already stored (image and vision checks, safety).
/// Failed items block nothing on their own; the owner decides at Gate 2, and may accept a failed check with a note
/// (except safety checks).</summary>
public sealed record QualityReport(IReadOnlyList<QualityItem> Items)
{
    /// <summary>Below this a drawing prints soft (inches of the drawing area at the stored size).</summary>
    public const int MinDrawingDpi = 150;

    public QualityLevel Overall => Items.Count == 0 ? QualityLevel.Pass : Items.Max(i => i.Level);

    public int Count(QualityLevel level) => Items.Count(i => i.Level == level);

    public static QualityReport Build(IReadOnlyList<Page> pages, IReadOnlyList<DrawingFacts> drawings, IReadOnlyList<PageCheck> printChecks, IReadOnlyList<StoryFinding>? story = null)
    {
        var items = new List<QualityItem>();
        var missing = pages.Where(p => p.ImageAssetId is null).Select(p => p.Number).ToList();
        items.Add(missing.Count == 0
            ? new("Pages", "Every page has a drawing", QualityLevel.Pass, $"{pages.Count} page(s)")
            : new("Pages", "Every page has a drawing", QualityLevel.Failed, $"No drawing on page(s) {string.Join(", ", missing)}"));

        var numbers = pages.GroupBy(p => p.Number).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (numbers.Count > 0)
        {
            items.Add(new("Pages", "Page numbers", QualityLevel.Failed, $"Page number(s) used twice: {string.Join(", ", numbers)}"));
        }

        foreach (var group in drawings.Where(d => d.FileHash is not null).GroupBy(d => d.FileHash).Where(g => g.Count() > 1))
        {
            items.Add(new("Pictures", "Same picture twice", QualityLevel.Warning, $"Pages {string.Join(", ", group.Select(d => d.Page))} have the identical drawing", group.First().Page));
        }

        foreach (var group in pages.Where(p => p.Subject.Length > 0).GroupBy(p => p.Subject.Trim().ToLowerInvariant()).Where(g => g.Count() > 1))
        {
            items.Add(new("Pages", "Same subject twice", QualityLevel.Warning, $"Pages {string.Join(", ", group.Select(p => p.Number))} all show \"{group.First().Subject}\"", group.First().Number));
        }

        var (artWidth, artHeight) = (PrintSpec.DrawingPixels.Width / (double)PrintSpec.Dpi, PrintSpec.DrawingPixels.Height / (double)PrintSpec.Dpi);
        foreach (var drawing in drawings.Where(d => d.Width > 0 && d.Height > 0))
        {
            var dpi = (int)Math.Min(drawing.Width / artWidth, drawing.Height / artHeight);
            if (dpi < MinDrawingDpi)
            {
                items.Add(new("Pictures", "Sharpness", QualityLevel.Warning, $"Prints at about {dpi} DPI (at least {MinDrawingDpi} wanted)", drawing.Page));
            }
        }

        if (!items.Any(i => i.Name == "Sharpness") && drawings.Count > 0)
        {
            items.Add(new("Pictures", "Sharpness", QualityLevel.Pass, $"Every drawing prints at {MinDrawingDpi} DPI or more"));
        }

        foreach (var page in pages.OrderBy(p => p.Number))
        {
            foreach (var check in page.Checks.Where(c => !c.Passed))
            {
                items.Add(new("Page checks", check.Name, check.Overridden ? QualityLevel.Warning : QualityLevel.Failed,
                    check.Overridden ? $"Accepted by you: {check.OverrideNote}" : check.Detail ?? "Failed", page.Number, check.Overridden));
            }
        }

        var pagesChecked = pages.Count(p => p.Checks.Count > 0 && p.Checks.All(c => c.Passed));
        items.Add(new("Page checks", "Pages that passed every check", pagesChecked == pages.Count ? QualityLevel.Pass : QualityLevel.Warning, $"{pagesChecked} of {pages.Count}"));

        items.AddRange((story ?? []).Select(f => new QualityItem("Story", f.Name, f.Warning ? QualityLevel.Warning : QualityLevel.Pass, f.Detail, f.Page)));
        items.AddRange(printChecks.Select(c => new QualityItem("Print files", c.Name, c.Passed ? QualityLevel.Pass : QualityLevel.Failed, c.Detail ?? "")));
        return new QualityReport(items);
    }
}
