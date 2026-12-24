namespace BookStudio.Core.Books;

/// <summary>What an automatic redraw is told (Phase 25, step 7): what was wrong, how to correct exactly that, and
/// whether the failed picture is sent along so that everything else can stay.</summary>
/// <param name="Note">The words added to the drawing prompt.</param>
/// <param name="Reason">What was wrong, in short, kept on the new picture for the owner.</param>
/// <param name="KeepTheRest">True when the fault is small: the last try is then sent as a picture to correct.</param>
public sealed record PictureCorrection(string Note, string Reason, bool KeepTheRest)
{
    /// <summary>The checks that are not about the AI's opinion, with the correction they need.</summary>
    public const string Edges = "edges";
    public const string Empty = "empty";

    /// <summary>Faults that can be put right without a new composition.</summary>
    private static readonly string[] Small = [PictureIssues.Character, PictureIssues.Anatomy, PictureIssues.Text, PictureIssues.WordsArea];

    /// <summary>Builds the correction from a page's failed picture checks.</summary>
    /// <param name="failed">The failed checks, each with the kinds of fault it means.</param>
    /// <param name="fixes">The stored corrections (<c>picture.fixes</c>): one line for each kind, "kind: what to do".</param>
    /// <param name="always">The stored note that goes with every automatic redraw.</param>
    public static PictureCorrection For(IReadOnlyList<(PageCheck Check, IReadOnlyList<string> Kinds)> failed, string fixes, string always)
    {
        var lines = fixes.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(l => l.Split(':', 2, StringSplitOptions.TrimEntries)).Where(p => p.Length == 2)
            .GroupBy(p => p[0], StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First()[1], StringComparer.OrdinalIgnoreCase);
        var kinds = failed.SelectMany(f => f.Kinds).Distinct().ToList();

        // An unsafe thing is never named to the drawing model: naming it invites it back.
        var wrong = string.Join("; ", failed.Where(f => !f.Kinds.Contains(PictureIssues.Safety)).Select(f => f.Check.Detail?.Trim().TrimEnd('.')).Where(d => !string.IsNullOrEmpty(d)));
        var parts = new[] { wrong.Length == 0 ? "" : $"This was wrong: {wrong}." }
            .Concat(kinds.Select(k => lines.GetValueOrDefault(k, "")))
            .Append(always.Trim())
            .Where(p => p.Length > 0);
        var reason = string.Join("; ", failed.Select(f => f.Check.Detail?.Trim()).Where(d => !string.IsNullOrEmpty(d)));
        return new PictureCorrection(string.Join(" ", parts), reason, kinds.Count > 0 && kinds.All(k => Small.Contains(k)));
    }
}
