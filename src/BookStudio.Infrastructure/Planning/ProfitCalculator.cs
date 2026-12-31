using BookStudio.Core.Books;
using BookStudio.Core.Comics;
using BookStudio.Core.Common;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Layout;
using BookStudio.Infrastructure.Listings;
using BookStudio.Infrastructure.Settings;
using Microsoft.Extensions.Options;

namespace BookStudio.Infrastructure.Planning;

/// <summary>One product of a book and what a copy earns. <see cref="Profit"/> is null when it can't be known.</summary>
public sealed record ProductProfit(Store Store, BookFormat Format, decimal PriceUsd, SaleProfit? Profit);

/// <summary>What a copy of a book earns in each store, from the store fees in configuration and the prices in
/// Settings. No AI is involved.</summary>
public sealed class ProfitCalculator(
    IOptions<StoreRulesOptions> stores,
    IOptions<AiOptions> ai,
    BookDefaultsStore defaults,
    BookStudio.Infrastructure.Publishing.GumroadConnection gumroad,
    IFileStore files)
{
    /// <summary>The products a kind of book is sold as, at the prices in Settings.</summary>
    public async Task<IReadOnlyList<ProductProfit>> ForTypeAsync(BookType type, int count, string? storyKind = null, CancellationToken cancellationToken = default)
    {
        var settings = await defaults.GetAsync(cancellationToken);
        // A learning book's parts fix all its pages, the answers too.
        var pages = BookStudio.Core.Activities.MadeBook.Of(type, storyKind) == BookStudio.Core.Activities.MadeBookKind.Learning
            ? BookStudio.Core.Activities.LearningRules.PrintedPages(BookStudio.Core.Activities.LearningRules.Parts(storyKind))
            : PlannedPages(type, count, BookStudio.Core.Activities.MadeBook.BlankBacks(type, storyKind, settings.BlankBacks));
        var onGumroad = await gumroad.TokenAsync(cancellationToken) is not null;
        return [.. ListingBuilder.Products(settings, type, [], [], storyKind)
            .Where(p => stores.Value.Rules.Any(r => r.Store == p.Store && (r.Formats.Count == 0 || r.Formats.Contains(p.Format))))
            .Where(p => p.Store != Store.Gumroad || onGumroad)
            .Select(p => new ProductProfit(p.Store, p.Format, p.Price, Calculate(p.Store, p.Format, p.Price, type, pages)))];
    }

    /// <summary>One product at any price, such as the one being typed at Gate 3.</summary>
    public SaleProfit? Calculate(Store store, BookFormat format, decimal priceUsd, BookType type, int? interiorPages) =>
        SaleProfit.For(stores.Value.For(store), format, priceUsd, interiorPages, colour: BookTypes.IsStory(type) || type == BookType.ColourByExample, ai.Value.UsdToInr,
            standardColour: type == BookType.ColourByExample && interiorPages is { } pages && ColourExample.StandardColour(pages));

    /// <summary>The printed page count of a finished book: counted in its print file, or null before there is one.</summary>
    public async Task<int?> PrintedPagesAsync(BookVersion? version, CancellationToken cancellationToken = default) =>
        version?.InteriorPdfPath is { } path && files.Exists(path)
            ? PdfInspector.Read(await files.ReadAsync(path, cancellationToken)).PageCount
            : null;

    /// <summary>The page count a book will be printed with, or null for a story collection, whose length depends on
    /// its stories.</summary>
    public static int? PlannedPages(BookType type, int count, bool blankBacks) => type switch
    {
        BookType.StoryCollection => null,
        BookType.PictureStory => StoryRules.InteriorPages(count),
        BookType.Comic => ComicRules.InteriorPages(count),
        BookType.ColourByExample => ColourExample.InteriorPages(count),
        _ => PrintSpec.InteriorPages(count, blankBacks),
    };
}
