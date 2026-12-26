using System.Text.Json.Serialization;

namespace BookStudio.Core.Characters;

/// <summary>One character of an old tale, from <c>data/character-library/master_characters.json</c>. The texts are research
/// notes; <see cref="ReadyToUse"/> says whether the character may star in a book.</summary>
public sealed record ClassicCharacter
{
    [JsonPropertyName("character_id")] public string Id { get; init; } = "";
    [JsonPropertyName("character_name")] public string Name { get; init; } = "";
    [JsonPropertyName("alternative_names")] public IReadOnlyList<string> OtherNames { get; init; } = [];
    [JsonPropertyName("original_story_title")] public string Story { get; init; } = "";
    [JsonPropertyName("original_author")] public string Author { get; init; } = "";
    [JsonPropertyName("publication_year")] public string Year { get; init; } = "";
    [JsonPropertyName("country_of_origin")] public string Country { get; init; } = "";
    [JsonPropertyName("cultural_origin")] public string Culture { get; init; } = "";
    public string Category { get; init; } = "";
    public string Subcategory { get; init; } = "";
    [JsonPropertyName("character_type")] public string Kind { get; init; } = "";
    public string Species { get; init; } = "";
    public string Gender { get; init; } = "";
    [JsonPropertyName("age_group")] public string AgeGroup { get; init; } = "";
    public IReadOnlyList<string> Personality { get; init; } = [];
    [JsonPropertyName("physical_appearance")] public string Look { get; init; } = "";
    public string Clothing { get; init; } = "";
    public IReadOnlyList<string> Accessories { get; init; } = [];
    public IReadOnlyList<string> Abilities { get; init; } = [];
    public IReadOnlyList<string> Weaknesses { get; init; } = [];
    [JsonPropertyName("story_role")] public string Role { get; init; } = "";
    [JsonPropertyName("famous_relationships")] public IReadOnlyList<string> Relationships { get; init; } = [];
    [JsonPropertyName("associated_characters")] public IReadOnlyList<string> Companions { get; init; } = [];
    [JsonPropertyName("famous_story_summary")] public string Summary { get; init; } = "";
    [JsonPropertyName("educational_value")] public string Lesson { get; init; } = "";
    [JsonPropertyName("suitable_age_range")] public string AgeRange { get; init; } = "";
    [JsonPropertyName("popularity_level")] public string Popularity { get; init; } = "";
    [JsonPropertyName("source_reference")] public string Source { get; init; } = "";
    [JsonPropertyName("copyright_status")] public string Copyright { get; init; } = "";
    [JsonPropertyName("copyright_notes")] public string CopyrightNotes { get; init; } = "";
    [JsonPropertyName("commercial_usage_eligibility")] public string Eligibility { get; init; } = "";
    [JsonPropertyName("verification_status")] public string Checked { get; init; } = "";
    [JsonPropertyName("illustration_prompt")] public string DrawingWords { get; init; } = "";

    /// <summary>Public domain or traditional folklore, with the source on record.</summary>
    [JsonPropertyName("ready_to_use")] public bool ReadyToUse { get; init; }

    /// <summary>The original tale is dark, so the writer must soften it.</summary>
    [JsonPropertyName("gentle_retelling")] public bool NeedsGentleRetelling { get; init; }

    /// <summary>The tales are about somebody who really lived long ago.</summary>
    [JsonPropertyName("real_person")] public bool RealPerson { get; init; }

    /// <summary>A god or another sacred figure, told with respect.</summary>
    [JsonPropertyName("sacred_figure")] public bool Sacred { get; init; }
}
