using BookStudio.Core.Ai;

namespace BookStudio.Infrastructure.Ai;

/// <summary>Facts about a family of drawing models: what it can do and its token prices. They are configuration
/// ("Ai:OpenAi:ImageModels"), because providers change them; <see cref="Defaults"/> is used when none are set.</summary>
public sealed class ImageModelFacts
{
    /// <summary>The start of the model names this is about, such as "gpt-image-2.6".</summary>
    public string Prefix { get; set; } = "";
    public int MaxReferences { get; set; }
    public bool CustomSizes { get; set; }
    public int MaxEdge { get; set; } = 1536;

    /// <summary>US dollars per million tokens, used to turn the provider's own usage figures into the real cost of
    /// a picture. 0 when unknown: the list price for each picture is then recorded.</summary>
    public decimal TextInputUsdPerMillion { get; set; }
    public decimal ImageInputUsdPerMillion { get; set; }
    public decimal ImageOutputUsdPerMillion { get; set; }

    /// <summary>From developers.openai.com (pricing and image edit pages), read on 23 December 2026.</summary>
    public static readonly IReadOnlyList<ImageModelFacts> Defaults =
    [
        new() { Prefix = "gpt-image-2.6", MaxReferences = 16, CustomSizes = true, MaxEdge = 3840, TextInputUsdPerMillion = 5m, ImageInputUsdPerMillion = 8m, ImageOutputUsdPerMillion = 30m },
        new() { Prefix = "dall-e", MaxReferences = 0 },
    ];

    public ImageCapabilities Capabilities => new(true, MaxReferences, CustomSizes, MaxEdge);
}
