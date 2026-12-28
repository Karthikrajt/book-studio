using System.Text.Json.Serialization;

namespace BookStudio.Core.Things;

/// <summary>Something to draw or to put in a story, from <c>data/thing-library/things.json</c>: an animal, a flower, a country,
/// a flag, a national leader and so on.</summary>
public sealed record LibraryThing
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    [JsonPropertyName("other_names")] public IReadOnlyList<string> OtherNames { get; init; } = [];
    public string Group { get; init; } = "";
    public string Kind { get; init; } = "";
    public string Look { get; init; } = "";

    /// <summary>One short, true sentence for the page.</summary>
    public string Fact { get; init; } = "";
    public string Source { get; init; } = "";

    /// <summary>In how many languages Wikipedia has an article: a measure of how well known it is.</summary>
    public int Languages { get; init; }

    /// <summary>The capital of a country.</summary>
    public string? Capital { get; init; }

    /// <summary>The country code of a flag, whose page the app has ready.</summary>
    public string? Flag { get; init; }

    /// <summary>The year a real person was born; negative before Christ.</summary>
    public int? Born { get; init; }

    /// <summary>The year a real person died. Null for everything else.</summary>
    public int? Died { get; init; }

    [JsonIgnore] public bool IsPerson => Died is not null;
    [JsonIgnore] public bool IsFlag => Flag is not null;
    [JsonIgnore] public bool IsCountry => Capital is not null;
}
