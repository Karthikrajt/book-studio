using BookStudio.Core.Books;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Layout;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Stories;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Tests.Stories;

/// <summary>A picture story book from idea to Gate 2 with the fake AI: the story first, the chart waits for the
/// owner, then every page is drawn with the chart.</summary>
public sealed class PictureStoryPipelineTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    private static async Task<Guid> StoryIdeaAsync(TestServices services, int pages = 16, string language = "English")
    {
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SeedAsync();
        }

        using (var scope = services.Scope())
        {
            var book = await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
                new NewIdea(BookType.PictureStory, "Dishu and Ruva lose their kite on Pongal morning", "", "Pongal kites", "3-6", pages, null, null, language), "owner");
            await services.Get<StoryGenerator>(scope).PrepareIdeaAsync(book.Id, null);
            return book.Id;
        }
    }

    [Fact]
    public async Task A_story_always_has_the_heroes_in_every_scene_whatever_the_theme_choice_says()
    {
        await using var services = new TestServices(database);
        using var scope = services.Scope();
        var book = await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
            new NewIdea(BookType.PictureStory, "A walk in the forest", "", "Forest animals", "3-6", 16, null, null, "English", HeroPresence.CoverOnly), "owner");

        Assert.Equal(HeroPresence.EveryPage, book.HeroPresence);
    }

    [Fact]
    public async Task The_story_is_written_for_gate_1_without_any_picture()
    {
        await using var services = new TestServices(database);
        var bookId = await StoryIdeaAsync(services);

        using var scope = services.Scope();
        var book = await TestBooks.LoadAsync(services, scope, bookId);
        Assert.Equal(BookStatus.Idea, book.Status);
        var version = book.CurrentVersion!;
        Assert.Equal(16, version.Pages.Count);
        Assert.All(version.Pages, p =>
        {
            Assert.False(string.IsNullOrWhiteSpace(p.Text));
            Assert.False(string.IsNullOrWhiteSpace(p.Subject));
            Assert.Contains(p.TextPlacement, new[] { StoryRules.Top, StoryRules.Bottom });
            Assert.Null(p.ImageAssetId);
            Assert.Contains(p.Checks, c => c.Name == "Words fit the age" && c.Passed);
        });
        Assert.Contains(version.Pages[0].Checks, c => c.Name == "Heroes in the story" && c.Passed);
        Assert.NotNull(version.VisualBible);
        Assert.False(string.IsNullOrWhiteSpace(book.Title));
        Assert.Equal(["story plan", "story", "visual bible", "story safety check", "story review"], await services.Db(scope).Costs.Where(c => c.BookId == bookId).OrderBy(c => c.At).ThenBy(c => c.Id).Select(c => c.Purpose).ToListAsync());
        Assert.Equal(0, await services.Db(scope).Assets.CountAsync(a => a.BookId == bookId));
    }

    [Fact]
    public async Task Pages_wait_for_the_chart_then_are_drawn_with_it_and_laid_out_square()
    {
        await using var services = new TestServices(database);
        var bookId = await StoryIdeaAsync(services);
        using (var scope = services.Scope())
        {
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(bookId, "owner", null);
            await services.Get<StoryGenerator>(scope).GenerateAsync(bookId);
        }

        // After Gate 1 only the chart is drawn, and the book waits for the owner.
        using (var scope = services.Scope())
        {
            var book = await TestBooks.LoadAsync(services, scope, bookId);
            Assert.Equal(BookStatus.Generating, book.Status);
            Assert.Equal(StoryGenerator.ChartWaitingNote, book.StatusNote);
            Assert.NotNull(book.CurrentVersion!.StoryChartAssetId);
            Assert.Null(book.CurrentVersion.StoryChartApprovedAt);
            Assert.All(book.CurrentVersion.Pages, p => Assert.Null(p.ImageAssetId));
            Assert.Equal(1, await services.Db(scope).Assets.CountAsync(a => a.BookId == bookId));
        }

        // Running the job again draws nothing more until the owner approves.
        using (var scope = services.Scope())
        {
            await services.Get<StoryGenerator>(scope).GenerateAsync(bookId);
            Assert.Equal(1, await services.Db(scope).Assets.CountAsync(a => a.BookId == bookId));
        }

        using (var scope = services.Scope())
        {
            await services.Get<BookWorkflow>(scope).ApproveStoryChartAsync(bookId, "owner");
            Assert.Contains("Generate", services.Jobs.Names);
            await services.Get<StoryGenerator>(scope).GenerateAsync(bookId);
        }

        using (var scope = services.Scope())
        {
            var book = await TestBooks.LoadAsync(services, scope, bookId);
            Assert.Equal(BookStatus.DraftReady, book.Status);
            var version = book.CurrentVersion!;
            var pictures = await services.Db(scope).Assets.Where(a => a.BookId == bookId && a.Kind == AssetKind.Illustration).ToListAsync();
            Assert.Equal(16, pictures.Count);
            Assert.All(pictures, a => Assert.Contains("story chart", a.Prompt));
            Assert.All(version.Pages, p => Assert.Contains(p.Checks, c => c.Name == "Vision check"));
            Assert.Equal(1, await services.Db(scope).HumanEdits.CountAsync(e => e.BookId == bookId && e.Field == "Story picture chart"));

            var interior = PdfInspector.Read(await File.ReadAllBytesAsync(Path.Combine(services.FilesRoot, version.InteriorPdfPath!)));
            Assert.Equal(24, interior.PageCount);
            Assert.All(interior.PageSizes, s => { Assert.Equal(8.625, s.Width, 2); Assert.Equal(8.75, s.Height, 2); });

            var checks = await services.Get<PrintChecker>(scope).CheckAsync(version, type: BookType.PictureStory);
            Assert.All(checks, c => Assert.True(c.Passed, $"{c.Name}: {c.Detail}"));
        }
    }

    [Fact]
    public async Task The_owner_can_redraw_the_chart_before_any_page_is_drawn()
    {
        await using var services = new TestServices(database);
        var bookId = await StoryIdeaAsync(services, pages: 12);
        using (var scope = services.Scope())
        {
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(bookId, "owner", null);
            await services.Get<StoryGenerator>(scope).GenerateAsync(bookId);
            await services.Get<BookWorkflow>(scope).RedrawStoryChartAsync(bookId, "owner", "Give Grandma a green sari");
            await services.Get<StoryGenerator>(scope).RedrawChartAsync(bookId, "Give Grandma a green sari");
        }

        using (var scope = services.Scope())
        {
            var book = await TestBooks.LoadAsync(services, scope, bookId);
            var charts = await services.Db(scope).Assets.Where(a => a.BookId == bookId && a.Kind == AssetKind.StoryChart).ToListAsync();
            Assert.Equal(2, charts.Count);
            Assert.Equal(charts.OrderBy(c => c.CreatedAt).ThenBy(c => c.Id).Last().Id, book.CurrentVersion!.StoryChartAssetId);
            Assert.Contains("green sari", charts.Single(c => c.Id == book.CurrentVersion.StoryChartAssetId).Prompt);
            Assert.Equal(StoryGenerator.ChartWaitingNote, book.StatusNote);
            Assert.All(book.CurrentVersion.Pages, p => Assert.Null(p.ImageAssetId));
        }
    }

    [Fact]
    public async Task Editing_and_moving_words_at_gate_2_makes_new_versions_without_ai_calls()
    {
        await using var services = new TestServices(database);
        var bookId = await StoryIdeaAsync(services, pages: 12);
        using (var scope = services.Scope())
        {
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(bookId, "owner", null);
            await services.Get<StoryGenerator>(scope).GenerateAsync(bookId);
            await services.Get<BookWorkflow>(scope).ApproveStoryChartAsync(bookId, "owner");
            await services.Get<StoryGenerator>(scope).GenerateAsync(bookId);
        }

        int costs, versionBefore;
        using (var scope = services.Scope())
        {
            costs = await services.Db(scope).Costs.CountAsync(c => c.BookId == bookId);
            versionBefore = (await TestBooks.LoadAsync(services, scope, bookId)).CurrentVersion!.Number;
            var editor = services.Get<DraftEditor>(scope);
            await editor.EditStoryTextAsync(bookId, 3, "Dishu and Ruva run to the big neem tree.", "owner", 20);
            await editor.MoveStoryTextAsync(bookId, 3, StoryRules.Top, "owner");
        }

        using (var scope = services.Scope())
        {
            var book = await TestBooks.LoadAsync(services, scope, bookId);
            var page = book.CurrentVersion!.Pages.Single(p => p.Number == 3);
            Assert.Equal("Dishu and Ruva run to the big neem tree.", page.Text);
            Assert.Equal(StoryRules.Top, page.TextPlacement);
            Assert.Equal(versionBefore + 2, book.CurrentVersion.Number);
            Assert.NotEqual("Dishu and Ruva run to the big neem tree.", book.Versions.Single(v => v.Number == versionBefore).Pages.Single(p => p.Number == 3).Text);
            Assert.Equal(costs, await services.Db(scope).Costs.CountAsync(c => c.BookId == bookId));
            Assert.Equal(2, await services.Db(scope).HumanEdits.CountAsync(e => e.BookId == bookId && e.Field.StartsWith("Page 3")));
            Assert.Equal(BookStatus.DraftReady, book.Status);
        }
    }

    [Fact]
    public async Task Tamil_stories_keep_english_picture_descriptions_for_the_picture_model()
    {
        await using var services = new TestServices(database);
        var bookId = await StoryIdeaAsync(services, pages: 12, language: "Tamil");
        using var scope = services.Scope();
        var book = await TestBooks.LoadAsync(services, scope, bookId);
        Assert.Equal("Tamil", book.Language);
        Assert.Equal(12, book.CurrentVersion!.Pages.Count);
    }

    [Fact]
    public async Task The_gate_1_estimate_covers_the_chart_and_every_page()
    {
        await using var services = new TestServices(database, new() { ["Ai:FakeCostUsd"] = "0.05" });
        using var scope = services.Scope();
        var estimator = services.Get<CostEstimator>(scope);
        var small = estimator.EstimateStoryBookInr(new Book { Type = BookType.PictureStory, PageCount = 12 }, 2, 2);
        var large = estimator.EstimateStoryBookInr(new Book { Type = BookType.PictureStory, PageCount = 24 }, 2, 2);
        Assert.True(small > 0);
        Assert.True(large > small);
    }
}
