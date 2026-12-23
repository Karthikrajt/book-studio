using System.Text.Json.Nodes;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Stories;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Stories;

/// <summary>Phase 23, PR 1: stories never lose a page, accepted checks stay accepted, and every story says which
/// prompt and model wrote it.</summary>
public sealed class StoryDefectTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    /// <summary>The fake model, but its first <paramref name="shortAnswers"/> stories miss their last page. A call's
    /// price is the most it could cost at $5 per million answer tokens.</summary>
    private sealed class ShortStoryModel(int shortAnswers) : ITextModel
    {
        private readonly FakeTextModel fake = new();
        private int left = shortAnswers;

        public string Provider => "fake";

        public string Model => "short";

        public List<TextRequest> Stories { get; } = [];

        public decimal EstimateCostUsd(TextRequest request) => request.MaxOutputTokens * 5m / 1_000_000m;

        public async Task<TextResult> CompleteAsync(TextRequest request, CancellationToken cancellationToken = default)
        {
            var result = await fake.CompleteAsync(request, cancellationToken);
            if (request.PromptKey != "story.write")
            {
                return result;
            }

            Stories.Add(request);
            if (left-- <= 0)
            {
                return result with { Model = Model };
            }

            var story = JsonNode.Parse(result.Text)!;
            var pages = story["pages"]!.AsArray();
            pages.RemoveAt(pages.Count - 1);
            return result with { Text = story.ToJsonString() };
        }
    }

    private static async Task<Guid> StoryAsync(TestServices services)
    {
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();
        var book = await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
            new NewIdea(BookType.PictureStory, "A lost kite", "", "kites", "3-6", 12, null, null), "owner");
        await services.Get<StoryGenerator>(scope).PrepareIdeaAsync(book.Id, null);
        return book.Id;
    }

    private static async Task<Book> BookAsync(TestServices services, Guid id)
    {
        using var scope = services.Scope();
        return await TestBooks.LoadAsync(services, scope, id);
    }

    [Fact]
    public async Task A_story_with_a_missing_page_is_asked_for_again_with_the_exact_problem()
    {
        var model = new ShortStoryModel(1);
        await using var services = new TestServices(database, configure: s => s.AddScoped<ITextModel>(_ => model));
        var book = await BookAsync(services, await StoryAsync(services));

        Assert.Equal(12, book.CurrentVersion!.Pages.Count);
        Assert.Equal(2, model.Stories.Count);
        Assert.DoesNotContain("could not be used", model.Stories[0].Prompt);
        Assert.Contains("pages must have exactly 12 items, not 11", model.Stories[1].Prompt);
    }

    [Fact]
    public async Task Two_stories_with_a_missing_page_stop_the_book_and_save_no_short_story()
    {
        var model = new ShortStoryModel(2);
        await using var services = new TestServices(database, configure: s => s.AddScoped<ITextModel>(_ => model));
        var book = await BookAsync(services, await StoryAsync(services));

        Assert.Empty(book.Versions);
        Assert.Equal(2, model.Stories.Count);
        Assert.Contains("pages must have exactly 12 items, not 11", book.StatusNote);
    }

    [Fact]
    public async Task A_story_records_its_prompt_and_model()
    {
        await using var services = new TestServices(database, configure: s => s.AddScoped<ITextModel>(_ => new ShortStoryModel(0)));
        var book = await BookAsync(services, await StoryAsync(services));

        Assert.Equal([new StoryPromptUse("story.plan", 1, "fake-text"), new StoryPromptUse("story.write", 1, "short")], book.CurrentVersion!.StoryPlan!.Prompts);
        Assert.True(book.CurrentVersion.StoryReviews.For(null)!.Complete);
        Assert.Equal(book.CurrentVersion.StoryPlan.Prompts, book.CurrentVersion.CopyAsNext("next").StoryPlan!.Prompts);
    }

    [Fact]
    public async Task An_accepted_check_survives_an_edit_to_another_page_but_not_new_words_on_its_own()
    {
        await using var services = new TestServices(database);
        var id = await StoryAsync(services);
        using (var scope = services.Scope())
        {
            var workflow = services.Get<BookWorkflow>(scope);
            var stories = services.Get<StoryGenerator>(scope);
            await workflow.ApproveIdeaAsync(id, "owner", null);
            await stories.GenerateAsync(id);
            await workflow.ApproveStoryChartAsync(id, "owner");
            await stories.GenerateAsync(id);

            var editor = services.Get<DraftEditor>(scope);
            await editor.EditStoryTextAsync(id, 3, string.Join(" ", Enumerable.Repeat("happy", 45)), "owner", 1);
            await editor.OverrideCheckAsync(id, 3, "Words fit the age", "A long list, read as a song", "owner", 1);
            await editor.EditStoryTextAsync(id, 7, "Dishu and Ruva laugh.", "owner", 1);
        }

        var check = Words(await BookAsync(services, id));
        Assert.True(check.Overridden);
        Assert.Equal("A long list, read as a song", check.OverrideNote);

        // The same number of words, but new ones: the owner has not accepted these.
        using (var scope = services.Scope())
        {
            await services.Get<DraftEditor>(scope).EditStoryTextAsync(id, 3, string.Join(" ", Enumerable.Repeat("jolly", 45)), "owner", 1);
        }

        check = Words(await BookAsync(services, id));
        Assert.False(check.Passed);
        Assert.False(check.Overridden);

        static PageCheck Words(Book book) => book.CurrentVersion!.Pages.Single(p => p.Number == 3).Checks.Single(c => c.Name == "Words fit the age");
    }

    [Fact]
    public async Task Story_jobs_are_queued_with_a_way_to_stop_them()
    {
        await using var services = new TestServices(database);
        var id = await StoryAsync(services);
        using (var scope = services.Scope())
        {
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(id, "owner", null);
        }

        Assert.Equal(["PrepareIdea", "Generate"], services.Jobs.Names);
        Assert.All(services.Jobs.Queued, j => Assert.Equal(typeof(CancellationToken), j.Method.GetParameters()[^1].ParameterType));
    }

    [Fact]
    public async Task The_estimate_leaves_room_for_the_longest_answer_the_gateway_holds()
    {
        await using var services = new TestServices(database, configure: s => s.AddScoped<ITextModel>(_ => new ShortStoryModel(0)));
        using var scope = services.Scope();
        var estimate = services.Get<CostEstimator>(scope).EstimateStoryBookInr(new Book { Type = BookType.PictureStory, PageCount = 12 });

        // Four usual answers (outline, story, listing, look of the book: 4,000 tokens each), the story's checks (safety
        // 1,000 and review 4,000, and half of one improvement with a second check) and the rest of one 16,000 hold.
        var expected = services.Get<AiGateway>(scope).ToInr((4 * 4000 + 5000 + (4000 + 5000) / 2 + (AiGateway.DefaultJsonTokens - 4000)) * 5m / 1_000_000m);
        Assert.Equal(expected, estimate);
    }
}
