namespace BookStudio.Core.Books;

/// <summary>What changed from one version to the next, in plain words, for the version list on the book page.</summary>
public static class VersionDiff
{
    public static List<string> Between(BookVersion older, BookVersion newer)
    {
        var changes = new List<string>();
        var before = older.Pages.ToDictionary(p => p.Number);
        var drawings = new List<int>();
        var words = new List<int>();
        var locked = new List<int>();
        foreach (var page in newer.Pages.OrderBy(p => p.Number))
        {
            if (!before.TryGetValue(page.Number, out var old))
            {
                changes.Add($"Page {page.Number} added");
                continue;
            }

            if (old.ImageAssetId != page.ImageAssetId)
            {
                drawings.Add(page.Number);
            }

            if (old.Subject != page.Subject || old.Name != page.Name || old.Fact != page.Fact || old.Text != page.Text)
            {
                words.Add(page.Number);
            }

            if (!old.Locked && page.Locked)
            {
                locked.Add(page.Number);
            }
        }

        var removed = before.Keys.Except(newer.Pages.Select(p => p.Number)).Order().ToList();
        if (drawings.Count > 0)
        {
            changes.Add($"New drawing on page(s) {string.Join(", ", drawings)}");
        }

        if (words.Count > 0)
        {
            changes.Add($"Words changed on page(s) {string.Join(", ", words)}");
        }

        if (locked.Count > 0)
        {
            changes.Add($"Locked page(s) {string.Join(", ", locked)}");
        }

        if (removed.Count > 0)
        {
            changes.Add($"Removed page(s) {string.Join(", ", removed)}");
        }

        if (older.CoverPageNumber != newer.CoverPageNumber || older.CoverArtAssetId != newer.CoverArtAssetId || older.CoverColour != newer.CoverColour || older.BackCoverText != newer.BackCoverText || older.HelpsKids != newer.HelpsKids)
        {
            changes.Add("Cover changed");
        }

        if (older.PrintableWordsJson != newer.PrintableWordsJson)
        {
            changes.Add("Words of the printable PDF changed");
        }

        if (changes.Count == 0)
        {
            changes.Add("Same pages and cover");
        }

        return changes;
    }
}
