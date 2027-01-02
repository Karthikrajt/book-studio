using BookStudio.Core.Books;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Listings;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Settings;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Tests.Books;

/// <summary>Book defaults, prices, disclosure and printed wording come from Settings, not from code.</summary>
public sealed class BookDefaultsTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    [Fact]
    public async Task Before_the_first_save_the_defaults_come_from_configuration()
    {
        await using var services = new TestServices(database);
        using var scope = services.Scope();
        var defaults = await services.Get<BookDefaultsStore>(scope).GetAsync();
        Assert.Equal("Dhi-Ruv’s Adventure", defaults.PenName);
        Assert.Equal(6.99m, defaults.KdpPaperbackPriceUsd);
        Assert.False(string.IsNullOrWhiteSpace(defaults.Disclosure.Statement));
        Assert.Equal("12 original pictures about cows, each on its own page with a blank back. Thick, clear outlines and big spaces make colouring easy and fun.",
            defaults.BackCoverText(12, "cows", "3-6"));
        Assert.Equal(["12 original pictures, each on its own page", "Big 8.5 × 11 inch pages", "Thick, clear lines for little hands", "Made for ages 3-6"],
            defaults.BackBulletsFor(12, "cows", "3-6"));
        Assert.Contains("6 lines", (defaults with { BackBullets = Enumerable.Repeat("x", 7).ToList() }).Problem());
    }

    [Fact]
    public async Task Saved_defaults_are_used_for_new_books_listings_and_layout()
    {
        await using var services = new TestServices(database);
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SeedAsync();
            var store = services.Get<BookDefaultsStore>(scope);
            var defaults = await store.GetAsync();
            defaults.PenName = "Sunny Lotus Press";
            defaults.KdpPaperbackPriceUsd = 7.49m;
            defaults.EtsyPrintablePriceUsd = 2.50m;
            defaults.EtsyDownloadNote = "Instant download, nothing is posted.";
            defaults.Disclosure.Statement = "Pictures made with AI, picked by hand.";
            defaults.BackCoverTemplate = "{count} pages of {theme} for ages {ageRange}.";
            defaults.Texts.ClosingHeading = "Great job!";
            Assert.Null(await store.SaveAsync(defaults));
        }

        Guid bookId;
        using (var scope = services.Scope())
        {
            var book = await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
                new NewIdea(BookType.Colouring, "Farm animals", "", "farm animals", "3-6", 10, null, null), "owner");
            bookId = book.Id;
            Assert.Equal("Sunny Lotus Press", book.PenName);
            await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(bookId, null);
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(bookId, "owner", null);
            await services.Get<ColouringGenerator>(scope).GenerateAsync(bookId);
            await services.Get<BookWorkflow>(scope).ApproveDraftAsync(bookId, "owner", null);
            await services.Get<ListingBuilder>(scope).BuildAsync(bookId);
        }

        using (var scope = services.Scope())
        {
            var listings = await services.Db(scope).Listings.Where(l => l.BookId == bookId).ToListAsync();
            Assert.Equal(7.49m, listings.Single(l => l.Store == Store.Kdp).Price);
            var etsy = listings.Single(l => l.Store == Store.Etsy);
            Assert.Equal(2.50m, etsy.Price);
            Assert.Contains("Instant download, nothing is posted.", etsy.Description);
            Assert.Equal("Pictures made with AI, picked by hand.", etsy.AiDisclosure.Statement);
        }
    }

    [Fact]
    public async Task Settings_saved_before_the_tiger_sample_get_its_heading_and_licence_unless_the_owner_changed_them()
    {
        await using var services = new TestServices(database);
        using var scope = services.Scope();
        var (store, settings) = (services.Get<BookDefaultsStore>(scope), services.Get<AppSettings>(scope));
        foreach (var (heading, expected) in new[] { (BookTexts.FirstPageHeading, "{name}"), ("Meet the {name}", "Meet the {name}") })
        {
            var old = new BookDefaults { Revision = 3, Texts = new BookTexts { PageHeading = heading, PrintableLicence = BookTexts.FirstPrintableLicence } };
            await settings.SetAsync(BookDefaultsStore.Key, System.Text.Json.JsonSerializer.Serialize(old, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)));
            await settings.SaveAsync();
            var texts = (await store.GetAsync()).Texts;
            Assert.Equal(expected, texts.PageHeading);
            Assert.Equal(new BookTexts().PrintableLicence, texts.PrintableLicence);
        }

        await store.ResetAsync();
    }

    [Fact]
    public async Task Bad_values_are_refused_and_reset_goes_back_to_the_start()
    {
        await using var services = new TestServices(database);
        using var scope = services.Scope();
        var store = services.Get<BookDefaultsStore>(scope);
        var defaults = await store.GetAsync();

        defaults.PageCount = 500;
        Assert.NotNull(await store.SaveAsync(defaults));
        defaults.PageCount = 20;
        defaults.KdpPaperbackPriceUsd = 0;
        Assert.NotNull(await store.SaveAsync(defaults));
        defaults.KdpPaperbackPriceUsd = 5;
        defaults.PenName = " ";
        Assert.NotNull(await store.SaveAsync(defaults));

        defaults.PenName = "Lotus";
        defaults.QuickPrompts = ["  bigger ", "", "bigger", "simpler"];
        Assert.Null(await store.SaveAsync(defaults));
        var saved = await store.GetAsync();
        Assert.Equal(["bigger", "simpler"], saved.QuickPrompts);
        Assert.Equal(20, saved.PageCount);

        // The old stand-in name, if it was saved, gives way to the brand.
        defaults.PenName = "Little Lotus Books";
        Assert.Null(await store.SaveAsync(defaults));
        Assert.Equal("Dhi-Ruv’s Adventure", (await store.GetAsync()).PenName);

        await store.ResetAsync();
        Assert.Equal("Dhi-Ruv’s Adventure", (await store.GetAsync()).PenName);
    }

    [Fact]
    public async Task The_automatic_redraw_note_is_a_versioned_prompt()
    {
        await using var services = new TestServices(database);
        using var scope = services.Scope();
        var library = services.Get<PromptLibrary>(scope);
        await library.SeedAsync();
        var note = await library.GetAsync("colouring.auto-redraw");
        Assert.Equal(1, note.Version);
        Assert.Equal("Automatic redraw note", PromptLibrary.Describe("colouring.auto-redraw").Name);
        await library.SaveNewVersionAsync("colouring.auto-redraw", "Simpler please.", "test");
        Assert.Equal(2, (await library.HistoryAsync("colouring.auto-redraw")).First().Version);
    }
}
