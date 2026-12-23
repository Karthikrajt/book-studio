using System.Text.Json;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Comics;
using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Stories;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Stories;

/// <summary>Phase 23, PR 5: the owner improves one page's words. Nothing else in the book changes.</summary>
public sealed class StoryImproverTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    /// <summary>The fake model with chosen new lines and check answers for improvements.</summary>
    private sealed class ImprovingModel : ITextModel
    {
        private readonly FakeTextModel fake = new();

        public string Provider => "fake";

        public string Model => "improving";

        public List<TextRequest> Asked { get; } = [];

        /// <summary>The new lines for a page, or null for the stand-in's own.</summary>
        public Func<int, string[]>? Lines { get; set; }

        public bool Safe { get; set; } = true;

        public bool MatchesPicture { get; set; } = true;

        public string? FailKey { get; set; }

        public Func<Task>? BeforeAnswer { get; set; }

        public decimal EstimateCostUsd(TextRequest request) => 0m;

        public int Count(string key) => Asked.Count(r => r.PromptKey == key);

        public async Task<TextResult> CompleteAsync(TextRequest request, CancellationToken cancellationToken = default)
        {
            Asked.Add(request);
            if (request.PromptKey == FailKey)
            {
                throw new AiServiceException("The AI service took longer than 300 seconds to answer.");
            }

            if (request.PromptKey == "story.improve" && BeforeAnswer is { } before)
            {
                await before();
            }

            object? answer = request.PromptKey switch
            {
                "story.improve" when Lines is not null && request.Variables is { } v && System.Text.RegularExpressions.Regex.Match(v["changes"], @"^Page (\d+)") is { Success: true } m =>
                    new { pages = new[] { new { number = int.Parse(m.Groups[1].Value), lines = Lines(int.Parse(m.Groups[1].Value)) } } },
                "check.text-safety" when !Safe => new { safe = false, issues = new[] { "A knife" } },
                "story.page-check" when !MatchesPicture => new { matchesPicture = false, pictureProblem = "The picture shows a garden, not a beach.", fitsAround = true, fitProblem = "" },
                _ => null,
            };
            return answer is null ? await fake.CompleteAsync(request, cancellationToken) : new TextResult(JsonSerializer.Serialize(answer), Model, new AiUsage());
        }
    }

    private TestServices Services(ImprovingModel model) => new(database, configure: s => s.AddScoped<ITextModel>(_ => model));

    private static async Task<Book> AtGateOneAsync(TestServices services, BookType type = BookType.PictureStory)
    {
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();
        var id = (await services.Get<BookWorkflow>(scope).CreateIdeaAsync(new NewIdea(type, "A lost kite", "", "kites", "3-6", 12, null, null), "owner")).Id;
        await services.Get<StoryGenerator>(scope).PrepareIdeaAsync(id, null);
        return await BookAsync(services, id);
    }

    private static async Task<Book> AtGateTwoAsync(TestServices services, BookType type = BookType.PictureStory)
    {
        var book = await AtGateOneAsync(services, type);
        using var scope = services.Scope();
        var (workflow, stories) = (services.Get<BookWorkflow>(scope), services.Get<StoryGenerator>(scope));
        await workflow.ApproveIdeaAsync(book.Id, "owner", null);
        await stories.GenerateAsync(book.Id);
        await workflow.ApproveStoryChartAsync(book.Id, "owner");
        await stories.GenerateAsync(book.Id);
        book = await BookAsync(services, book.Id);
        Assert.Equal(BookStatus.DraftReady, book.Status);
        return book;
    }

    private static async Task<Book> BookAsync(TestServices services, Guid id)
    {
        using var scope = services.Scope();
        return await TestBooks.LoadAsync(services, scope, id);
    }

    private static async Task RequestAsync(TestServices services, Guid id, ImproveRequest request)
    {
        using var scope = services.Scope();
        await services.Get<StoryImprover>(scope).RequestAsync(id, request);
    }

    private static async Task<Book> RunAsync(TestServices services, Guid id, ImproveRequest request)
    {
        using (var scope = services.Scope())
        {
            await services.Get<StoryImprover>(scope).ImproveAsync(id, request);
        }

        return await BookAsync(services, id);
    }

    private static async Task<Book> ImproveAsync(TestServices services, Guid id, ImproveRequest request)
    {
        await RequestAsync(services, id, request);
        return await RunAsync(services, id, request);
    }

    private static async Task<string> RefusedAsync(TestServices services, Guid id, ImproveRequest request) =>
        (await Assert.ThrowsAsync<InvalidOperationException>(() => RequestAsync(services, id, request))).Message;

    private static Page PageOf(Book book, int number, int? version = null) =>
        (version is { } v ? book.Versions.Single(x => x.Number == v) : book.CurrentVersion!).Pages.Single(p => p.Number == number);

    [Fact]
    public async Task One_page_gets_new_words_in_a_new_version_and_every_other_page_stays()
    {
        var model = new ImprovingModel { Lines = _ => ["Dishu holds the string and laughs."] };
        await using var services = Services(model);
        var before = await AtGateOneAsync(services);
        var old = before.CurrentVersion!;
        var request = new ImproveRequest(5, ImproveKind.Feeling, Note: "let them laugh");
        var book = await ImproveAsync(services, before.Id, request);

        var now = book.CurrentVersion!;
        Assert.Contains("ImproveWords", services.Jobs.Names);
        Assert.Equal(old.Number + 1, now.Number);
        Assert.Equal("Dishu holds the string and laughs.", PageOf(book, 5).Text);
        Assert.Equal(PageOf(before, 5).Text, PageOf(book, 5, old.Number).Text);
        Assert.Equal(old.Pages.OrderBy(p => p.Number).Where(p => p.Number != 5).Select(p => (p.Number, p.Text, p.Subject)),
            now.Pages.OrderBy(p => p.Number).Where(p => p.Number != 5).Select(p => (p.Number, p.Text, p.Subject)));
        Assert.Equal(PageOf(before, 5).Subject, PageOf(book, 5).Subject);
        Assert.Equal((BookStatus.Idea, null), (book.Status, book.StatusNote));
        Assert.Equal(1, now.StoryPlan!.RewriteOf(5).Count);

        // The whole story and the owner's wish were sent; the pages next to it were compared.
        var asked = model.Asked.Last(r => r.PromptKey == "story.improve");
        Assert.Contains("Page 12:", asked.Prompt);
        Assert.Contains("let them laugh", asked.Prompt);
        var check = model.Asked.Last(r => r.PromptKey == "story.page-check");
        Assert.Contains("Page 4:", check.Prompt);
        Assert.Contains("Page 6:", check.Prompt);
        Assert.All(new[] { WordImprovement.PictureCheck, WordImprovement.LinkCheck }, name => Assert.True(PageOf(book, 5).Checks.Single(c => c.Name == name).Passed));

        // The AI wrote it, so it is no evidence of the owner's own writing.
        using var scope = services.Scope();
        Assert.False(await services.Db(scope).HumanEdits.AnyAsync(e => e.BookId == book.Id));
    }

    [Fact]
    public async Task A_fourth_rewrite_of_a_page_is_refused_and_another_page_still_has_its_own_three()
    {
        var n = 0;
        var model = new ImprovingModel { Lines = _ => [$"Dishu and Ruva try way number {++n}."] };
        await using var services = Services(model);
        var id = (await AtGateOneAsync(services)).Id;
        for (var i = 0; i < 3; i++)
        {
            await ImproveAsync(services, id, new ImproveRequest(2, ImproveKind.Page));
        }

        Assert.Contains("3 times", await RefusedAsync(services, id, new ImproveRequest(2, ImproveKind.Simpler)));
        Assert.Equal(3, model.Count("story.improve"));
        await RequestAsync(services, id, new ImproveRequest(3, ImproveKind.Page));
    }

    [Fact]
    public async Task Only_a_page_that_waits_for_the_owner_can_be_improved()
    {
        await using var services = Services(new ImprovingModel());
        var book = await AtGateTwoAsync(services);
        using (var scope = services.Scope())
        {
            await services.Get<DraftEditor>(scope).LockPagesAsync(book.Id, [3], true);
        }

        Assert.Contains("locked", await RefusedAsync(services, book.Id, new ImproveRequest(3, ImproveKind.Page)));
        Assert.Contains("can't be used", await RefusedAsync(services, book.Id, new ImproveRequest(4, ImproveKind.Ending)));
        Assert.Contains("can't be used", await RefusedAsync(services, book.Id, new ImproveRequest(4, ImproveKind.Paragraph, 1)));
        Assert.Contains("children's book", await RefusedAsync(services, book.Id, new ImproveRequest(4, ImproveKind.Page, Note: "add a gun")));
        Assert.Contains("no page", await RefusedAsync(services, book.Id, new ImproveRequest(99, ImproveKind.Page)));
        Assert.Null((await BookAsync(services, book.Id)).StatusNote);

        using (var scope = services.Scope())
        {
            await services.Get<BookWorkflow>(scope).ApproveDraftAsync(book.Id, "owner", null);
        }

        Assert.Contains("Gate 2", await RefusedAsync(services, book.Id, new ImproveRequest(4, ImproveKind.Page)));
    }

    [Fact]
    public async Task At_gate_2_the_picture_is_kept_the_files_are_made_again_and_a_mismatch_is_a_warning()
    {
        var model = new ImprovingModel { Lines = _ => ["Dishu and Ruva run along the beach."], MatchesPicture = false };
        await using var services = Services(model);
        var before = await AtGateTwoAsync(services);
        await RequestAsync(services, before.Id, new ImproveRequest(4, ImproveKind.Creative));

        // Nothing else can happen to the draft meanwhile.
        using (var scope = services.Scope())
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => services.Get<BookWorkflow>(scope).ApproveDraftAsync(before.Id, "owner", null));
            await Assert.ThrowsAsync<InvalidOperationException>(() => services.Get<DraftEditor>(scope).EditStoryTextAsync(before.Id, 1, "My words.", "owner", 1));
        }

        var book = await RunAsync(services, before.Id, new ImproveRequest(4, ImproveKind.Creative));
        var page = PageOf(book, 4);
        Assert.Equal(BookStatus.DraftReady, book.Status);
        Assert.Equal("Dishu and Ruva run along the beach.", page.Text);
        Assert.Equal((PageOf(before, 4).ImageAssetId, PageOf(before, 4).Subject, PageOf(before, 4).RedoCount), (page.ImageAssetId, page.Subject, page.RedoCount));
        Assert.False(StoryGenerator.PictureCheckFailed(page));
        Assert.Contains("beach", page.Checks.Single(c => c.Name == WordImprovement.PictureCheck && c.Failed).Detail);
        Assert.NotEqual(before.CurrentVersion!.InteriorPdfPath, book.CurrentVersion!.InteriorPdfPath);
        Assert.NotNull(book.CurrentVersion.InteriorPdfPath);

        // A change on another page keeps the warning; new words by hand on this page end it.
        using (var scope = services.Scope())
        {
            await services.Get<DraftEditor>(scope).EditStoryTextAsync(book.Id, 1, "Dishu and Ruva wake up early.", "owner", 1);
        }

        Assert.Contains(PageOf(await BookAsync(services, book.Id), 4).Checks, c => c.Name == WordImprovement.PictureCheck);
        using (var scope = services.Scope())
        {
            await services.Get<DraftEditor>(scope).EditStoryTextAsync(book.Id, 4, "Dishu and Ruva walk in the garden.", "owner", 1);
        }

        Assert.DoesNotContain(PageOf(await BookAsync(services, book.Id), 4).Checks, c => c.Name == WordImprovement.PictureCheck);
    }

    [Fact]
    public async Task Earlier_words_come_back_free_and_a_new_story_starts_a_new_list()
    {
        var model = new ImprovingModel { Lines = _ => ["Dishu and Ruva dance."] };
        await using var services = Services(model);
        var first = await AtGateOneAsync(services);
        var book = await ImproveAsync(services, first.Id, new ImproveRequest(2, ImproveKind.Page));
        Assert.Empty(WordImprovement.Earlier(book, 3));
        var earlier = Assert.Single(WordImprovement.Earlier(book, 2));
        Assert.Equal(PageOf(first, 2).Text, earlier.Words);
        Assert.Contains("improved by the AI", earlier.ReplacedBy);

        var calls = model.Asked.Count;
        using (var scope = services.Scope())
        {
            var improver = services.Get<StoryImprover>(scope);
            await Assert.ThrowsAsync<InvalidOperationException>(() => improver.UseEarlierAsync(book.Id, 2, 99, "owner"));
            await improver.UseEarlierAsync(book.Id, 2, earlier.Version, "owner");
            Assert.Equal(1, await services.Db(scope).HumanEdits.CountAsync(e => e.BookId == book.Id && e.Field == "Page 2 words"));
        }

        book = await BookAsync(services, book.Id);
        Assert.Equal(calls, model.Asked.Count);
        Assert.Equal(PageOf(first, 2).Text, PageOf(book, 2).Text);
        Assert.Equal((3, 1), (book.CurrentVersion!.Number, book.CurrentVersion.StoryPlan!.RewriteOf(2).Count));
        Assert.Equal("Dishu and Ruva dance.", Assert.Single(WordImprovement.Earlier(book, 2)).Words);

        // Another story: page 2 tells something else now.
        book.Versions.Add(new BookVersion { BookId = book.Id, Number = 4, ManuscriptJson = """{"other":1}""", Pages = [new Page { Number = 2, Text = "A cow sings." }] });
        Assert.Empty(WordImprovement.Earlier(book, 2));
    }

    [Fact]
    public async Task Unsafe_new_words_are_never_used()
    {
        var model = new ImprovingModel { Lines = _ => ["Dishu finds something shiny."] };
        await using var services = Services(model);
        var first = await AtGateOneAsync(services);
        model.Safe = false;
        var book = await ImproveAsync(services, first.Id, new ImproveRequest(2, ImproveKind.Page));

        Assert.Equal(first.Versions.Count, book.Versions.Count);
        Assert.Equal(PageOf(first, 2).Text, PageOf(book, 2).Text);
        Assert.Null(book.StatusNote);
        var rewrite = book.CurrentVersion!.StoryPlan!.RewriteOf(2);
        Assert.Equal(1, rewrite.Count);
        Assert.Contains("A knife", rewrite.Problem);
    }

    [Theory]
    [InlineData("story.improve", 2)]
    [InlineData("story.page-check", 1)]
    public async Task A_service_problem_keeps_the_words_and_a_paid_answer_is_not_paid_for_again(string failing, int written)
    {
        var model = new ImprovingModel { Lines = _ => ["Dishu and Ruva dance."] };
        await using var services = Services(model);
        var first = await AtGateOneAsync(services);
        model.FailKey = failing;
        var request = new ImproveRequest(2, ImproveKind.Page);
        var book = await ImproveAsync(services, first.Id, request);
        Assert.Equal(PageOf(first, 2).Text, PageOf(book, 2).Text);
        Assert.Null(book.StatusNote);
        Assert.Equal(0, book.CurrentVersion!.StoryPlan!.RewriteOf(2).Count);
        Assert.Contains("took longer", book.CurrentVersion.StoryPlan.RewriteOf(2).Problem);

        model.FailKey = null;
        book = await ImproveAsync(services, first.Id, request);
        Assert.Equal("Dishu and Ruva dance.", PageOf(book, 2).Text);
        Assert.Null(book.CurrentVersion!.StoryPlan!.RewriteOf(2).Problem);
        Assert.Equal(written, model.Count("story.improve"));
    }

    [Fact]
    public async Task A_book_rejected_meanwhile_is_left_alone()
    {
        var model = new ImprovingModel { Lines = _ => ["Dishu and Ruva dance."] };
        await using var services = Services(model);
        var first = await AtGateOneAsync(services);
        model.BeforeAnswer = async () =>
        {
            using var scope = services.Scope();
            await services.Get<BookWorkflow>(scope).RejectAsync(first.Id, "owner", "No kites");
        };
        var book = await ImproveAsync(services, first.Id, new ImproveRequest(2, ImproveKind.Page));
        Assert.Equal((BookStatus.Rejected, "No kites", first.Versions.Count), (book.Status, book.StatusNote, book.Versions.Count));
    }

    [Fact]
    public async Task Better_dialogue_in_a_comic_changes_only_the_bubbles()
    {
        var model = new ImprovingModel();
        await using var services = Services(model);
        var before = await AtGateTwoAsync(services, BookType.Comic);
        var number = before.CurrentVersion!.Pages.OrderBy(p => p.Number).First(p => ComicPageSpec.Parse(p.Text)!.Panels.Any(x => x.Bubbles.Count > 0)).Number;
        var old = ComicPageSpec.Parse(PageOf(before, number).Text)!;
        model.Lines = n => [.. StoryWords.Lines(PageOf(before, n)).Select((_, i) => $"New {i}")];
        var book = await ImproveAsync(services, before.Id, new ImproveRequest(number, ImproveKind.Dialogue));

        var now = ComicPageSpec.Parse(PageOf(book, number).Text)!;
        Assert.Equal(old.Layout, now.Layout);
        Assert.Equal(old.Panels.Select(p => (p.Scene, p.Narration, p.Sound, p.PictureAssetId)), now.Panels.Select(p => (p.Scene, p.Narration, p.Sound, p.PictureAssetId)));
        Assert.Equal(old.Panels.SelectMany(p => p.Bubbles).Select(b => (b.Speaker, b.Side, b.Kind, b.Place)), now.Panels.SelectMany(p => p.Bubbles).Select(b => (b.Speaker, b.Side, b.Kind, b.Place)));
        Assert.All(now.Panels.SelectMany(p => p.Bubbles), b => Assert.StartsWith("New ", b.Words));

        // Going back brings the words, and keeps the scenes.
        using (var scope = services.Scope())
        {
            await services.Get<StoryImprover>(scope).UseEarlierAsync(book.Id, number, WordImprovement.Earlier(book, number)[0].Version, "owner");
        }

        Assert.Equal(old.PlainText(), ComicPageSpec.Parse(PageOf(await BookAsync(services, book.Id), number).Text)!.PlainText());
    }

    [Fact]
    public async Task One_paragraph_of_a_collection_story_changes_and_an_approved_story_does_not()
    {
        var model = new ImprovingModel();
        await using var services = Services(model);
        Guid id;
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SeedAsync();
            var workflow = services.Get<BookWorkflow>(scope);
            id = (await workflow.CreateIdeaAsync(new NewIdea(BookType.StoryCollection, "Calm evenings", "", "home", "3-6", 3, null, null), "owner")).Id;
            var collections = services.Get<CollectionGenerator>(scope);
            await collections.PrepareIdeaAsync(id, null);
            await workflow.ApproveIdeaAsync(id, "owner", null);
            await collections.GenerateAsync(id);
            await workflow.ApproveStoryChartAsync(id, "owner");
            await collections.GenerateAsync(id);
        }

        var before = await BookAsync(services, id);
        var page = before.CurrentVersion!.StoryPages(1).First(p => StoryWords.Lines(p).Count > 1);
        var lines = StoryWords.Lines(page);
        model.Lines = _ => [.. lines.Select((_, i) => $"New paragraph {i + 1}.")];
        var request = new ImproveRequest(page.Number, ImproveKind.Paragraph, 2);
        await RequestAsync(services, id, request);
        using (var scope = services.Scope())
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => services.Get<StoryCollectionWorkflow>(scope).ApproveWordsAsync(id, 1, "owner"));
        }

        var book = await RunAsync(services, id, request);
        Assert.Equal(lines.Select((l, i) => i == 1 ? "New paragraph 2." : l), StoryWords.Lines(PageOf(book, page.Number)));
        Assert.Equal(StoryPartState.WordsReady, book.CurrentVersion!.StoryParts.Single(p => p.Number == 1).State);
        Assert.StartsWith("Waiting for you: story 1", book.StatusNote);

        using (var scope = services.Scope())
        {
            var (stories, collections) = (services.Get<StoryCollectionWorkflow>(scope), services.Get<CollectionGenerator>(scope));
            await stories.ApproveWordsAsync(id, 1, "owner");
            await collections.GenerateAsync(id);
            await stories.ApprovePicturesAsync(id, 1, "owner");
            await collections.GenerateAsync(id);
        }

        Assert.Contains("approved", await RefusedAsync(services, id, request));
    }

    [Fact]
    public void An_answer_that_changes_nothing_or_is_too_long_is_not_accepted()
    {
        var page = new Page { Number = 2, Text = "The kite flies." };
        var request = new ImproveRequest(2, ImproveKind.Page);
        Assert.Contains("same words", WordImprovement.Problem(page, request, ["The kite flies. "], "3-6"));
        Assert.Contains("more than", WordImprovement.Problem(page, request, [string.Join(' ', Enumerable.Repeat("fly", 200))], "3-6"));
        Assert.Contains("must keep", WordImprovement.Problem(page, request, ["One.", "Two."], "3-6"));
        Assert.Null(WordImprovement.Problem(page, request, ["The kite dances."], "3-6"));

        var story = new Page { Number = 1, StoryNumber = 1, Text = "One.\n\nTwo." };
        Assert.Contains("must keep", WordImprovement.Problem(story, new ImproveRequest(1, ImproveKind.Paragraph, 2), ["One."], "3-6"));
        Assert.Null(WordImprovement.Problem(story, request, ["One long paragraph."], "3-6"));
    }
}
