using System.Text.Json;
using System.Text.Json.Serialization;

namespace BookStudio.Core.Comics;

/// <summary>The kind of a speech bubble: what it looks like.</summary>
public enum BubbleKind
{
    /// <summary>A white rounded bubble with a pointed tail.</summary>
    Talk,

    /// <summary>A cloud with little circles leading to the thinker.</summary>
    Think,

    /// <summary>A spiky bubble for shouting.</summary>
    Shout,
}

/// <summary>One speech bubble: who says it, the words (lettered by the app, never painted by the AI), where the
/// speaker stands in the picture and, when the owner moved it, where the bubble goes.</summary>
public sealed record ComicBubble
{
    public string Speaker { get; init; } = "";

    public string Words { get; init; } = "";

    public BubbleKind Kind { get; init; } = BubbleKind.Talk;

    /// <summary>Where the speaker stands in the scene: left, centre or right (the picture prompt asks for it).</summary>
    public string Side { get; init; } = ComicRules.Left;

    /// <summary>One of <see cref="ComicRules.Places"/> when the owner moved the bubble; null places it by itself.</summary>
    public string? Place { get; init; }
}

/// <summary>One panel: the scene for the picture, an optional narration box, the bubbles in reading order and an
/// optional sound word.</summary>
public sealed record ComicPanel
{
    public string Scene { get; init; } = "";

    public string? Narration { get; init; }

    public List<ComicBubble> Bubbles { get; init; } = [];

    /// <summary>A short sound word such as "SPLASH!", or null.</summary>
    public string? Sound { get; init; }

    /// <summary>A picture drawn for this panel alone (a Gate 2 panel redraw or the owner's upload); null uses the
    /// panel cut from the page picture.</summary>
    public Guid? PictureAssetId { get; init; }
}

/// <summary>A comic page, kept in the page's <c>Text</c> as JSON (as activity pages are), so it is copied with every
/// version: the panel layout and the panels.</summary>
public sealed record ComicPageSpec
{
    public string Layout { get; init; } = ComicLayouts.ThreeRows;

    public List<ComicPanel> Panels { get; init; } = [];

    /// <summary>The panel to redraw alone at the next redo (1-based), or null for the whole page.</summary>
    public int? RedoPanel { get; init; }

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    /// <summary>The spec in a page's text, or null when the page isn't a comic page.</summary>
    public static ComicPageSpec? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || !text.TrimStart().StartsWith('{'))
        {
            return null;
        }

        try
        {
            var spec = JsonSerializer.Deserialize<ComicPageSpec>(text, Options);
            return spec is { Panels.Count: > 0 } ? spec : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>All the words a reader sees on the page, in reading order: narration, bubbles and sound words.</summary>
    public IEnumerable<string> AllWords() => Panels.SelectMany(p =>
        new[] { p.Narration }.Concat(p.Bubbles.Select(b => (string?)b.Words)).Append(p.Sound)
            .Where(w => !string.IsNullOrWhiteSpace(w))
            .Select(w => w!.Trim()));

    /// <summary>Every piece of words in a fixed order (per panel: narration, bubbles, sound word; empty ones left
    /// out), for translation. <see cref="WithTexts"/> puts the same number back in the same places.</summary>
    public IReadOnlyList<string> Texts() => Panels.SelectMany(p =>
        new[] { p.Narration }.Concat(p.Bubbles.Select(b => (string?)b.Words)).Append(p.Sound))
        .Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t!).ToList();

    /// <summary>The page with its words replaced, in the order <see cref="Texts"/> gives them.</summary>
    public ComicPageSpec WithTexts(IReadOnlyList<string> texts)
    {
        var i = 0;
        string? Next(string? old) =>
            string.IsNullOrWhiteSpace(old) ? old : i < texts.Count && texts[i++].Trim() is { Length: > 0 } value ? value : old;

        var panels = Panels.Select(p =>
        {
            var narration = Next(p.Narration);
            var bubbles = p.Bubbles.Select(b => b with { Words = Next(b.Words) ?? b.Words }).ToList();
            var sound = Next(p.Sound);
            return p with { Narration = narration, Bubbles = bubbles, Sound = sound };
        }).ToList();
        return this with { Panels = panels };
    }

    /// <summary>The page's scenes joined, for the page's subject and the checks.</summary>
    public string Scenes() => string.Join(" ", Panels.Select((p, i) => $"Panel {i + 1}: {p.Scene.Trim().TrimEnd('.')}."));

    /// <summary>A plain-text version of the page for screens and safety checks.</summary>
    public string PlainText() => string.Join("\n", Panels.SelectMany(p =>
        new[] { p.Narration is { Length: > 0 } n ? $"[{n}]" : null }
            .Concat(p.Bubbles.Select(b => $"{b.Speaker}: {b.Words}"))
            .Append(p.Sound is { Length: > 0 } s ? s : null)
            .OfType<string>()));
}
