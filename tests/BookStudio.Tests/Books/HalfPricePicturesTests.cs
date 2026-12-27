using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Money;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Stories;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Books;

/// <summary>"Half-price pictures": the owner's choice for one book. Its pages are ordered, the book waits, and it goes on by
/// itself when they are drawn. Nothing is ordered or paid for twice.</summary>
public sealed class HalfPricePicturesTests : IAsyncLifetime
{
    private const decimal Price = 0.05m;
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    /// <summary>A drawing service with overnight orders, and a checker that fails the pages it is told to.</summary>
    private sealed class Studio : IImageModel, IVisionModel
    {
        private readonly FakeImageModel fake = new(Price);
        private readonly FakeVisionModel eyes = new(0m);
        public List<ImageRequest> Ordered { get; } = [];
        public List<ImageRequest> DrawnNow { get; } = [];
        public PictureOrderState Answer { get; set; } = PictureOrderState.Waiting;
        public AiServiceException? OrderError { get; set; }
        public int FailChecks { get; set; }
        public string Provider => "fake";
        public string Model => "usual";
        public decimal OvernightPriceShare { get; init; } = 0.5m;
        public decimal EstimateCostUsd(ImageRequest request) => Price;
        public decimal EstimateCostUsd(VisionRequest request) => 0m;

        public Task<ImageResult> GenerateAsync(ImageRequest request, CancellationToken cancellationToken = default)
        {
            DrawnNow.Add(request);
            return fake.GenerateAsync(request, cancellationToken);
        }

        public Task<string> OrderAsync(ImageRequest request, CancellationToken cancellationToken = default)
        {
            if (OrderError is not null)
            {
                throw OrderError;
            }

            Ordered.Add(request);
            return Task.FromResult($"batch_{Ordered.Count}");
        }

        public Task<ImageOrderCheck> CheckOrderAsync(string orderId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ImageOrderCheck(Answer, Answer == PictureOrderState.Refused ? "model not supported" : null));

        public async Task<ImageResult> CollectAsync(string orderId, ImageRequest request, CancellationToken cancellationToken = default)
        {
            var result = await fake.GenerateAsync(request, cancellationToken);
            return result with { Usage = result.Usage with { CostUsd = Price * OvernightPriceShare } };
        }

        public Task<VisionResult> ReviewAsync(VisionRequest request, CancellationToken cancellationToken = default) =>
            request.PromptKey.EndsWith("vision-check", StringComparison.Ordinal) && FailChecks-- > 0
                ? Task.FromResult(new VisionResult(false, "Three arms", Model, new AiUsage(0, 0, 0, 0m), ["limbs"]))
                : eyes.ReviewAsync(request, cancellationToken);
    }

    private static async Task Step(TestServices services, Func<IServiceProvider, Task> action)
    {
        using var scope = services.Scope();
        await action(scope.ServiceProvider);
    }

    private async Task<TestServices> ServicesAsync(Studio studio)
    {
        var services = new TestServices(database, configure: s =>
        {
            s.AddScoped<IImageModel>(_ => studio);
            s.AddScoped<IVisionModel>(_ => studio);
        });
        await Step(services, sp => sp.GetRequiredService<PromptLibrary>().SeedAsync());
        return services;
    }

    private static Task GenerateAsync(TestServices services, BookType type, Guid id) => Step(services, sp =>
        BookTypes.IsStory(type) ? sp.GetRequiredService<StoryGenerator>().GenerateAsync(id) : sp.GetRequiredService<ColouringGenerator>().GenerateAsync(id));

