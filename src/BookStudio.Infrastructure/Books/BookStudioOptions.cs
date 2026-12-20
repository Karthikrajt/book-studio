using BookStudio.Core.Publishing;

namespace BookStudio.Infrastructure.Books;

/// <summary>Book and store defaults ("Books" section). Store rules come from the "Stores" section.</summary>
public sealed class BookStudioOptions
{
    public string DefaultPenName { get; set; } = "Little Lotus Books";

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
