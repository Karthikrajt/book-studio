using BookStudio.Core.Books;
using BookStudio.Core.Comics;

namespace BookStudio.Core.Stories;

/// <summary>A page's words as separate lines, so the AI can rewrite the words and nothing else (Phase 23): a picture
/// story page is one line, a collection page one line for each paragraph, and a comic page one line for each caption and
/// bubble. A comic's scenes, layout, speakers and sound words never change.</summary>
public static class StoryWords
{
    public static List<string> Lines(Page page)
    {
        if (ComicPageSpec.Parse(page.Text) is { } comic)
        {
            return comic.Panels.SelectMany(p => (string.IsNullOrWhiteSpace(p.Narration) ? [] : new[] { p.Narration }).Concat(p.Bubbles.Select(b => b.Words))).ToList();
        }

        return page.StoryNumber is null
            ? [page.Text.ReplaceLineEndings(" ").Trim()]
            : [.. page.Text.ReplaceLineEndings("\n").Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];
    }

    /// <summary>The page as shown to the AI: its lines numbered, with who speaks in a comic.</summary>
    public static string Describe(Page page)
    {
        var labels = ComicPageSpec.Parse(page.Text) is { } comic
            ? comic.Panels.SelectMany((p, i) => (string.IsNullOrWhiteSpace(p.Narration) ? [] : new[] { $"panel {i + 1}, caption" }).Concat(p.Bubbles.Select(b => $"panel {i + 1}, {b.Speaker} says"))).ToList()
            : null;
        var lines = Lines(page).Select((line, i) => labels is null ? $"  {i + 1}. {line}" : $"  {i + 1}. ({labels[i]}) {line}");
        return $"Page {page.Number}:\n{string.Join("\n", lines)}";
    }

    /// <summary>What is wrong with new lines for a page, in plain words, or null.</summary>
    public static string? Problem(Page page, IReadOnlyList<string> lines)
    {
        if (lines.Count == 0 || lines.Any(string.IsNullOrWhiteSpace))
        {
            return $"page {page.Number} has an empty line";
        }

        var now = Lines(page).Count;
        return page.StoryNumber is null && lines.Count != now ? $"page {page.Number} must keep exactly {now} line(s), not {lines.Count}" : null;
    }

    /// <summary>The page's text with <paramref name="lines"/> in place of its words. Call <see cref="Problem"/> first.</summary>
    public static string Replace(Page page, IReadOnlyList<string> lines)
    {
        if (ComicPageSpec.Parse(page.Text) is not { } comic)
        {
            return string.Join("\n\n", lines.Select(l => l.Trim()));
        }

        var next = 0;
        return (comic with
        {
            Panels = comic.Panels.Select(p => p with
            {
                Narration = string.IsNullOrWhiteSpace(p.Narration) ? p.Narration : lines[next++].Trim(),
                Bubbles = p.Bubbles.Select(b => b with { Words = lines[next++].Trim() }).ToList(),
            }).ToList(),
        }).ToJson();
    }
}