    /// <summary>A book approved at Gate 1 with half-price pictures, just before its pages are drawn.</summary>
    private static async Task<Guid> ApprovedAsync(TestServices services, BookType type, Studio studio)
    {
        Guid id = default;
        await Step(services, async sp =>
        {
            var workflow = sp.GetRequiredService<BookWorkflow>();
            id = (await workflow.CreateIdeaAsync(new NewIdea(type, "A lost kite", "", "kites", "3-6", 12, null, null), "owner")).Id;
            await (BookTypes.IsStory(type) ? sp.GetRequiredService<StoryGenerator>().PrepareIdeaAsync(id, null) : sp.GetRequiredService<ColouringGenerator>().PrepareIdeaAsync(id, null));
            await workflow.SetHalfPriceAsync(id, true);
            await workflow.ApproveIdeaAsync(id, "owner", null);
        });
        if (BookTypes.IsStory(type))
        {
            await GenerateAsync(services, type, id);
            await Step(services, sp => sp.GetRequiredService<BookWorkflow>().ApproveStoryChartAsync(id, "owner"));
        }

        Assert.Empty(studio.Ordered);
        services.Jobs.Queued.Clear();
        return id;
    }

    private static async Task<Book> BookAsync(TestServices services, Guid id)
    {
        using var scope = services.Scope();
        return await TestBooks.LoadAsync(services, scope, id);
    }

    private static Task CheckOrdersAsync(TestServices services) => Step(services, sp => sp.GetRequiredService<PictureOrders>().CheckAsync());

    [Theory]
    [InlineData(BookType.PictureStory)]
    [InlineData(BookType.Comic)]
    [InlineData(BookType.Colouring)]
    [InlineData(BookType.Activity)]
    public async Task The_pages_are_ordered_once_and_the_book_goes_on_when_they_are_drawn(BookType type)
    {
        var studio = new Studio();
        await using var services = await ServicesAsync(studio);
        var id = await ApprovedAsync(services, type, studio);
        await GenerateAsync(services, type, id);
        var ordered = studio.Ordered.Count;
        var before = studio.DrawnNow.Count;
        Assert.True(ordered > 0);

        // Waiting is not a stop: no alert, and the note doesn't ask the owner for anything.
        var book = await BookAsync(services, id);
        Assert.Equal(BookStatus.Generating, book.Status);
        Assert.False(BookJourney.IsStopped(book.StatusNote));
        Assert.Contains($"Drawing {ordered} pictures at half price", book.StatusNote);

        // A restart, or "Try again", orders nothing more; and nothing starts while the pictures are being drawn.
        await GenerateAsync(services, type, id);
        await CheckOrdersAsync(services);
        Assert.Equal(ordered, studio.Ordered.Count);
        Assert.Empty(services.Jobs.Queued);

        studio.Answer = PictureOrderState.Ready;
        await CheckOrdersAsync(services);
        await CheckOrdersAsync(services);
        Assert.Equal(["Generate"], services.Jobs.Names);
        await GenerateAsync(services, type, id);

        book = await BookAsync(services, id);
        Assert.Equal(BookStatus.DraftReady, book.Status);
        Assert.All(book.CurrentVersion!.Pages, p => Assert.NotNull(p.ImageAssetId));
        // Only the cover was drawn at once.
        Assert.InRange(studio.DrawnNow.Count - before, 0, 1);
        using var scope = services.Scope();
        var costs = await services.Db(scope).Costs.Where(c => c.BookId == id && c.Purpose.EndsWith(AiGateway.HalfPriceMark)).ToListAsync();
        // Each page is ordered once. An activity book's puzzles come from its random id, so now and then the stand-in drawing
        // makes a puzzle that fails its check: the app orders that one redraw, and it is counted on the page.
        var redraws = costs.Count(c => c.Purpose.Contains(CostReport.AutomaticRedraw));
        Assert.Equal(ordered, costs.Count - redraws);
        Assert.Equal(book.CurrentVersion!.Pages.Sum(p => p.AutoRedoCount), redraws);
        Assert.Equal(studio.Ordered.Count, costs.Count);
        Assert.All(costs, c => Assert.Equal(Price / 2, c.AmountUsd));
        Assert.False(await services.Db(scope).Costs.AnyAsync(c => c.Purpose.EndsWith(AiGateway.ReservedMark)));
        Assert.False(await services.Db(scope).PictureOrders.AnyAsync(o => o.UsedAt == null));
    }

