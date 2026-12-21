using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Books;

/// <summary>A cover picture that failed its check can be checked again at Gate 2 (no new picture), with the words
/// it was asked to paint, and the reason is kept on the picture.</summary>
public sealed class CoverRecheckTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    private sealed class SwitchableVision : IVisionModel
    {
        public bool FailCovers { get; set; } = true;

        public List<VisionRequest> Requests { get; } = [];

        public string Provider => "fake";

        public string Model => "switchable";

        public decimal EstimateCostUsd(VisionRequest request) => 0m;

        public Task<VisionResult> ReviewAsync(VisionRequest request, CancellationToken cancellationToken = default)
        {
            lock (Requests)
            {
                Requests.Add(request);
            }

            var fail = FailCovers && request.PromptKey == "colouring.cover-check";
            return Task.FromResult(new VisionResult(!fail, fail ? "the brand name looks misspelt" : "ok", Model, new AiUsage()));
        }
    }

    [Fact]
    public async Task A_failed_cover_picture_can_be_checked_again_without_a_new_picture()
    {
        var vision = new SwitchableVision();
        await using var services = new TestServices(database, configure: s => s.AddScoped<IVisionModel>(_ => vision));
        Guid id;
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SeedAsync();
            id = (await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
                new NewIdea(BookType.Colouring, "Market day", "", "market", "4-8", 10, null, null), "owner")).Id;
            await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(id, null);
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(id, "owner", null);
            await services.Get<ColouringGenerator>(scope).GenerateAsync(id);
        }

        Guid assetId;
        int pictures;
        using (var scope = services.Scope())
        {
            var cover = await services.Db(scope).Assets.SingleAsync(a => a.BookId == id && a.Kind == AssetKind.Cover);
            Assert.False(cover.CheckPassed);
            Assert.Equal("the brand name looks misspelt", cover.CheckNotes);
            assetId = cover.Id;
            pictures = await services.Db(scope).Assets.CountAsync(a => a.BookId == id);
        }

        vision.FailCovers = false;
        vision.Requests.Clear();
        using (var scope = services.Scope())
        {
            await services.Get<ColouringGenerator>(scope).RecheckCoverAsync(id, assetId);
        }

        using (var scope = services.Scope())
        {
            var cover = await services.Db(scope).Assets.SingleAsync(a => a.Id == assetId);
            Assert.True(cover.CheckPassed);
            Assert.Equal(pictures, await services.Db(scope).Assets.CountAsync(a => a.BookId == id));
        }

        // The check asks for the words the picture was painted with.
        var check = Assert.Single(vision.Requests);
        Assert.Contains("the only words on it are these", check.Question);
        Assert.Contains("style of apostrophes", check.Question);
        Assert.DoesNotContain("{{", check.Question);
    }
}
