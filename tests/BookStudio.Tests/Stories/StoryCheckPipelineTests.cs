using System.Text.Json;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Stories;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Stories;

/// <summary>Phase 23, PR 4: every new story is checked before Gate 1, weak pages are improved once at most, and a
/// safety failure holds the approval.</summary>
public sealed class StoryCheckPipelineTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    /// <summary>The fake model with a chosen safety answer and score, before and after an improvement.</summary>
    private sealed class CheckingModel : ITextModel
    {
        private readonly FakeTextModel fake = new();

        public string Provider => "fake";

        public string Model => "checking";

        public List<string> Keys { get; } = [];

        public Func<int, (bool Safe, int Score)> Answers { get; set; } = _ => (true, 80);

        public int WeakPage { get; set; } = 2;

        /// <summary>This prompt fails, as after a time-out.</summary>
        public string? FailKey { get; set; }

        /// <summary>Another answer for a prompt.</summary>
        public (string Key, string Json)? Instead { get; set; }

        public decimal EstimateCostUsd(TextRequest request) => 0m;

        public int Count(string key) => Keys.Count(k => k == key);

        public Task<TextResult> CompleteAsync(TextRequest request, CancellationToken cancellationToken = default)
        {
            Keys.Add(request.PromptKey);
            if (request.PromptKey == FailKey)
            {
                throw new AiServiceException("The AI service took longer than 300 seconds to answer.");
            }

            object? answer = null;
            if (Instead is { } instead && instead.Key == request.PromptKey)
            {
                return Task.FromResult(new TextResult(instead.Json, Model, new AiUsage()));
            }

            if (request.PromptKey == "check.text-safety")
            {
                var safe = Answers(Count(request.PromptKey)).Safe;
                answer = new { safe, issues = safe ? [] : new[] { "A knife" }, pages = safe ? [] : new[] { WeakPage }, spelling = Array.Empty<string>() };
            }
            else if (request.PromptKey == "story.review")
            {
                var score = Answers(Count(request.PromptKey)).Score;
                answer = new { scores = ReviewScoring.Parts.Select(p => new { part = p, score, reason = "r", issue = score < 75 ? "Flat" : "", suggestion = "Add feeling", pages = score < 75 ? new[] { WeakPage } : [] }) };
            }
            else if (request.PromptKey == "story.improve")
            {
                answer = new { pages = new[] { new { number = WeakPage, lines = new[] { "Dishu and Ruva laugh and share the big red kite." } } } };
            }

            return answer is null ? fake.CompleteAsync(request, cancellationToken) : Task.FromResult(new TextResult(JsonSerializer.Serialize(answer), Model, new AiUsage()));
        }
    }

    private TestServices Services(CheckingModel model) => new(database, configure: s => s.AddScoped<ITextModel>(_ => model));

    private static async Task<Book> StoryAsync(TestServices services, BookType type = BookType.PictureStory)
    {
        Guid id;
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SeedAsync();
            id = (await services.Get<BookWorkflow>(scope).CreateIdeaAsync(new NewIdea(type, "A lost kite", "", "kites", "3-6", 12, null, null), "owner")).Id;
            await services.Get<StoryGenerator>(scope).PrepareIdeaAsync(id, null);
        }

        return await BookAsync(services, id);
    }

    private static async Task<Book> BookAsync(TestServices services, Guid id)
    {
        using var scope = services.Scope();
        return await TestBooks.LoadAsync(services, scope, id);
    }

    private static async Task ApproveAsync(TestServices services, Guid id)
    {
        using var scope = services.Scope();
        await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(id, "owner", null);
    }

    [Theory]
    [InlineData(BookType.PictureStory)]
    [InlineData(BookType.Comic)]
    public async Task A_good_story_is_checked_once_and_not_changed(BookType type)
    {
        var model = new CheckingModel();
        await using var services = Services(model);
        var book = await StoryAsync(services, type);

        var review = Assert.Single(book.Versions).StoryReviews.For(null)!;
        Assert.True(review.Complete);
        Assert.Equal((1, 1), (model.Count("check.text-safety"), model.Count("story.review")));
        if (type == BookType.PictureStory)
        {
            // The stand-in comic repeats whole pages, so an improvement is tried there; this answer doesn't fit and is dropped.
            Assert.Equal(0, model.Count("story.improve"));
        }

        Assert.Null(book.StatusNote);
        await ApproveAsync(services, book.Id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_mild_moment_is_a_note_but_a_real_problem_still_holds_the_story(bool safe)
    {
        var model = new CheckingModel
        {
            Instead = ("check.text-safety", JsonSerializer.Serialize(new { safe, issues = safe ? [] : new[] { "A knife" }, pages = safe ? [] : new[] { 2 }, notes = new[] { "Page 3: the stepsisters leave her behind." }, spelling = Array.Empty<string>() })),
        };
        await using var services = Services(model);
        var book = await StoryAsync(services);
        var version = book.CurrentVersion!;
        var review = version.StoryReviews.For(null)!;
        Assert.Equal(["Page 3: the stepsisters leave her behind."], review.SafetyNotes);

        var report = new ReviewScoring().Report(review, version.StoryPages(null).Select(PageText.Of).ToList(), []);
        Assert.Equal(!safe, report.SafetyFailed);
        Assert.Equal(safe ? StoryResult.PassedWithWarnings : StoryResult.Failed, report.Result);
        if (safe)
        {
            await ApproveAsync(services, book.Id);
        }
        else
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => ApproveAsync(services, book.Id));
        }
    }

    [Fact]
    public async Task Weak_pages_are_improved_once_in_a_new_version_and_never_twice()
    {
        var model = new CheckingModel { Answers = n => (true, n == 1 ? 60 : 65) };
        await using var services = Services(model);
        var book = await StoryAsync(services);

        Assert.Equal(2, book.Versions.Count);
        var (first, second) = (book.Versions.Single(v => v.Number == 1), book.CurrentVersion!);
        Assert.Equal("Dishu and Ruva laugh and share the big red kite.", second.Pages.Single(p => p.Number == 2).Text);
        Assert.NotEqual(second.Pages.Single(p => p.Number == 2).Text, first.Pages.Single(p => p.Number == 2).Text);
        Assert.Equal(first.Pages.Where(p => p.Number != 2).OrderBy(p => p.Number).Select(p => p.Text), second.Pages.Where(p => p.Number != 2).OrderBy(p => p.Number).Select(p => p.Text));
        Assert.Equal([2], second.StoryReviews.For(null)!.ImprovedPages);
        // Still weak after the first improvement, and still only one.
        Assert.Equal((1, 2), (model.Count("story.improve"), model.Count("story.review")));
        Assert.False(new ReviewScoring().Report(second.StoryReviews.For(null), second.StoryPages(null).Select(PageText.Of).ToList(), []).OutOfDate);
    }

    [Fact]
    public async Task An_improvement_that_scores_lower_or_can_not_be_used_is_dropped()
    {
        var model = new CheckingModel { Answers = n => (true, n == 1 ? 60 : 55) };
        await using var services = Services(model);
        Assert.Single((await StoryAsync(services)).Versions);

        model.Instead = ("story.improve", """{"pages":[{"number":5,"lines":["Not asked for."]}]}""");
        model.Keys.Clear();
        var book = await StoryAsync(services);
        Assert.True(Assert.Single(book.Versions).StoryReviews.For(null)!.Complete);
        Assert.Null(book.StatusNote);
    }

    [Fact]
    public async Task A_safety_failure_holds_gate_1_whatever_the_score()
    {
        var model = new CheckingModel { Answers = _ => (false, 100) };
        await using var services = Services(model);
        var book = await StoryAsync(services);

        Assert.Equal(BookStatus.Idea, book.Status);
        Assert.Contains("safety check", (await Assert.ThrowsAsync<InvalidOperationException>(() => ApproveAsync(services, book.Id))).Message);

        // Another version of the same story keeps the hold.
        Assert.True(book.CurrentVersion!.CopyAsNext("Look of the book edited").StorySafetyFailed(null));
        Assert.Equal(BookStatus.Idea, (await BookAsync(services, book.Id)).Status);
    }

    [Fact]
    public async Task An_unsafe_page_that_is_put_right_can_be_approved()
    {
        var model = new CheckingModel { Answers = n => (n > 1, 80) };
        await using var services = Services(model);
        var book = await StoryAsync(services);
        Assert.Equal([2], book.CurrentVersion!.StoryReviews.For(null)!.ImprovedPages);
        await ApproveAsync(services, book.Id);
    }

    [Theory]
    [InlineData("story.review", true)]
    [InlineData("check.text-safety", null)]
    public async Task A_check_that_fails_keeps_the_story_and_asks_for_the_owners_review(string failing, bool? safe)
    {
        var model = new CheckingModel { FailKey = failing };
        await using var services = Services(model);
        var book = await StoryAsync(services);

        var version = Assert.Single(book.Versions);
        var review = version.StoryReviews.For(null)!;
        Assert.Equal((safe, 12), (review.Safe, version.Pages.Count));
        Assert.Contains("took longer", review.NotDone);
        Assert.Null(book.StatusNote);

        // The owner asks again: only the check runs, and it is refused once the story has a full check.
        model.FailKey = null;
        using (var scope = services.Scope())
        {
            await services.Get<BookWorkflow>(scope).CheckStoryAsync(book.Id, null);
        }

        Assert.Contains("still being checked", (await Assert.ThrowsAsync<InvalidOperationException>(() => ApproveAsync(services, book.Id))).Message);
        using (var scope = services.Scope())
        {
            await services.Get<StoryGenerator>(scope).CheckStoryAsync(book.Id, null);
        }

        book = await BookAsync(services, book.Id);
        Assert.True(Assert.Single(book.Versions).StoryReviews.For(null)!.Complete);
        Assert.Equal(1, model.Count("story.write"));
        using (var scope = services.Scope())
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => services.Get<BookWorkflow>(scope).CheckStoryAsync(book.Id, null));
        }
    }

    [Fact]
    public async Task A_job_that_stopped_during_the_check_does_not_write_the_story_again()
    {
        var model = new CheckingModel();
        await using var services = Services(model);
        var book = await StoryAsync(services);
        using (var scope = services.Scope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BookStudioDbContext>();
            await db.Books.Where(b => b.Id == book.Id).ExecuteUpdateAsync(s => s.SetProperty(b => b.StatusNote, StoryReviewer.CheckingNote));
            await services.Get<StoryGenerator>(scope).PrepareIdeaAsync(book.Id, null);
        }

        book = await BookAsync(services, book.Id);
        Assert.Single(book.Versions);
        Assert.Null(book.StatusNote);
        Assert.Equal((1, 2), (model.Count("story.write"), model.Count("story.review")));
    }

    [Fact]
    public async Task An_answer_that_can_not_be_read_is_asked_for_twice_and_then_left_to_the_owner()
    {
        var model = new CheckingModel { Instead = ("story.review", "not json") };
        await using var services = Services(model);
        var review = Assert.Single((await StoryAsync(services)).Versions).StoryReviews.For(null)!;
        Assert.Equal(2, model.Count("story.review"));
        Assert.True(review.Safe);
        Assert.Empty(review.Scores);
        Assert.NotNull(review.NotDone);
    }

    [Fact]
    public async Task A_spending_stop_during_the_check_keeps_the_story()
    {
        var model = new CheckingModel();
        await using var services = Services(model);
        // The month's limit is used up while the safety check runs, so the review is refused.
        model.Answers = _ =>
        {
            using var scope = services.Scope();
            var db = scope.ServiceProvider.GetRequiredService<BookStudioDbContext>();
            db.Costs.Add(new Core.Money.Cost { Service = "text", Provider = "fake", Model = "m", Purpose = "Used up", AmountInr = 1_000_000m, At = DateTimeOffset.UtcNow });
            db.SaveChanges();
            return (true, 80);
        };
        var book = await StoryAsync(services);
        var review = Assert.Single(book.Versions).StoryReviews.For(null)!;
        Assert.Equal(0, model.Count("story.review"));
        Assert.True(review.Safe);
        Assert.False(review.Complete);
        Assert.NotNull(review.NotDone);
        Assert.Null(book.StatusNote);
    }

    [Fact]
    public async Task A_collection_story_is_checked_before_the_owner_reads_it_and_held_when_it_is_not_safe()
    {
        var model = new CheckingModel { Answers = _ => (false, 90), WeakPage = 1 };
        await using var services = Services(model);
        Guid id;
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SeedAsync();
            var workflow = services.Get<BookWorkflow>(scope);
            id = (await workflow.CreateIdeaAsync(new NewIdea(BookType.StoryCollection, "Calm evenings", "", "home", "3-6", 3, null, null), "owner")).Id;
            var collections = services.Get<CollectionGenerator>(scope);
            await collections.PrepareIdeaAsync(id, null);
            Assert.Equal(0, model.Count("story.review"));
            await workflow.ApproveIdeaAsync(id, "owner", null);
            await collections.GenerateAsync(id);
            await workflow.ApproveStoryChartAsync(id, "owner");
            await collections.GenerateAsync(id);
        }

        var version = (await BookAsync(services, id)).CurrentVersion!;
        Assert.Equal(StoryPartState.WordsReady, version.StoryParts.Single(p => p.Number == 1).State);
        Assert.False(version.StoryReviews.For(1)!.Safe);
        using (var scope = services.Scope())
        {
            var stories = services.Get<StoryCollectionWorkflow>(scope);
            Assert.Contains("safety check", (await Assert.ThrowsAsync<InvalidOperationException>(() => stories.ApproveWordsAsync(id, 1, "owner"))).Message);
            // New words alone don't clear it; a new check does.
            await stories.EditWordsAsync(id, 1, "Dishu and Ruva water the plants together.", "owner", 0);
            await Assert.ThrowsAsync<InvalidOperationException>(() => stories.ApproveWordsAsync(id, 1, "owner"));
        }

        model.Answers = _ => (true, 90);
        using (var scope = services.Scope())
        {
            await services.Get<BookWorkflow>(scope).CheckStoryAsync(id, 1);
            await services.Get<StoryGenerator>(scope).CheckStoryAsync(id, 1);
            await services.Get<StoryCollectionWorkflow>(scope).ApproveWordsAsync(id, 1, "owner");
        }
    }
}
