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

    /// <summary>Which of the <see cref="Lines"/> are a comic's captions, from 0. Empty for other pages.</summary>
    public static HashSet<int> Captions(Page page)
    {
        var captions = new HashSet<int>();
        var line = 0;
        foreach (var panel in ComicPageSpec.Parse(page.Text)?.Panels ?? [])
        {
            if (!string.IsNullOrWhiteSpace(panel.Narration))
            {
                captions.Add(line++);
            }

            line += panel.Bubbles.Count;
        }

        return captions;
    }

    /// <summary>What the page's picture shows, whole: a comic page's subject is a shortened copy of its panels.</summary>
    public static string Scene(Page page) => ComicPageSpec.Parse(page.Text)?.Scenes() ?? page.Subject;

    /// <summary>The page's picture descriptions, one for each panel of a comic page.</summary>
    public static List<string> Scenes(Page page) => ComicPageSpec.Parse(page.Text)?.Panels.Select(p => p.Scene).ToList() ?? [page.Subject];

    /// <summary>The page's words as the owner reads them.</summary>
    public static string Plain(Page page) => ComicPageSpec.Parse(page.Text)?.PlainText() ?? page.Text;

    /// <summary>The page's text with the words of <paramref name="earlier"/>, an earlier text of the same page. A comic
    /// keeps its scenes, layout and pictures and gets the captions, bubbles and sound words back. Null when they don't
    /// fit the page as it is now.</summary>
    public static string? WithWordsOf(Page page, string earlier)
    {
        var (now, before) = (ComicPageSpec.Parse(page.Text), ComicPageSpec.Parse(earlier));
        if (now is null || before is null)
        {
            return now is null && before is null ? earlier : null;
        }

        return now.Panels.Count != before.Panels.Count ? null : (now with
        {
            Panels = now.Panels.Select((p, i) => p with { Narration = before.Panels[i].Narration, Bubbles = before.Panels[i].Bubbles, Sound = before.Panels[i].Sound }).ToList(),
        }).ToJson();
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

        // A name in front of the words would be printed in the bubble, and may not be that of its speaker.
        if (ComicPageSpec.Parse(page.Text) is not null && Lines(page) is var old
            && lines.Where((l, i) => ComicRules.Label(l) is not null && ComicRules.Label(old.ElementAtOrDefault(i)) is null).FirstOrDefault() is { } labelled)
        {
            return $"page {page.Number}: a line starts with the label \"{ComicRules.Label(labelled)}:\"; write only the words, those of the speaker in its brackets";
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
