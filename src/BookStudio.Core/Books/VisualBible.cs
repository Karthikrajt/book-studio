using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BookStudio.Core.Books;

/// <summary>The written look of a book, agreed at Gate 1 and sent with every picture so the pages and the cover
/// stay alike. Stored as JSON on <see cref="BookVersion.VisualBibleJson"/>, so it is versioned with the book.</summary>
public sealed record VisualBible
{
    public const int MaxJsonLength = 8000;

    /// <summary>The drawing style in a sentence or two, such as "cute rounded cartoon, chunky shapes".</summary>
    public string Style { get; init; } = "";

    /// <summary>Outline weight, how much detail and how much white space.</summary>
    public string LineRules { get; init; } = "";

    /// <summary>How busy the backgrounds are and what kind of places they show.</summary>
    public string Backgrounds { get; init; } = "";

    /// <summary>The cover's colours. Colouring pages stay black and white, so pages never get these.</summary>
    public List<BibleColour> Palette { get; init; } = [];

    /// <summary>The cover's light, such as "warm morning light".</summary>
    public string Lighting { get; init; } = "";

    public List<BibleCharacter> Characters { get; init; } = [];

    /// <summary>Short rules every picture follows.</summary>
    public List<string> Rules { get; init; } = [];

    /// <summary>Things no picture may show.</summary>
    public List<string> Avoid { get; init; } = [];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    /// <summary>Reads a stored or AI-written bible. Null when there is none or it can't be read.</summary>
    public static VisualBible? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<VisualBible>(json, Json)?.Tidy();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    /// <summary>The same bible with the brand's own heroes as its only characters, word for word.</summary>
    public VisualBible WithBrandHeroes(string heroes) =>
        string.IsNullOrWhiteSpace(heroes) ? this : this with { Characters = [new BibleCharacter { Name = "The brand's heroes", Look = heroes.Trim() }] };

    /// <summary>The bible without its characters, for a page that shows only the theme.</summary>
    public VisualBible WithoutCharacters() => this with { Characters = [] };

    /// <summary>The words added to a picture prompt. Pages get no palette or lighting (they are black and white
    /// line art); the cover gets both.</summary>
    public string PromptText(bool forCover)
    {
        var text = new StringBuilder("Visual bible for this book. ");
        Add(text, "Style", Style);
        if (!forCover)
        {
            Add(text, "Lines", LineRules);
        }

        Add(text, "Backgrounds", Backgrounds);
        if (forCover)
        {
            Add(text, "Colours", string.Join(", ", Palette.Select(c => string.IsNullOrWhiteSpace(c.Hex) ? c.Name : $"{c.Name} ({c.Hex})")));
            Add(text, "Light", Lighting);
        }

        Add(text, "Characters", string.Join(" ", Characters.Select(c => string.IsNullOrWhiteSpace(c.Name) ? c.Look : $"{c.Name}: {c.Look}")));
        Add(text, "Rules", string.Join("; ", Rules));
        Add(text, "Never show", string.Join("; ", Avoid));
        return text.ToString().Trim();
    }

    /// <summary>Every word in the bible, for the safety word list.</summary>
    public string AllText() => string.Join(" ",
        new[] { Style, LineRules, Backgrounds, Lighting }
            .Concat(Palette.Select(c => c.Name))
            .Concat(Characters.SelectMany(c => new[] { c.Name, c.Look }))
            .Concat(Rules)
            .Where(t => !string.IsNullOrWhiteSpace(t)));

    private static void Add(StringBuilder text, string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            var trimmed = value.Trim();
            text.Append(label).Append(": ").Append(trimmed);
            if (!trimmed.EndsWith('.'))
            {
                text.Append('.');
            }

            text.Append(' ');
        }
    }

    /// <summary>Trims every field, drops empty entries and keeps lists to a sensible size.</summary>
    private VisualBible Tidy() => this with
    {
        Style = Clip(Style, 400),
        LineRules = Clip(LineRules, 400),
        Backgrounds = Clip(Backgrounds, 400),
        Lighting = Clip(Lighting, 200),
        Palette = (Palette ?? []).Where(c => !string.IsNullOrWhiteSpace(c?.Name)).Take(8)
            .Select(c => new BibleColour { Name = Clip(c.Name, 40), Hex = HexOrEmpty(c.Hex) }).ToList(),
        Characters = (Characters ?? []).Where(c => !string.IsNullOrWhiteSpace(c?.Look)).Take(4)
            .Select(c => new BibleCharacter { Name = Clip(c.Name, 60), Look = Clip(c.Look, BookVersion.MaxHeroLength) }).ToList(),
        Rules = Lines(Rules),
        Avoid = Lines(Avoid),
    };

    private static List<string> Lines(List<string>? lines) =>
        (lines ?? []).Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => Clip(l, 160)).Take(8).ToList();

    private static string Clip(string? text, int max)
    {
        var trimmed = (text ?? "").Trim();
        return trimmed.Length <= max ? trimmed : trimmed[..max].TrimEnd();
    }

    private static string HexOrEmpty(string? hex)
    {
        var value = (hex ?? "").Trim();
        return System.Text.RegularExpressions.Regex.IsMatch(value, "^#[0-9A-Fa-f]{6}$") ? value.ToUpperInvariant() : "";
    }
}

public sealed record BibleColour
{
    public string Name { get; init; } = "";

    /// <summary>"#RRGGBB", or empty when the AI gave none.</summary>
    public string Hex { get; init; } = "";
}

public sealed record BibleCharacter
{
    public string Name { get; init; } = "";
    public string Look { get; init; } = "";
}
