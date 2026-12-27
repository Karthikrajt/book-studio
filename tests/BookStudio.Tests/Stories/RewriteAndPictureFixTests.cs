using System.Text.Json;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Jobs;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Stories;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Stories;

/// <summary>Gate 1 of a story whose safety check found a problem in a picture: the owner's note survives a stop, and one
/// page's picture description can be put right without a new script.</summary>
public sealed class RewriteAndPictureFixTests : IAsyncLifetime
{
    private const string Wrapper = "A snack wrapper is tied around the headlight";
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    /// <summary>The fake model, with a safety check that looks for the wrapper, and calls that can fail.</summary>
    private sealed class SafetyModel : ITextModel
    {
        private readonly FakeTextModel fake = new();

        public string Provider => "fake";

        public string Model => "safety";

        public string? FailKey { get; set; }

        public List<TextRequest> Asked { get; } = [];

        public decimal EstimateCostUsd(TextRequest request) => 0m;

        public Task<TextResult> CompleteAsync(TextRequest request, CancellationToken cancellationToken = default)
        {
            Asked.Add(request);
            if (request.PromptKey == FailKey)
            {
                throw new AiServiceException("The AI service is busy.");
            }

            return request.PromptKey == "check.text-safety" && request.Prompt.Contains(Wrapper, StringComparison.Ordinal)
                ? Task.FromResult(new TextResult(JsonSerializer.Serialize(new { safe = false, issues = new[] { "The wrapper could burn" }, pages = new[] { 5 } }), Model, new AiUsage()))
                : fake.CompleteAsync(request, cancellationToken);
        }
    }

    private TestServices Services(SafetyModel model) => new(database, configure: s => s.AddScoped<ITextModel>(_ => model));

    private static async Task Step(TestServices services, Func<IServiceProvider, Task> step)
    {
        using var scope = services.Scope();
        await step(scope.ServiceProvider);
    }

    private static async Task<Book> BookAsync(TestServices services, Guid id)
    {
        using var scope = services.Scope();
        return await services.Db(scope).Books.AsNoTracking().Include(b => b.Versions).ThenInclude(v => v.Pages).Include(b => b.Approvals).SingleAsync(b => b.Id == id);
    }

    private static async Task<Guid> AtGateOneAsync(TestServices services, BookType type)
    {
        var id = Guid.Empty;
        await Step(services, async sp =>
        {
            await sp.GetRequiredService<PromptLibrary>().SeedAsync();
            id = (await sp.GetRequiredService<BookWorkflow>().CreateIdeaAsync(new NewIdea(type, "A lost kite", "", "kites", "3-6", 12, null, null), "owner")).Id;
            await sp.GetRequiredService<StoryGenerator>().PrepareIdeaAsync(id, null);
        });
        return id;
    }

    private static Task Workflow(TestServices services, Func<BookWorkflow, Task> step) => Step(services, sp => step(sp.GetRequiredService<BookWorkflow>()));

    private static Task ChangeAsync(TestServices services, Guid id, int page, IReadOnlyList<string> scenes) =>
        Step(services, sp => sp.GetRequiredService<StoryImprover>().ChangeScenesAsync(id, page, scenes, "owner"));

    private static async Task CheckAsync(TestServices services, Guid id)
    {
        await Workflow(services, w => w.CheckStoryAsync(id, null));
        await Step(services, sp => sp.GetRequiredService<StoryGenerator>().CheckStoryAsync(id, null));
    }