    [Theory]
    [InlineData(BookType.PictureStory)]
    [InlineData(BookType.Colouring)]
    public async Task A_faulty_page_is_redrawn_at_half_price_too_and_counts_one_redraw(BookType type)
    {
        var studio = new Studio { Answer = PictureOrderState.Ready };
        await using var services = await ServicesAsync(studio);
        var id = await ApprovedAsync(services, type, studio);
        studio.FailChecks = 1;
        await GenerateAsync(services, type, id);
        Assert.Equal(BookStatus.DraftReady, (await BookAsync(services, id)).Status);
        var pages = studio.Ordered.Count;

        // The same, but the redraw takes its time.
        id = await ApprovedAgainAsync();
        studio.FailChecks = 1;
        await GenerateAsync(services, type, id); // orders
        studio.Answer = PictureOrderState.Ready;
        await using (var scope = services.Provider.CreateAsyncScope())
        {
            await foreach (var order in services.Db(scope).PictureOrders.Where(o => o.UsedAt == null).AsAsyncEnumerable())
            {
                order.State = PictureOrderState.Ready;
            }

            await services.Db(scope).SaveChangesAsync();
        }

        studio.Answer = PictureOrderState.Waiting;
        await GenerateAsync(services, type, id); // collects, checks, orders the redraw
        var book = await BookAsync(services, id);
        Assert.Equal(BookStatus.Generating, book.Status);
        Assert.Contains("Redrawing 1 picture at half price", book.StatusNote);
        Assert.Equal(0, book.CurrentVersion!.Pages.Sum(p => p.AutoRedoCount));

        studio.Answer = PictureOrderState.Ready;
        await GenerateAsync(services, type, id);
        book = await BookAsync(services, id);
        Assert.Equal(BookStatus.DraftReady, book.Status);
        Assert.Equal(1, book.CurrentVersion!.Pages.Sum(p => p.AutoRedoCount));
        Assert.Equal(pages, studio.Ordered.Count);

        async Task<Guid> ApprovedAgainAsync()
        {
            studio.Answer = PictureOrderState.Waiting;
            studio.Ordered.Clear();
            return await ApprovedAsync(services, type, studio);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Refused_orders_cost_nothing_and_the_pages_are_drawn_at_the_normal_price(bool atOnce)
    {
        var studio = new Studio { OrderError = atOnce ? new AiServiceException("model not supported") { Status = 400 } : null };
        await using var services = await ServicesAsync(studio);
        var id = await ApprovedAsync(services, BookType.PictureStory, studio);
        await GenerateAsync(services, BookType.PictureStory, id);
        if (!atOnce)
        {
            studio.Answer = PictureOrderState.Refused;
            await CheckOrdersAsync(services);
            Assert.Equal(["Generate"], services.Jobs.Names);
            await GenerateAsync(services, BookType.PictureStory, id);
        }

        Assert.Equal(BookStatus.DraftReady, (await BookAsync(services, id)).Status);
        using var scope = services.Scope();
        Assert.False(await services.Db(scope).Costs.AnyAsync(c => c.Purpose.Contains(AiGateway.HalfPriceMark)));
        Assert.Single(await services.Db(scope).Alerts.Where(a => a.Message.Contains("half price (model not supported)")).ToListAsync());
    }

    [Fact]
    public async Task A_busy_service_stops_the_book_and_trying_again_orders_only_what_is_missing()
    {
        var studio = new Studio { OrderError = new AiServiceException("busy", transient: true) };
        await using var services = await ServicesAsync(studio);
        var id = await ApprovedAsync(services, BookType.PictureStory, studio);
        await GenerateAsync(services, BookType.PictureStory, id);
        Assert.True(BookJourney.IsStopped((await BookAsync(services, id)).StatusNote));
        using (var scope = services.Scope())
        {
            Assert.False(await services.Db(scope).PictureOrders.AnyAsync());
            Assert.False(await services.Db(scope).Costs.AnyAsync(c => c.Purpose.Contains(AiGateway.HalfPriceMark)));
        }

        studio.OrderError = null;
        await GenerateAsync(services, BookType.PictureStory, id);
        Assert.Equal(12, studio.Ordered.Count);
    }

    [Fact]
    public async Task An_order_cut_off_by_a_restart_keeps_its_cost_and_is_made_again()
    {
        var studio = new Studio();
        await using var services = await ServicesAsync(studio);
        var id = await ApprovedAsync(services, BookType.PictureStory, studio);
        await GenerateAsync(services, BookType.PictureStory, id);
        using var scope = services.Scope();
        var db = services.Db(scope);
        (await db.PictureOrders.FirstAsync(o => o.Purpose == "story picture page 1")).RemoteId = null;
        await db.SaveChangesAsync();

        await GenerateAsync(services, BookType.PictureStory, id);
        Assert.Equal(13, studio.Ordered.Count);
        Assert.Equal(1, await db.Costs.CountAsync(c => c.Purpose.EndsWith(AiGateway.TimedOutMark)));
    }

    [Fact]
    public async Task The_owner_chooses_at_gate_1_and_the_estimate_follows()
    {
        await using var services = await ServicesAsync(new Studio());
        Guid id = default;
        await Step(services, async sp =>
        {
            id = (await sp.GetRequiredService<BookWorkflow>().CreateIdeaAsync(new NewIdea(BookType.PictureStory, "A lost kite", "", "kites", "3-6", 12, null, null), "owner")).Id;
            await sp.GetRequiredService<StoryGenerator>().PrepareIdeaAsync(id, null);
        });
        Assert.False((await BookAsync(services, id)).HalfPricePictures);
        var normal = await EstimateAsync();
        await Step(services, sp => sp.GetRequiredService<BookWorkflow>().SetHalfPriceAsync(id, true));
        // Twelve pages with the 30% allowance for redraws, at half the price in rupees; the chart and cover stay.
        Assert.Equal(12 * 1.3m * Price / 2 * 90, normal - await EstimateAsync(), 1);

        await Step(services, sp => sp.GetRequiredService<BookWorkflow>().ApproveIdeaAsync(id, "owner", null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Step(services, sp => sp.GetRequiredService<BookWorkflow>().SetHalfPriceAsync(id, false)));

        async Task<decimal> EstimateAsync()
        {
            using var scope = services.Scope();
            return services.Get<CostEstimator>(scope).EstimateStoryBookInr(await TestBooks.LoadAsync(services, scope, id));
        }
    }

    [Fact]
    public async Task A_story_collection_has_no_half_price_pictures()
    {
        await using var services = await ServicesAsync(new Studio());
        await Step(services, async sp =>
        {
            var workflow = sp.GetRequiredService<BookWorkflow>();
            var id = (await workflow.CreateIdeaAsync(new NewIdea(BookType.StoryCollection, "Kites", "", "kites", "3-6", 5, null, null), "owner")).Id;
            await sp.GetRequiredService<CollectionGenerator>().PrepareIdeaAsync(id, null);
            await Assert.ThrowsAsync<InvalidOperationException>(() => workflow.SetHalfPriceAsync(id, true));
        });
    }

    [Fact]
    public async Task A_service_without_the_offer_draws_at_once()
    {
        var studio = new Studio { OvernightPriceShare = 1m };
        await using var services = await ServicesAsync(studio);
        var id = await ApprovedAsync(services, BookType.PictureStory, studio);
        await GenerateAsync(services, BookType.PictureStory, id);
        Assert.Equal(BookStatus.DraftReady, (await BookAsync(services, id)).Status);
    }
}
