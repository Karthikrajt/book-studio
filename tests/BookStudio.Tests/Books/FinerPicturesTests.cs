using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Stories;
using BookStudio.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Books;

/// <summary>"Finer pictures": the owner's choice for one story book. Every picture of that book, and of no other, is
/// drawn by the dearer model in the bigger size, and the estimate says so before the idea is approved.</summary>
public sealed class FinerPicturesTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    /// <summary>Asks a price that grows with the size, as the real service does.</summary>
    private sealed class PricedImageModel : IImageModel
    {
        private readonly FakeImageModel fake = new(0m);
        public List<ImageRequest> Requests { get; } = [];
        public string Provider => "fake";
        public string Model => "usual";
        public decimal EstimateCostUsd(ImageRequest request) => request.Width * request.Height / 100_000_000m;

        public Task<ImageResult> GenerateAsync(ImageRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return fake.GenerateAsync(request, cancellationToken);
        }
    }

    private static async Task Step(TestServices services, Func<IServiceProvider, Task> action)
    {
        using var scope = services.Scope();
        await action(scope.ServiceProvider);
    }

    private async Task<TestServices> ServicesAsync(PricedImageModel images)
    {
        var services = new TestServices(database, configure: s => s.AddScoped<IImageModel>(_ => images));
        await Step(services, sp => sp.GetRequiredService<PromptLibrary>().SeedAsync());
        return services;
    }

    private static async Task<Guid> IdeaAsync(TestServices services, BookType type, bool finer)
    {
        Guid id = default;
        await Step(services, async sp =>
        {
            id = (await sp.GetRequiredService<BookWorkflow>().CreateIdeaAsync(new NewIdea(type, "A lost kite", "", "kites", "3-6", 12, null, null, FinerPictures: finer), "owner")).Id;
            await (BookTypes.IsStory(type) ? sp.GetRequiredService<StoryGenerator>().PrepareIdeaAsync(id, null) : sp.GetRequiredService<ColouringGenerator>().PrepareIdeaAsync(id, null));
        });
        return id;
    }

    [Theory]
    [InlineData(BookType.PictureStory, true)]
    [InlineData(BookType.PictureStory, false)]
    [InlineData(BookType.Comic, true)]
    public async Task Every_picture_of_the_book_is_drawn_as_the_owner_chose(BookType type, bool finer)
    {
        var images = new PricedImageModel();
        await using var services = await ServicesAsync(images);
        var id = await IdeaAsync(services, type, finer);
        await Step(services, sp => sp.GetRequiredService<BookWorkflow>().ApproveIdeaAsync(id, "owner", null));
        await Step(services, sp => sp.GetRequiredService<StoryGenerator>().GenerateAsync(id));
        await Step(services, sp => sp.GetRequiredService<BookWorkflow>().ApproveStoryChartAsync(id, "owner"));
        await Step(services, sp => sp.GetRequiredService<StoryGenerator>().GenerateAsync(id));

        // The chart, twelve pages and the cover.
        Assert.True(images.Requests.Count >= 14);
        Assert.All(images.Requests, r => Assert.Equal((finer ? "gpt-image-2.6-sunburst" : null, finer), (r.Model, Math.Max(r.Width, r.Height) == 2048)));
        using var scope = services.Scope();
        var book = await TestBooks.LoadAsync(services, scope, id);
        Assert.Equal(BookStatus.DraftReady, book.Status);
        // Bigger pictures pass the app's own picture checks: file, edges and comic panels.
        Assert.All(book.CurrentVersion!.Pages, p => Assert.DoesNotContain(p.Checks, c => c.Failed && c.Name != "Words fit the age"));
    }

    [Fact]
    public async Task The_choice_can_change_until_the_idea_is_approved_and_the_estimate_follows()
    {
        await using var services = await ServicesAsync(new PricedImageModel());
        var id = await IdeaAsync(services, BookType.PictureStory, finer: false);
        var normal = await EstimateAsync();
        await Step(services, sp => sp.GetRequiredService<BookWorkflow>().SetFinerPicturesAsync(id, true));
        Assert.True(await EstimateAsync() > normal);

        await Step(services, sp => sp.GetRequiredService<BookWorkflow>().ApproveIdeaAsync(id, "owner", null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Step(services, sp => sp.GetRequiredService<BookWorkflow>().SetFinerPicturesAsync(id, false)));

        async Task<decimal> EstimateAsync()
        {
            using var scope = services.Scope();
            return services.Get<CostEstimator>(scope).EstimateStoryBookInr(await TestBooks.LoadAsync(services, scope, id));
        }
    }

    [Fact]
    public async Task A_colouring_book_has_no_finer_pictures()
    {
        await using var services = await ServicesAsync(new PricedImageModel());
        var id = await IdeaAsync(services, BookType.Colouring, finer: true);
        using var scope = services.Scope();
        Assert.False((await TestBooks.LoadAsync(services, scope, id)).FinerPictures);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Step(services, sp => sp.GetRequiredService<BookWorkflow>().SetFinerPicturesAsync(id, true)));
    }
}
