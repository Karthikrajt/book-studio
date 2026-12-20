using System.IO.Compression;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Listings;
using BookStudio.Infrastructure.Publishing;
using BookStudio.Tests.Support;

namespace BookStudio.Tests.Publishing;

/// <summary>Phase 9: store listing limits from configuration and the publishing package.</summary>
public sealed class PublishingPackageTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    private static readonly StoreRule Kdp = new()
    {
        Store = Store.Kdp,
        Listing = new ListingLimits { MaxTitleLength = 200, Keywords = 7, ExactKeywords = true, MaxKeywordLength = 50, MaxDescriptionLength = 4000, MinPrice = 0.99m, MaxPrice = 250 },
    };

    private static Listing Good() => new()
    {
        Store = Store.Kdp, Title = "Farm Friends", Description = "Cows and hens.", Price = 7.99m,
        Keywords = ["a", "b", "c", "d", "e", "f", "g"],
    };

    [Fact]
    public void A_listing_within_the_limits_has_no_problems() => Assert.Empty(ListingRules.Problems(Good(), Kdp));

    [Fact]
    public void Each_broken_limit_is_named()
    {
        var listing = Good();
        listing.Keywords = ["a", new string('k', 60)];
        listing.Description = new string('d', 4001);
        listing.Price = 0.5m;
        var problems = ListingRules.Problems(listing, Kdp);
        Assert.Contains(problems, p => p.Contains("exactly 7", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("60 characters", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("description", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("minimum", StringComparison.Ordinal));
    }

    [Fact]
    public void Keywords_are_fitted_to_the_store()
    {
        var fitted = ListingBuilder.FitKeywords(["cute farm animal colouring pages", "Cows", "cows", "hens"], new ListingLimits { Keywords = 2, MaxKeywordLength = 20 });
        Assert.Equal(["cute farm animal", "Cows"], fitted);
    }

    [Fact]
    public async Task The_package_is_made_only_after_the_three_gates()
    {
        await using var services = new TestServices(database);
        var bookId = await TestBooks.DraftAsync(services);
        using (var scope = services.Scope())
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => services.Get<PublishingPackage>(scope).BuildAsync(bookId, Store.Kdp));
            await services.Get<BookWorkflow>(scope).ApproveDraftAsync(bookId, "owner", null);
            await services.Get<ListingBuilder>(scope).BuildAsync(bookId);
        }

        using (var scope = services.Scope())
        {
            await services.Get<BookWorkflow>(scope).ApproveListingAsync(bookId, "owner", null);
        }

        using (var scope = services.Scope())
        {
            var (name, zip) = await services.Get<PublishingPackage>(scope).BuildAsync(bookId, Store.Kdp);
            Assert.EndsWith("-kdp-package.zip", name);
            using var archive = new ZipArchive(new MemoryStream(zip));
            var names = archive.Entries.Select(e => e.Name).ToList();
            Assert.Contains(names, n => n.EndsWith("-interior.pdf", StringComparison.Ordinal));
            Assert.Contains(names, n => n.EndsWith("-cover.pdf", StringComparison.Ordinal));
            using var reader = new StreamReader(archive.GetEntry("listing.txt")!.Open());
            Assert.Contains("AI disclosure", await reader.ReadToEndAsync());
            Assert.NotNull(archive.GetEntry("checklist.txt"));
        }
    }
}
