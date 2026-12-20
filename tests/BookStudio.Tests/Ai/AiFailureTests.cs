using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Ai;

/// <summary>When the AI service refuses a call, the book stops and shows the provider's reason, instead of
/// retrying in silence; and Settings → AI service → Test says which kind of call fails.</summary>
public sealed class AiFailureTests : IAsyncLifetime
{
    private const string Refusal = "The AI service answered 403 for images/generations: Your organization must be verified to use this model.";

    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    private sealed class RefusingImageModel : IImageModel
    {
        public string Provider => "OpenAi";

        public string Model => "gpt-image-1-mini";

        public decimal EstimateCostUsd(ImageRequest request) => 0.01m;

        public Task<ImageResult> GenerateAsync(ImageRequest request, CancellationToken cancellationToken = default) =>
            throw new AiServiceException(Refusal);
    }

    /// <summary>A drawing model that is still busy after the client's own retries.</summary>
    private sealed class BusyImageModel : IImageModel
    {
        public string Provider => "OpenAi";

        public string Model => "gpt-image-2.6-flare";

        public decimal EstimateCostUsd(ImageRequest request) => 0.01m;

        public Task<ImageResult> GenerateAsync(ImageRequest request, CancellationToken cancellationToken = default) =>
            throw new AiServiceException("The AI service was busy or unreachable after 4 tries. The AI service answered 503 for images/generations: Busy", transient: true);
    }

    [Fact]
    public async Task A_service_still_busy_after_retries_stops_the_book_with_a_try_later_note()
    {
        await using var services = new TestServices(database, configure: s => s.AddScoped<IImageModel, BusyImageModel>());
        Guid bookId;
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SeedAsync();
            var book = await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
                new NewIdea(BookType.Colouring, "Onam flowers", "", "Onam", "3-6", 12, "", null), "owner");
            bookId = book.Id;
        }

        using (var scope = services.Scope())
        {
            await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(bookId, null);
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(bookId, "owner", null);
        }

        using (var scope = services.Scope())
        {
            await services.Get<ColouringGenerator>(scope).GenerateAsync(bookId);
        }

        using (var scope = services.Scope())
        {
            var db = services.Db(scope);
            var book = await db.Books.SingleAsync(b => b.Id == bookId);
            Assert.StartsWith("Stopped: The AI service was busy", book.StatusNote);
            Assert.Contains("try again later", book.StatusNote);
            Assert.Empty(await db.Costs.Where(c => c.BookId == bookId && c.Service == "image").ToListAsync());
        }
    }

    private TestServices Services(bool refuseDrawings) =>
        new(database, configure: refuseDrawings ? s => s.AddScoped<IImageModel, RefusingImageModel>() : null);

    [Fact]
    public async Task A_refused_drawing_stops_the_book_with_the_reason_and_no_retry()
    {
        await using var services = Services(refuseDrawings: true);
        Guid bookId;
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SeedAsync();
            var book = await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
                new NewIdea(BookType.Colouring, "Onam flowers", "", "Onam", "3-6", 12, "", null), "owner");
            bookId = book.Id;
        }

        using (var scope = services.Scope())
        {
            await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(bookId, null);
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(bookId, "owner", null);
        }

        using (var scope = services.Scope())
        {
            // Returns normally: the job queue must not try the paid step again on its own.
            await services.Get<ColouringGenerator>(scope).GenerateAsync(bookId);
        }

        using (var scope = services.Scope())
        {
            var db = services.Db(scope);
            var book = await db.Books.SingleAsync(b => b.Id == bookId);
            Assert.StartsWith("Stopped:", book.StatusNote);
            Assert.Contains("must be verified", book.StatusNote);
            Assert.Contains(await db.Alerts.Where(a => a.BookId == bookId).Select(a => a.Message).ToListAsync(), m => m.Contains("must be verified"));
            Assert.DoesNotContain(await db.Costs.Where(c => c.BookId == bookId).Select(c => c.Service).ToListAsync(), s => s == "image");
        }
    }

    [Fact]
    public async Task Test_button_says_which_call_fails_and_why()
    {
        await using var services = Services(refuseDrawings: true);
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();

        var lines = await services.Get<AiServiceTester>(scope).RunAsync();

        Assert.Equal(["Text", "Drawing"], lines.Select(l => l.Name));
        Assert.True(lines[0].Passed);
        Assert.False(lines[1].Passed);
        Assert.Equal("gpt-image-1-mini", lines[1].Model);
        Assert.Contains("must be verified", lines[1].Detail);
        Assert.Equal(["text"], await services.Db(scope).Costs.Where(c => c.Purpose == "AI service test").Select(c => c.Service).ToListAsync());
    }

    [Fact]
    public async Task Test_button_passes_and_records_both_costs_when_the_service_works()
    {
        await using var services = Services(refuseDrawings: false);
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();

        var lines = await services.Get<AiServiceTester>(scope).RunAsync();

        Assert.All(lines, l => Assert.True(l.Passed, l.Detail));
        Assert.Equal(2, await services.Db(scope).Costs.CountAsync(c => c.Purpose == "AI service test"));
    }
}
