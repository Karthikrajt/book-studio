using BookStudio.Core.Publishing;

namespace BookStudio.Infrastructure.Books;

/// <summary>Book and store defaults ("Books" section). Store rules come from the "Stores" section.</summary>
public sealed class BookStudioOptions
{
    /// <summary>The owner's brand, printed on every book.</summary>
    public string DefaultPenName { get; set; } = "Dhi-Ruv’s Adventure";

    /// <summary>The stand-in pen name used before the brand was known; saved settings and unpublished books with it are moved to the brand.</summary>
    public const string OldPlaceholderPenName = "Little Lotus Books";

    /// <summary>Starting prices per store and format, in the store's currency.</summary>
    public decimal KdpPaperbackPriceUsd { get; set; } = 6.99m;
    public decimal EtsyPrintablePriceUsd { get; set; } = 3.00m;

    /// <summary>The AI-disclosure answers every new listing starts with. The owner checks them at Gate 3.</summary>
    public AiDisclosure DefaultDisclosure { get; set; } = new()
    {
        Text = AiUse.AiGeneratedWithEdits,
        Images = AiUse.AiGenerated,
        Translation = AiUse.None,
        Tools = "AI text and image models",
        Statement = "The pictures in this book were made with AI image tools, then chosen, checked and arranged by the author.",
    };

    /// <summary>The words and names checked for children's safety; empty means the built-in lists.</summary>
    public List<string> BlockedNames { get; set; } = [];
    public List<string> BlockedWords { get; set; } = [];
}

/// <summary>All store rules from configuration.</summary>
public sealed class StoreRulesOptions
{
    public List<StoreRule> Rules { get; set; } = [];

    public StoreRule For(Store store) => Rules.FirstOrDefault(r => r.Store == store) ?? new StoreRule { Store = store };
}