    [Fact]
    public async Task Trying_again_after_a_stop_keeps_the_owners_note()
    {
        var model = new SafetyModel();
        await using var services = Services(model);
        var id = await AtGateOneAsync(services, BookType.Comic);
        await Workflow(services, w => w.RedoIdeaAsync(id, "owner", "no wrapper near the light"));

        // One press, one script: a second press and an approval of the old script are refused meanwhile.
        await Workflow(services, w => Assert.ThrowsAsync<InvalidOperationException>(() => w.RedoIdeaAsync(id, "owner", "again")));
        await Workflow(services, w => Assert.ThrowsAsync<InvalidOperationException>(() => w.ApproveIdeaAsync(id, "owner", null)));

        model.FailKey = "story.plan";
        await Step(services, sp => sp.GetRequiredService<StoryGenerator>().PrepareIdeaAsync(id, "no wrapper near the light"));
        var stopped = await BookAsync(services, id);
        Assert.StartsWith("Stopped:", stopped.StatusNote);
        Assert.True(BookActivity.For(stopped)!.Stopped);

        services.Jobs.Queued.Clear();
        await Workflow(services, async w => Assert.True(await w.ResumeAsync(id)));
        var job = Assert.Single(services.Jobs.Queued);
        Assert.Equal((nameof(BookJobs.PrepareIdea), "no wrapper near the light"), (job.Method.Name, job.Args[1]));
        Assert.True(BookJourney.IsRewriting(await BookAsync(services, id)));

        // The extra-spending OK goes the same way.
        await Workflow(services, w => w.ApproveOverBudgetAsync(id, "owner"));
        Assert.Equal("no wrapper near the light", services.Jobs.Queued[^1].Args[1]);

        model.FailKey = null;
        await Step(services, sp => sp.GetRequiredService<StoryGenerator>().PrepareIdeaAsync(id, (string?)job.Args[1]));
        var done = await BookAsync(services, id);
        Assert.True(done.CurrentVersion!.Number > stopped.CurrentVersion!.Number);
        Assert.Null(done.StatusNote);

        // Nothing is left to do, so trying again starts and charges nothing.
        services.Jobs.Queued.Clear();
        await Workflow(services, async w => Assert.False(await w.ResumeAsync(id)));
        Assert.Empty(services.Jobs.Queued);
    }

    [Theory]
    [InlineData(BookType.Comic)]
    [InlineData(BookType.PictureStory)]
    public async Task One_pages_picture_description_is_put_right_and_the_story_can_be_approved(BookType type)
    {
        var model = new SafetyModel();
        await using var services = Services(model);
        var id = await AtGateOneAsync(services, type);
        var start = (await BookAsync(services, id)).CurrentVersion!;
        var page = start.Pages.Single(p => p.Number == 5);
        var scenes = StoryWords.Scenes(page);

        // The problem is in the last panel, past the shortened copy of the page's scenes.
        List<string> bad = [.. scenes.Select((s, i) => i == scenes.Count - 1 ? Wrapper : (s + new string('.', 300))[..300])];
        await ChangeAsync(services, id, 5, bad);
        await CheckAsync(services, id);
        var held = await BookAsync(services, id);
        Assert.True(held.CurrentVersion!.StorySafetyFailed(null));
        await Workflow(services, w => Assert.ThrowsAsync<InvalidOperationException>(() => w.ApproveIdeaAsync(id, "owner", null)));

        await ChangeAsync(services, id, 5, scenes);
        var changed = await BookAsync(services, id);
        var now = changed.CurrentVersion!.Pages.Single(p => p.Number == 5);
        Assert.Equal(scenes, StoryWords.Scenes(now));
        Assert.Equal(StoryWords.Plain(page), StoryWords.Plain(now));
        // Saving alone never lifts the hold.
        Assert.True(changed.CurrentVersion.StorySafetyFailed(null));

        // A check that could not run doesn't lift it either.
        model.FailKey = "check.text-safety";
        await CheckAsync(services, id);
        Assert.True((await BookAsync(services, id)).CurrentVersion!.StorySafetyFailed(null));

        model.FailKey = null;
        await CheckAsync(services, id);
        Assert.False((await BookAsync(services, id)).CurrentVersion!.StorySafetyFailed(null));
        await Workflow(services, w => w.ApproveIdeaAsync(id, "owner", null));

        using var scope = services.Scope();
        var edits = await services.Db(scope).HumanEdits.Where(e => e.BookId == id && e.Field == "Page 5 picture").ToListAsync();
        Assert.Equal(2, edits.Count);
    }

    [Fact]
    public async Task A_picture_description_must_be_safe_short_and_fit_the_page()
    {
        await using var services = Services(new SafetyModel());
        var id = await AtGateOneAsync(services, BookType.Comic);
        var start = (await BookAsync(services, id)).CurrentVersion!;
        var scenes = StoryWords.Scenes(start.Pages.Single(p => p.Number == 5));
        foreach (var wrong in new List<string>[] { [.. scenes, "One more"], [.. scenes.Skip(1), " "], [.. scenes.Skip(1), "A scary ghost"], [.. scenes.Skip(1), new string('a', 501)] })
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => ChangeAsync(services, id, 5, wrong));
        }

        await ChangeAsync(services, id, 5, scenes);
        Assert.Equal(start.Number, (await BookAsync(services, id)).CurrentVersion!.Number);
    }
}
