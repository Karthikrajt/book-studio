using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Ai.Google;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Stories;
using BookStudio.Tests.Ai;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Books;

/// <summary>Books drawn by Google (Phase 59): the owner's choice for one book, kept from the sample to the cover, and never
/// changed by the app itself. Google is a stand-in HTTP handler here.</summary>
public sealed class GooglePicturesTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    private sealed class Google : HttpMessageHandler
    {
        private readonly FakeImageModel fake = new();
        public List<string> Sizes { get; } = [];
        public string? Refusal { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!;
            var config = body["generationConfig"]!["imageConfig"]!;
            Sizes.Add((string)config["imageSize"]!);
            var (width, height) = (string)config["aspectRatio"]! switch { "1:1" => (1024, 1024), "3:2" => (1536, 1024), _ => (1024, 1536) };
            var drawn = await fake.GenerateAsync(new ImageRequest("k", (string)body["contents"]![0]!["parts"]![0]!["text"]!, width, height), cancellationToken);
            var answer = Refusal ?? GoogleImageClientTests.Picture(Convert.ToBase64String(drawn.Png));
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answer, Encoding.UTF8, "application/json") };
        }
    }

    private async Task<TestServices> ServicesAsync(Google google, RecordingModels others, bool forNewBooks = false, string key = "google-key-1234")
    {
        var services = new TestServices(database, new()
        {
            ["Ai:Provider"] = "OpenAi",
            ["Ai:Google:ApiKey"] = key,
            ["Ai:Google:ForNewBooks"] = forNewBooks.ToString(),
        }, s =>
        {
            s.AddScoped<ITextModel>(_ => others);
            s.AddScoped<IImageModel>(_ => others);
            s.AddScoped<IVisionModel>(_ => others);
            s.AddHttpClient<GoogleImageClient>().ConfigurePrimaryHttpMessageHandler(() => google);
        });
        await Step(services, sp => sp.GetRequiredService<PromptLibrary>().SeedAsync());
        return services;
    }

    private static async Task Step(TestServices services, Func<IServiceProvider, Task> action)
    {
        using var scope = services.Scope();
        await action(scope.ServiceProvider);
    }

    private static async Task<Book> BookAsync(TestServices services, Guid id)
    {
        using var scope = services.Scope();
        return await TestBooks.LoadAsync(services, scope, id);
    }

    private static async Task<Guid> IdeaAsync(TestServices services, BookType type, bool? google)
    {
        Guid id = default;
        await Step(services, async sp =>
        {
            id = (await sp.GetRequiredService<BookWorkflow>().CreateIdeaAsync(new NewIdea(type, "A lost kite", "", "kites", "3-6", 12, null, null, DrawnByGoogle: google), "owner")).Id;
            await (BookTypes.IsStory(type) ? sp.GetRequiredService<StoryGenerator>().PrepareIdeaAsync(id, null) : sp.GetRequiredService<ColouringGenerator>().PrepareIdeaAsync(id, null));
        });
        return id;
    }

    private static Task GenerateAsync(TestServices services, BookType type, Guid id) => Step(services, sp =>
        BookTypes.IsStory(type) ? sp.GetRequiredService<StoryGenerator>().GenerateAsync(id) : sp.GetRequiredService<ColouringGenerator>().GenerateAsync(id));

    [Theory]
    [InlineData(BookType.PictureStory)]
    [InlineData(BookType.Colouring)]
    [InlineData(BookType.ColourByExample)]
    public async Task Google_draws_every_picture_of_its_book_and_each_one_has_a_cost(BookType type)
    {
        var (google, others) = (new Google(), new RecordingModels());
        await using var services = await ServicesAsync(google, others);
        var id = await IdeaAsync(services, type, google: true);
        await Step(services, sp => sp.GetRequiredService<BookWorkflow>().ApproveIdeaAsync(id, "owner", null));
        await GenerateAsync(services, type, id);
        if (BookTypes.IsStory(type))
        {
            await Step(services, sp => sp.GetRequiredService<BookWorkflow>().ApproveStoryChartAsync(id, "owner"));
            await GenerateAsync(services, type, id);
        }

        var book = await BookAsync(services, id);
        Assert.Equal(BookStatus.DraftReady, book.Status);
        Assert.Empty(others.Images);
        Assert.True(google.Sizes.Count > 12);
        using var scope = services.Scope();
        var costs = await services.Db(scope).Costs.Where(c => c.BookId == id && c.Model == "gemini-nano-banana-2.1").ToListAsync();
        Assert.Equal(google.Sizes.Count, costs.Count);
        Assert.All(costs, c => Assert.Equal(("google", 0.0534m), (c.Provider, c.AmountUsd)));
        Assert.All(book.CurrentVersion!.Pages.Where(p => p.Image is not null), p => Assert.Equal("gemini-nano-banana-2.1", p.Image!.Model));
    }

    [Fact]
    public async Task The_other_service_draws_unless_the_owner_chose_google()
    {
        var (google, others) = (new Google(), new RecordingModels());
        await using var services = await ServicesAsync(google, others);
        Assert.Null((await BookAsync(services, await IdeaAsync(services, BookType.ColourByExample, google: null))).DrawingService);
        Assert.Empty(google.Sizes);
        Assert.Single(others.Images);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(false, false)]
    public async Task New_books_start_with_google_when_settings_say_so_and_the_owner_can_say_no(bool? choice, bool expected)
    {
        await using var services = await ServicesAsync(new Google(), new RecordingModels(), forNewBooks: true);
        Assert.Equal(expected, (await BookAsync(services, await IdeaAsync(services, BookType.Colouring, choice))).DrawingService == DrawingServices.Google);
    }

    [Fact]
    public async Task Changing_at_gate_one_draws_only_the_sample_again_and_ends_with_the_approval()
    {
        var (google, others) = (new Google(), new RecordingModels());
        await using var services = await ServicesAsync(google, others);
        var id = await IdeaAsync(services, BookType.ColourByExample, google: false);
        var before = await BookAsync(services, id);
        services.Jobs.Queued.Clear();
        await Step(services, async sp =>
        {
            var workflow = sp.GetRequiredService<BookWorkflow>();
            await workflow.SetHalfPriceAsync(id, true);
            await workflow.SetDrawingServiceAsync(id, true);
        });

        var book = await BookAsync(services, id);
        Assert.Equal((DrawingServices.Google, false, BookWorkflow.SampleNote), (book.DrawingService, book.HalfPricePictures, book.StatusNote));
        Assert.Null(book.CurrentVersion!.Pages.MinBy(p => p.Number)!.ImageAssetId);
        Assert.NotNull(book.Versions.Single(v => v.Id == before.CurrentVersion!.Id).Pages.MinBy(p => p.Number)!.ImageAssetId);
        Assert.Equal(["DrawSample"], services.Jobs.Names);
        await Step(services, sp => Assert.ThrowsAsync<InvalidOperationException>(() => sp.GetRequiredService<BookWorkflow>().SetDrawingServiceAsync(id, false)));

        var texts = others.Texts.Count;
        await Step(services, sp => sp.GetRequiredService<ColouringGenerator>().DrawSampleAsync(id));
        await Step(services, sp => sp.GetRequiredService<ColouringGenerator>().DrawSampleAsync(id));
        book = await BookAsync(services, id);
        Assert.Null(book.StatusNote);
        Assert.Equal("gemini-nano-banana-2.1", book.CurrentVersion!.Pages.MinBy(p => p.Number)!.Image!.Model);
        Assert.Equal(before.CurrentVersion!.Pages.OrderBy(p => p.Number).Select(p => p.Subject), book.CurrentVersion.Pages.OrderBy(p => p.Number).Select(p => p.Subject));
        Assert.Equal(texts, others.Texts.Count);
        Assert.Single(google.Sizes);

        await Step(services, async sp =>
        {
            var workflow = sp.GetRequiredService<BookWorkflow>();
            await Assert.ThrowsAsync<InvalidOperationException>(() => workflow.SetHalfPriceAsync(id, true));
            await workflow.ApproveIdeaAsync(id, "owner", null);
            await Assert.ThrowsAsync<InvalidOperationException>(() => workflow.SetDrawingServiceAsync(id, false));
        });
    }

    [Fact]
    public async Task When_google_stops_at_the_sample_the_owner_can_try_again_or_choose_the_other_service()
    {
        var (google, others) = (new Google { Refusal = """{"candidates":[{"finishReason":"NO_IMAGE"}]}""" }, new RecordingModels());
        await using var services = await ServicesAsync(google, others);
        var id = await IdeaAsync(services, BookType.ColourByExample, google: true);
        Assert.True(BookJourney.IsStopped((await BookAsync(services, id)).StatusNote));
        Assert.Empty(others.Images);

        // Trying again draws the sample only: the page list is there and was paid for.
        services.Jobs.Queued.Clear();
        await Step(services, sp => sp.GetRequiredService<BookWorkflow>().ResumeAsync(id));
        Assert.Equal(["DrawSample"], services.Jobs.Names);
        await Step(services, sp => sp.GetRequiredService<ColouringGenerator>().DrawSampleAsync(id));
        Assert.True(BookJourney.IsStopped((await BookAsync(services, id)).StatusNote));

        await Step(services, sp => sp.GetRequiredService<BookWorkflow>().SetDrawingServiceAsync(id, false));
        await Step(services, sp => sp.GetRequiredService<ColouringGenerator>().DrawSampleAsync(id));
        var book = await BookAsync(services, id);
        Assert.Null(book.StatusNote);
        Assert.NotNull(book.CurrentVersion!.Pages.MinBy(p => p.Number)!.ImageAssetId);
        Assert.Single(others.Images);
    }

    [Fact]
    public async Task Without_a_key_google_cant_be_chosen_and_its_book_stops_instead_of_moving_to_the_other_service()
    {
        var (google, others) = (new Google(), new RecordingModels());
        await using var services = await ServicesAsync(google, others, key: "");
        var id = await IdeaAsync(services, BookType.Colouring, google: true);
        Assert.Null((await BookAsync(services, id)).DrawingService);
        await Step(services, sp => Assert.ThrowsAsync<InvalidOperationException>(() => sp.GetRequiredService<BookWorkflow>().SetDrawingServiceAsync(id, true)));

        // A book chosen for Google earlier, whose key was deleted since.
        await Step(services, async sp =>
        {
            var problem = await Assert.ThrowsAsync<AiServiceException>(() => sp.GetRequiredService<AiGateway>().ImageAsync(null, "page 1", new ImageRequest("k", "a cow", 1024, 1024) { Service = DrawingServices.Google }));
            Assert.Contains("Settings", problem.Message);
        });
        Assert.Empty(others.Images);
        Assert.Empty(google.Sizes);
    }

    [Fact]
    public async Task A_refusal_that_google_charges_for_keeps_its_cost()
    {
        var (google, others) = (new Google { Refusal = """{"candidates":[{"finishReason":"IMAGE_SAFETY"}],"usageMetadata":{"promptTokenCount":1000}}""" }, new RecordingModels());
        await using var services = await ServicesAsync(google, others);
        using var scope = services.Scope();
        await Assert.ThrowsAsync<AiServiceException>(() => services.Get<AiGateway>(scope).ImageAsync(null, "page 1", new ImageRequest("k", "a cow", 1024, 1024) { Service = DrawingServices.Google }));
        var cost = await services.Db(scope).Costs.AsNoTracking().SingleAsync();
        Assert.Equal(("page 1" + AiGateway.NoPictureMark, 0.0015m), (cost.Purpose, cost.AmountUsd));
    }

    [Fact]
    public async Task Gate_one_shows_what_each_service_would_cost()
    {
        await using var services = await ServicesAsync(new Google(), new RecordingModels());
        using var scope = services.Scope();
        var estimator = services.Get<CostEstimator>(scope);
        var book = new Book { Type = BookType.PictureStory, Title = "A", Idea = "A", Theme = "a", AgeRange = "3-6", PageCount = 12 };
        var other = estimator.EstimateInr(book, 0);
        book.DrawingService = DrawingServices.Google;
        var normal = estimator.EstimateInr(book, 0);
        book.FinerPictures = true;
        var finer = estimator.EstimateInr(book, 0);
        Assert.Equal(0, other);
        Assert.True(normal > 12 * 0.0336m * 90 && finer > normal);
        book.HalfPricePictures = true;
        Assert.Equal(finer, estimator.EstimateInr(book, 0));
    }
}
