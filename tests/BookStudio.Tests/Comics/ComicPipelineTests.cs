using BookStudio.Core.Books;
using BookStudio.Core.Comics;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Layout;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Stories;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Comics;

/// <summary>A comic story book (Phase 22) through the gates with the fake AI: the script first with no picture,
/// the chart, one picture per page cut into panels and lettered by the app, 8.5 × 11 in files, edits, panel redraws
/// and an edition in another language.</summary>
public sealed class ComicPipelineTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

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

    private static async Task<Guid> ComicIdeaAsync(TestServices services, int pages = 12, HeroPresence? cast = null, string language = "English")
    {
        await Step(services, sp => sp.GetRequiredService<PromptLibrary>().SeedAsync());
        Guid id = default;
        await Step(services, async sp =>
        {
            var book = await sp.GetRequiredService<BookWorkflow>().CreateIdeaAsync(
                new NewIdea(BookType.Comic, "Dishu and Ruva find a lost puppy at the temple festival", "", "Festival", "5-8", pages, null, null, language, cast), "owner");
            id = book.Id;
            await sp.GetRequiredService<StoryGenerator>().PrepareIdeaAsync(id, null);
        });
        return id;
    }

    private static async Task<Guid> ComicAtGate2Async(TestServices services, int pages = 12, HeroPresence? cast = null)
    {
        var id = await ComicIdeaAsync(services, pages, cast);
        await Step(services, sp => sp.GetRequiredService<BookWorkflow>().ApproveIdeaAsync(id, "owner", null));
        await Step(services, sp => sp.GetRequiredService<StoryGenerator>().GenerateAsync(id));
        await Step(services, sp => sp.GetRequiredService<BookWorkflow>().ApproveStoryChartAsync(id, "owner"));
        await Step(services, sp => sp.GetRequiredService<StoryGenerator>().GenerateAsync(id));
        return id;
    }

    [Fact]
    public async Task The_script_is_written_for_gate_1_with_panels_and_bubbles_and_no_picture()
    {
        await using var services = new TestServices(database);
        var id = await ComicIdeaAsync(services, pages: 12);

        var book = await BookAsync(services, id);
        Assert.Equal(BookStatus.Idea, book.Status);
        Assert.Equal(HeroPresence.EveryPage, book.HeroPresence);
        var version = book.CurrentVersion!;
        Assert.Equal(12, version.Pages.Count);
        Assert.All(version.Pages, p =>
        {
            var spec = ComicPageSpec.Parse(p.Text);
            Assert.NotNull(spec);
            Assert.InRange(spec.Panels.Count, 3, 4);
            Assert.Equal(spec.Panels.Count, ComicLayouts.For(spec.Layout, spec.Panels.Count).PanelCount);
            Assert.All(spec.Panels, panel => Assert.NotEmpty(panel.Bubbles));
            Assert.Null(p.ImageAssetId);
            Assert.Contains(p.Checks, c => c.Name == "Words fit the age" && c.Passed);
            Assert.Contains(p.Checks, c => c.Name == "Safe subject" && c.Passed);
        });
        Assert.Contains(version.Pages[0].Checks, c => c.Name == "Heroes in the story" && c.Passed);
        Assert.Contains("Dishu", version.Hero);
        using var scope = services.Scope();
        Assert.Equal(["story plan", "comic script", "visual bible", "story safety check", "story review"], (await services.Db(scope).Costs.Where(c => c.BookId == id).OrderBy(c => c.At).ThenBy(c => c.Id).Select(c => c.Purpose).ToListAsync()).Take(5));
        Assert.Equal(0, await services.Db(scope).Assets.CountAsync(a => a.BookId == id));

        // The Gate 1 estimate: about ₹7 a page at today's prices is checked in the cost tests; here it is shown.
        Assert.True(services.Get<CostEstimator>(scope).EstimateComicInr(book) >= 0);
    }

    [Fact]
    public async Task A_comic_with_its_own_characters_has_no_dishu_and_ruva_anywhere()
    {
        await using var services = new TestServices(database);
        var id = await ComicIdeaAsync(services, pages: 12, cast: HeroPresence.None);

        var book = await BookAsync(services, id);
        Assert.Equal(HeroPresence.None, book.HeroPresence);
        var version = book.CurrentVersion!;
        Assert.DoesNotContain("Dishu", version.Hero ?? "");
        Assert.Contains("Mira", version.Hero);
        Assert.Contains(version.Pages[0].Checks, c => c.Name == "Heroes in the story" && c.Passed);
        Assert.All(version.Pages, p => Assert.False(p.WithHeroes));
    }

    [Fact]
    public async Task Pages_are_drawn_once_each_cut_into_panels_lettered_and_laid_out_at_8_5_by_11()
    {
        await using var services = new TestServices(database);
        var id = await ComicAtGate2Async(services, pages: 12);

        var book = await BookAsync(services, id);
        Assert.Equal(BookStatus.DraftReady, book.Status);
        var version = book.CurrentVersion!;
        using var scope = services.Scope();
        var pictures = await services.Db(scope).Assets.Where(a => a.BookId == id && a.Kind == AssetKind.Illustration).ToListAsync();
        Assert.Equal(12, pictures.Count);
        Assert.All(pictures, a =>
        {
            Assert.Equal("comic.page-picture", a.PromptKey);
            Assert.Contains("story chart", a.Prompt);
            Assert.Contains("Layout: ", a.Prompt);
            Assert.Contains("on the left", a.Prompt);
        });
        Assert.All(version.Pages, p =>
        {
            Assert.Contains(p.Checks, c => c.Name == "Panels found" && c.Passed);
            Assert.Contains(p.Checks, c => c.Name == "Bubbles fit" && c.Passed);
            Assert.Contains(p.Checks, c => c.Name == "Vision check");
            Assert.True(File.Exists(Path.Combine(services.FilesRoot, BookFiles.ComicPage(id, version.Number, p.Number))));
        });

        var interior = PdfInspector.Read(await File.ReadAllBytesAsync(Path.Combine(services.FilesRoot, version.InteriorPdfPath!)));
        Assert.Equal(ComicRules.InteriorPages(12), interior.PageCount);
        Assert.All(interior.PageSizes, s => { Assert.Equal(8.625, s.Width, 2); Assert.Equal(11.25, s.Height, 2); });
        var checks = await services.Get<PrintChecker>(scope).CheckAsync(version, type: BookType.Comic);
        Assert.All(checks, c => Assert.True(c.Passed, $"{c.Name}: {c.Detail}"));
        foreach (var size in PrintableSize.All)
        {
            Assert.True(File.Exists(Path.Combine(services.FilesRoot, BookFiles.Printable(id, version.Number, size))));
        }
    }

    [Fact]
    public async Task Editing_a_bubble_is_free_and_redrawing_one_panel_keeps_the_rest_of_the_page()
    {
        await using var services = new TestServices(database);
        var id = await ComicAtGate2Async(services, pages: 12);

        int costs = 0, before = 0;
        await Step(services, async sp =>
        {
            costs = await sp.GetRequiredService<Infrastructure.Data.BookStudioDbContext>().Costs.CountAsync(c => c.BookId == id);
            var book = await sp.GetRequiredService<Infrastructure.Data.BookStudioDbContext>().Books.Include(b => b.Versions).ThenInclude(v => v.Pages).SingleAsync(b => b.Id == id);
            before = book.CurrentVersion!.Number;
            var spec = ComicPageSpec.Parse(book.CurrentVersion.Pages.Single(p => p.Number == 2).Text)!;
            var panels = spec.Panels.ToList();
            panels[0] = panels[0] with
            {
                Bubbles = [panels[0].Bubbles[0] with { Words = "Look, a puppy!", Place = "bottom-left", Kind = BubbleKind.Shout }],
                Scene = "Someone tried to change the scene",
            };
            await sp.GetRequiredService<DraftEditor>().EditComicAsync(id, 2, spec with { Panels = panels }, "owner", 15);
        });

        var edited = await BookAsync(services, id);
        var page = ComicPageSpec.Parse(edited.CurrentVersion!.Pages.Single(p => p.Number == 2).Text)!;
        Assert.Equal("Look, a puppy!", page.Panels[0].Bubbles.Single().Words);
        Assert.Equal("bottom-left", page.Panels[0].Bubbles.Single().Place);
        Assert.Equal(BubbleKind.Shout, page.Panels[0].Bubbles.Single().Kind);
        Assert.NotEqual("Someone tried to change the scene", page.Panels[0].Scene);
        Assert.Equal(before + 1, edited.CurrentVersion.Number);
        using (var scope = services.Scope())
        {
            Assert.Equal(costs, await services.Db(scope).Costs.CountAsync(c => c.BookId == id));
            Assert.Equal(1, await services.Db(scope).HumanEdits.CountAsync(e => e.BookId == id && e.Field == "Page 2 bubbles"));
        }

        var pagePicture = edited.CurrentVersion.Pages.Single(p => p.Number == 2).ImageAssetId;
        await Step(services, sp => sp.GetRequiredService<DraftEditor>().RedrawComicAsync(id, 2, 3, "Make the puppy smaller", now: true, "owner", 10));
        Assert.Contains("RedoPages", services.Jobs.Names);
        await Step(services, sp => sp.GetRequiredService<StoryGenerator>().RedoPagesAsync(id));

        var redrawn = await BookAsync(services, id);
        Assert.Equal(BookStatus.DraftReady, redrawn.Status);
        var redrawnPage = redrawn.CurrentVersion!.Pages.Single(p => p.Number == 2);
        var spec2 = ComicPageSpec.Parse(redrawnPage.Text)!;
        Assert.Equal(pagePicture, redrawnPage.ImageAssetId);
        Assert.NotNull(spec2.Panels[2].PictureAssetId);
        Assert.Null(spec2.RedoPanel);
        Assert.Equal(1, redrawnPage.RedoCount);
        using (var scope = services.Scope())
        {
            var panel = await services.Db(scope).Assets.SingleAsync(a => a.Id == spec2.Panels[2].PictureAssetId);
            Assert.Equal(AssetKind.ComicPanel, panel.Kind);
            Assert.Equal("comic.panel-picture", panel.PromptKey);
            Assert.Contains("smaller", panel.Prompt);
        }
    }

    [Fact]
    public async Task Changing_a_page_layout_keeps_the_pictures_for_free_or_redraws_the_page()
    {
        await using var services = new TestServices(database);
        var id = await ComicAtGate2Async(services, pages: 12);
        var start = await BookAsync(services, id);
        var page = start.CurrentVersion!.Pages.OrderBy(p => p.Number).First(p => ComicPageSpec.Parse(p.Text)!.Panels.Count == 3);
        var spec = ComicPageSpec.Parse(page.Text)!;
        var target = ComicLayouts.Matching(3).First(l => l.Name != ComicLayouts.For(spec.Layout, 3).Name).Name;

        int costs = 0;
        await Step(services, async sp =>
        {
            costs = await sp.GetRequiredService<Infrastructure.Data.BookStudioDbContext>().Costs.CountAsync(c => c.BookId == id);
            await sp.GetRequiredService<DraftEditor>().ChangeComicLayoutAsync(id, page.Number, target, redraw: false, null, now: false, "owner", 5);
        });

        var free = await BookAsync(services, id);
        var freePage = free.CurrentVersion!.Pages.Single(p => p.Number == page.Number);
        var freeSpec = ComicPageSpec.Parse(freePage.Text)!;
        Assert.Equal(target, freeSpec.Layout);
        Assert.Equal(start.CurrentVersion.Number + 1, free.CurrentVersion.Number);
        Assert.Equal(page.ImageAssetId, freePage.ImageAssetId);
        Assert.All(freeSpec.Panels, p => Assert.NotNull(p.PictureAssetId));
        Assert.Equal(spec.Panels.Select(p => p.Scene), freeSpec.Panels.Select(p => p.Scene));
        Assert.Equal(0, freePage.RedoCount);
        using (var scope = services.Scope())
        {
            var db = services.Db(scope);
            Assert.Equal(costs, await db.Costs.CountAsync(c => c.BookId == id));
            Assert.Equal(3, await db.Assets.CountAsync(a => a.BookId == id && a.Origin == AssetOrigins.Cut && a.Kind == AssetKind.ComicPanel));
            Assert.Equal(1, await db.HumanEdits.CountAsync(e => e.BookId == id && e.Field == $"Page {page.Number} layout"));
        }

        // A layout with another number of panels is refused.
        await Assert.ThrowsAsync<InvalidOperationException>(() => Step(services, sp => sp.GetRequiredService<DraftEditor>().ChangeComicLayoutAsync(id, page.Number, ComicLayouts.Four, false, null, false, "owner", 1)));

        // Redrawing in a layout draws the whole page again and drops the cut panels.
        var back = ComicLayouts.For(spec.Layout, 3).Name;
        await Step(services, sp => sp.GetRequiredService<DraftEditor>().ChangeComicLayoutAsync(id, page.Number, back, redraw: true, "bigger puppy", now: true, "owner", 5));
        Assert.Contains("RedoPages", services.Jobs.Names);
        await Step(services, sp => sp.GetRequiredService<StoryGenerator>().RedoPagesAsync(id));
        var redrawn = await BookAsync(services, id);
        var redrawnPage = redrawn.CurrentVersion!.Pages.Single(p => p.Number == page.Number);
        var redrawnSpec = ComicPageSpec.Parse(redrawnPage.Text)!;
        Assert.Equal(BookStatus.DraftReady, redrawn.Status);
        Assert.Equal(back, redrawnSpec.Layout);
        Assert.All(redrawnSpec.Panels, p => Assert.Null(p.PictureAssetId));
        Assert.NotEqual(page.ImageAssetId, redrawnPage.ImageAssetId);
        Assert.Equal(1, redrawnPage.RedoCount);
        using (var scope = services.Scope())
        {
            var asset = await services.Db(scope).Assets.SingleAsync(a => a.Id == redrawnPage.ImageAssetId);
            Assert.Contains("New layout", asset.Prompt);
        }
    }

    [Fact]
    public async Task The_owners_comic_word_limits_from_settings_are_used_for_the_script_and_the_check()
    {
        await using var services = new TestServices(database);
        await Step(services, async sp =>
        {
            var store = sp.GetRequiredService<BookStudio.Infrastructure.Settings.BookDefaultsStore>();
            var settings = await store.GetAsync();
            settings.ComicLimits.UpToEight = new ComicRules.Limits(4, 2, 3, 3);
            Assert.Null(await store.SaveAsync(settings));
        });

        var id = await ComicAtGate2Async(services, pages: 12);
        var book = await BookAsync(services, id);
        var check = book.CurrentVersion!.Pages.OrderBy(p => p.Number).First().Checks.Single(c => c.Name == "Words fit the age");
        Assert.False(check.Passed);
        Assert.Contains("up to 3", check.Detail);
    }

    [Fact]
    public async Task A_tamil_edition_reuses_the_pictures_and_letters_the_translated_bubbles()
    {
        await using var services = new TestServices(database);
        var sourceId = await ComicAtGate2Async(services, pages: 12);
        await Step(services, sp => sp.GetRequiredService<BookWorkflow>().ApproveDraftAsync(sourceId, "owner", null));

        Guid editionId = default;
        await Step(services, async sp => editionId = (await sp.GetRequiredService<BookWorkflow>().MakeEditionAsync(sourceId, "Tamil", "owner")).Id);
        await Step(services, sp => sp.GetRequiredService<EditionMaker>().MakeAsync(editionId));

        var source = await BookAsync(services, sourceId);
        var edition = await BookAsync(services, editionId);
        Assert.Equal(BookStatus.DraftReady, edition.Status);
        var original = source.CurrentVersion!.Pages.OrderBy(p => p.Number).ToList();
        var translated = edition.CurrentVersion!.Pages.OrderBy(p => p.Number).ToList();
        for (var i = 0; i < original.Count; i++)
        {
            Assert.Equal(original[i].ImageAssetId, translated[i].ImageAssetId);
            var before = ComicPageSpec.Parse(original[i].Text)!;
            var after = ComicPageSpec.Parse(translated[i].Text)!;
            Assert.Equal(before.Layout, after.Layout);
            Assert.Equal(before.Panels.Select(p => p.Scene), after.Panels.Select(p => p.Scene));
            Assert.All(after.Texts(), t => Assert.StartsWith("[Tamil]", t));
            Assert.Equal(before.Texts().Count, after.Texts().Count);
        }

        using var scope = services.Scope();
        Assert.Equal(0, await services.Db(scope).Assets.CountAsync(a => a.BookId == editionId && a.Kind == AssetKind.Illustration));
    }
}
