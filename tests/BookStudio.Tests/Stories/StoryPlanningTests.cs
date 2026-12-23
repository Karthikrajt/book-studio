using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Settings;
using BookStudio.Infrastructure.Stories;
using BookStudio.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Stories;

/// <summary>Phase 23, PR 2: a story is planned first, written from its outline in the style for its ages, and a
/// stopped job never pays for the same answer twice.</summary>
public sealed class StoryPlanningTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    /// <summary>The fake model, remembering every request; it can fail one prompt a few times.</summary>
    private sealed class RecordingModel : ITextModel
    {
        private readonly FakeTextModel fake = new();

        public string Provider => "fake";

        public string Model => "recording";

        public List<TextRequest> Requests { get; } = [];

        public string? FailKey { get; set; }

        public decimal EstimateCostUsd(TextRequest request) => 0m;

        public Task<TextResult> CompleteAsync(TextRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            if (request.PromptKey == FailKey)
            {
                throw new AiServiceException("Refused", badAnswer: true);
            }

            return fake.CompleteAsync(request, cancellationToken);
        }

        public int Count(string key) => Requests.Count(r => r.PromptKey == key);

        public string Last(string key) => Requests.Last(r => r.PromptKey == key).Prompt;
    }

    private TestServices Services(RecordingModel model) => new(database, configure: s => s.AddScoped<ITextModel>(_ => model));

    private static async Task<Guid> IdeaAsync(TestServices services, BookType type = BookType.PictureStory, string ages = "3-6", string? kind = null, bool prepare = true)
    {
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();
        var book = await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
            new NewIdea(type, "A lost kite", "", "kites", ages, 12, null, null, StoryKind: kind), "owner");
        if (prepare)
        {
            await PrepareAsync(services, book.Id);
        }

        return book.Id;
    }

    private static async Task PrepareAsync(TestServices services, Guid id, string? note = null)
    {
        using var scope = services.Scope();
        await services.Get<StoryGenerator>(scope).PrepareIdeaAsync(id, note);
    }

    private static async Task<Book> BookAsync(TestServices services, Guid id)
    {
        using var scope = services.Scope();
        return await TestBooks.LoadAsync(services, scope, id);
    }

    [Theory]
    [InlineData(BookType.PictureStory, "story.write")]
    [InlineData(BookType.Comic, "comic.script")]
    public async Task A_story_is_written_from_its_outline_and_none_of_the_outline_is_printed(BookType type, string writer)
    {
        var model = new RecordingModel();
        await using var services = Services(model);
        var version = (await BookAsync(services, await IdeaAsync(services, type))).CurrentVersion!;

        Assert.Equal(["story.plan", writer], model.Requests.Select(r => r.PromptKey).Take(2));
        Assert.Contains("Writing style for ages 3-5", model.Last("story.plan"));
        Assert.Contains("Writing style for ages 3-5", model.Last(writer));
        Assert.Contains("Page 12: Stand-in purpose 12", model.Last(writer));
        Assert.Equal(12, version.Pages.Count);
        Assert.Equal(12, version.StoryPlan!.OutlineFor(null)!.Pages.Count);
        // The stand-in comic repeats whole pages, so its one automatic improvement is on record too.
        Assert.Equal(["story.plan", writer], version.StoryPlan.Prompts.Select(p => p.Key).Where(k => k != "story.improve"));
        Assert.All(version.Pages, p => Assert.DoesNotContain("Stand-in purpose", p.Text + p.Subject));
    }

    [Fact]
    public async Task A_writing_prompt_the_owner_edited_still_gets_the_style_and_the_outline()
    {
        var model = new RecordingModel();
        await using var services = Services(model);
        var id = await IdeaAsync(services, prepare: false);
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SaveNewVersionAsync("story.write", "My own words about {idea}.", PromptLibrary.EditedInSettings);
        }

        await PrepareAsync(services, id);
        var prompt = model.Last("story.write");
        Assert.StartsWith("My own words about A lost kite.", prompt);
        Assert.Contains("Writing style for ages 3-5", prompt);
        Assert.Contains("Page 1: Stand-in purpose 1", prompt);
    }

    [Fact]
    public async Task The_owners_writing_style_from_settings_is_used_for_the_next_story()
    {
        var model = new RecordingModel();
        await using var services = Services(model);
        using (var scope = services.Scope())
        {
            var store = services.Get<BookDefaultsStore>(scope);
            var settings = await store.GetAsync();
            settings.AgeProfiles[0].Style = "Every page asks the child to clap.";
            Assert.Null(await store.SaveAsync(settings));
        }

        await IdeaAsync(services);
        Assert.Contains("Every page asks the child to clap.", model.Last("story.write"));
    }

    [Fact]
    public async Task Sad_feelings_follow_the_age()
    {
        var model = new RecordingModel();
        await using var services = Services(model);
        await IdeaAsync(services, ages: "3-6");
        Assert.Contains("Nothing sad", model.Last("story.write"));

        await IdeaAsync(services, ages: "7-9");
        Assert.DoesNotContain("Nothing sad", model.Last("story.write"));
        Assert.Contains("always resolved safely", model.Last("story.write"));
        Assert.Contains("Nothing scary, violent, dangerous or romantic", model.Last("story.write"));
    }

    [Fact]
    public async Task A_picture_story_can_have_a_kind_and_an_unknown_or_missing_kind_leaves_the_shape_to_the_ai()
    {
        var model = new RecordingModel();
        await using var services = Services(model);
        Assert.Equal("Bedtime", (await BookAsync(services, await IdeaAsync(services, kind: "bedtime"))).StoryKind);
        Assert.Contains("Bedtime: calm, slow and gentle", model.Last("story.plan"));

        Assert.Null((await BookAsync(services, await IdeaAsync(services, kind: "Gone"))).StoryKind);
        Assert.Contains("choose the shape that suits the idea best", model.Last("story.plan"));
    }

    [Fact]
    public async Task A_job_that_stopped_half_way_does_not_pay_for_the_outline_or_the_story_again()
    {
        var model = new RecordingModel { FailKey = "story.write" };
        await using var services = Services(model);
        var id = await IdeaAsync(services);
        Assert.Empty((await BookAsync(services, id)).Versions);

        // The outline is kept; the words are written, but the next step stops.
        model.FailKey = "book.visual-bible";
        await PrepareAsync(services, id);
        Assert.Equal(1, model.Count("story.plan"));
        Assert.Equal(2, model.Count("story.write"));

        model.FailKey = null;
        await PrepareAsync(services, id);
        Assert.Equal(1, model.Count("story.plan"));
        Assert.Equal(2, model.Count("story.write"));
        Assert.Equal(12, (await BookAsync(services, id)).CurrentVersion!.Pages.Count);
        using (var scope = services.Scope())
        {
            Assert.False(services.Get<IFileStore>(scope).Exists(BookFiles.StorySteps(id)));
        }

        // The story is saved, so asking again makes a new one.
        await PrepareAsync(services, id);
        Assert.Equal(2, model.Count("story.plan"));
        Assert.Equal(3, model.Count("story.write"));
    }

    [Fact]
    public async Task Each_story_of_a_collection_has_its_own_outline_and_knows_what_happened_before()
    {
        var model = new RecordingModel();
        await using var services = Services(model);
        Guid id;
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SeedAsync();
            id = (await services.Get<BookWorkflow>(scope).CreateIdeaAsync(new NewIdea(BookType.StoryCollection, "Bedtime stories", "", "night", "3-6", 3, null, null,
                StoryKind: "Bedtime", StoryConcepts: "Teddy is lost\nThe moon says goodnight\nA sleepy train"), "owner")).Id;
            await services.Get<CollectionGenerator>(scope).PrepareIdeaAsync(id, null);
        }

        await Step(sp => sp.GetRequiredService<BookWorkflow>().ApproveIdeaAsync(id, "owner", null));
        await Generate();
        await Step(sp => sp.GetRequiredService<BookWorkflow>().ApproveStoryChartAsync(id, "owner"));
        await Generate();
        Assert.Contains("Part 2: Stand-in purpose 2", model.Last("collection.write-story"));
        Assert.Contains("Bedtime: calm, slow and gentle", model.Last("story.plan"));

        await Step(sp => sp.GetRequiredService<StoryCollectionWorkflow>().ApproveWordsAsync(id, 1, "owner"));
        await Generate();
        await Step(sp => sp.GetRequiredService<StoryCollectionWorkflow>().ApprovePicturesAsync(id, 1, "owner"));
        await Generate();
        Assert.Contains("what happened: A small thing goes missing They find it and laugh", model.Last("story.plan"));

        var plan = (await BookAsync(services, id)).CurrentVersion!.StoryPlan!;
        Assert.Equal([1, 2], plan.Outlines.Select(o => o.StoryNumber!.Value));
        Assert.Equal(2, plan.Prompts.Count(p => p.Key == "collection.write-story"));

        async Task Step(Func<IServiceProvider, Task> action)
        {
            using var scope = services.Scope();
            await action(scope.ServiceProvider);
        }

        Task Generate() => Step(sp => sp.GetRequiredService<CollectionGenerator>().GenerateAsync(id));
    }
}
