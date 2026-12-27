using BookStudio.Core.Books;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Tests.Books;

/// <summary>Phase 5: earlier drawings, group redraws and locks, the redraw estimate and drawing progress.</summary>
public sealed class PageEngineTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    [Fact]
    public async Task An_earlier_drawing_comes_back_free_in_a_new_version()
    {
        await using var services = new TestServices(database, new() { ["Ai:FakeCostUsd"] = "0.01" });
        var bookId = await TestBooks.DraftAsync(services);
        Guid first;
        using (var scope = services.Scope())
        {
            var book = await TestBooks.LoadAsync(services, scope, bookId);
            first = book.CurrentVersion!.Pages.Single(p => p.Number == 2).ImageAssetId!.Value;
            Assert.Equal(AssetOrigins.First, (await services.Db(scope).Assets.SingleAsync(a => a.Id == first)).Origin);
            await services.Get<DraftEditor>(scope).RedrawPageAsync(bookId, 2, null, "make it bigger", now: true, "owner", 10);
        }

        using (var scope = services.Scope())
        {
            await services.Get<ColouringGenerator>(scope).RedoPagesAsync(bookId);
        }

        int costsBefore, redos;
        using (var scope = services.Scope())
        {
            var history = await services.Get<DraftEditor>(scope).PageHistoryAsync(bookId, 2);
            Assert.Equal(2, history.Count);
            Assert.True(history[0].Current);
            Assert.Equal("Your redraw", history[0].Origin);
            Assert.Equal(first, history[1].Asset.Id);
            costsBefore = await services.Db(scope).Costs.CountAsync();
            redos = (await TestBooks.LoadAsync(services, scope, bookId)).CurrentVersion!.Pages.Single(p => p.Number == 2).RedoCount;
            await services.Get<DraftEditor>(scope).UseEarlierDrawingAsync(bookId, 2, first, "owner", 5);
        }

        using (var scope = services.Scope())
        {
            var book = await TestBooks.LoadAsync(services, scope, bookId);
            var page = book.CurrentVersion!.Pages.Single(p => p.Number == 2);
            Assert.Equal(first, page.ImageAssetId);
            Assert.Equal(redos, page.RedoCount);
            Assert.Equal(costsBefore, await services.Db(scope).Costs.CountAsync());
            Assert.Contains(await services.Db(scope).HumanEdits.Select(e => e.After).ToListAsync(), a => a.StartsWith("Earlier drawing"));
            Assert.True(book.Versions.Count >= 3);
        }
    }

    [Fact]
    public async Task A_locked_page_cannot_take_an_earlier_drawing()
    {
        await using var services = new TestServices(database);
        var bookId = await TestBooks.DraftAsync(services);
        using var scope = services.Scope();
        var editor = services.Get<DraftEditor>(scope);
        await editor.LockPagesAsync(bookId, [3], locked: true);
        var drawing = (await editor.PageHistoryAsync(bookId, 3)).Single().Asset.Id;
        var other = (await editor.PageHistoryAsync(bookId, 4)).Single().Asset.Id;

        await Assert.ThrowsAsync<InvalidOperationException>(() => editor.UseEarlierDrawingAsync(bookId, 3, other, "owner", 1));
        await editor.UseEarlierDrawingAsync(bookId, 3, drawing, "owner", 1);     // already on the page: nothing to do
    }

    [Fact]
    public async Task A_group_redraw_marks_only_pages_that_can_be_redrawn_and_starts_one_job()
    {
        await using var services = new TestServices(database);
        var bookId = await TestBooks.DraftAsync(services);
        using (var scope = services.Scope())
        {
            var book = await TestBooks.LoadAsync(services, scope, bookId);
            book.CurrentVersion!.Pages.Single(p => p.Number == 2).Locked = true;
            book.CurrentVersion.Pages.Single(p => p.Number == 3).RedoCount = Page.MaxRedos;
            var flagged = book.CurrentVersion.Pages.Single(p => p.Number == 4);
            flagged.Checks = [new PageCheck { Name = "Clean lines", Passed = false, Detail = "lines too thin" }];
            await services.Db(scope).SaveChangesAsync();
        }

        var jobsBefore = services.Jobs.Names.Count(n => n == "RedoPages");
        using (var scope = services.Scope())
        {
            var result = await services.Get<DraftEditor>(scope).RedrawPagesAsync(bookId, [1, 2, 3, 4], null, "owner", 20);
            Assert.Equal([1, 4], result.Marked);
            Assert.Equal(["page 2 (locked)", "page 3 (no redraws left)"], result.Skipped);
        }

        using (var scope = services.Scope())
        {
            var book = await TestBooks.LoadAsync(services, scope, bookId);
            Assert.Equal(BookStatus.Generating, book.Status);
            var pages = book.CurrentVersion!.Pages;
            Assert.Equal("Fix: lines too thin", pages.Single(p => p.Number == 4).RedoNote);
            Assert.True(pages.Single(p => p.Number == 1).RedoRequested);
            Assert.False(pages.Single(p => p.Number == 5).RedoRequested);
            Assert.Equal(jobsBefore + 1, services.Jobs.Names.Count(n => n == "RedoPages"));

            var progress = DrawingProgress.For(book)!;
            Assert.Equal("Redrawing 2 page(s)", progress.Stage);
        }
    }

    [Fact]
    public async Task A_group_note_with_unsafe_words_is_refused()
    {
        await using var services = new TestServices(database);
        var bookId = await TestBooks.DraftAsync(services);
        using var scope = services.Scope();
        await Assert.ThrowsAsync<InvalidOperationException>(() => services.Get<DraftEditor>(scope).RedrawPagesAsync(bookId, [1], "add a scary ghost", "owner", 1));
    }

    [Fact]
    public async Task The_redraw_estimate_is_the_price_of_each_page_times_the_pages()
    {
        await using var services = new TestServices(database, new() { ["Ai:FakeCostUsd"] = "0.05" });
        using var scope = services.Scope();
        var estimator = services.Get<CostEstimator>(scope);
        Assert.Equal(estimator.EstimateRedrawInr(1) * 3, estimator.EstimateRedrawInr(3));
        Assert.True(estimator.EstimateRedrawInr(1) > 0);
    }

    [Fact]
    public void Progress_counts_drawn_pages_and_names_the_stage()
    {
        var book = new Book { Title = "Cows" };
        book.MoveTo(BookStatus.IdeaApproved);
        book.MoveTo(BookStatus.Generating);
        book.Versions.Add(new BookVersion
        {
            Number = 1,
            Pages = Enumerable.Range(1, 10).Select(n => new Page { Number = n, ImageAssetId = n <= 4 ? Guid.NewGuid() : null }).ToList(),
        });

        var progress = DrawingProgress.For(book)!;
        Assert.Equal("Drawing page 5 of 10", progress.Stage);
        Assert.Equal(40, progress.Percent);
        Assert.Null(DrawingProgress.For(new Book()));
        Assert.Equal("2 of 3 redraws used, plus 1 automatic redraw after a failed check (free of your redraws)", DrawingProgress.RedrawCounter(2, 3, 1));
    }
}
