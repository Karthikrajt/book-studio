namespace BookStudio.Core.Books;

/// <summary>How far the drawing of a book has got, worked out from its status and its pages (so it stays right
/// after a restart). Shown as a progress bar on the book page and at Gate 2.</summary>
public sealed record DrawingProgress(string Stage, int Done, int Total)
{
    public int Percent => Total <= 0 ? 0 : (int)Math.Round(100.0 * Done / Total);

    /// <summary>Null when the book isn't being drawn.</summary>
    public static DrawingProgress? For(Book book)
    {
        if (book.Status is not (BookStatus.IdeaApproved or BookStatus.Generating or BookStatus.ChecksFailed))
        {
            return null;
        }

        var pages = book.CurrentVersion?.Pages ?? [];
        var total = pages.Count;
        var waiting = pages.Count(p => p.RedoRequested);
        if (waiting > 0)
        {
            var asked = Math.Max(waiting, book.CurrentVersion!.Pages.Count(p => p.RedoRequested || p.RedoCount > 0));
            return new DrawingProgress($"Redrawing {waiting} page(s)", asked - waiting, asked);
        }

        var drawn = pages.Count(p => p.ImageAssetId is not null);
        if (drawn < total)
        {
            return new DrawingProgress($"Drawing page {drawn + 1} of {total}", drawn, total);
        }

        var note = book.StatusNote ?? "";
        var stage = note.Contains("redraw", StringComparison.OrdinalIgnoreCase) ? "Redrawing pages that failed the checks"
            : note.Contains("cover", StringComparison.OrdinalIgnoreCase) ? "Painting the cover"
            : "Checking the pages and laying out the files";
        return new DrawingProgress(stage, total, Math.Max(total, 1));
    }

    /// <summary>"2 of 3 redraws used, plus 1 automatic redraw after a failed check (free of your redraws)" for the page
    /// editor. Automatic redraws don't use up the owner's redraws.</summary>
    public static string RedrawCounter(int used, int max, int automatic) =>
        $"{used} of {max} redraws used" + (automatic > 0 ? $", plus {automatic} automatic redraw{(automatic == 1 ? "" : "s")} after a failed check (free of your redraws)" : "");
}
