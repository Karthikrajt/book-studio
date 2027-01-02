using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Jobs;
using BookStudio.Infrastructure.Listings;
using BookStudio.Infrastructure.Publishing;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Books;

/// <summary>Spec 088: the newest look on a book that is already made, at no cost unless the owner ticks a paid part.</summary>
public sealed class BookUpdateTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();
    private TestServices services = null!;

    public async Task InitializeAsync()
    {
        await database.InitializeAsync();
        services = new TestServices(database);
    }

    public async Task DisposeAsync()
    {
        await services.DisposeAsync();
        await database.DisposeAsync();
    }

    private async Task<T> Do<TService, T>(Func<TService, Task<T>> action) where TService : notnull
    {
        using var scope = services.Scope();
        return await action(services.Get<TService>(scope));
    }

    private Task Do<TService>(Func<TService, Task> action) where TService : notnull => Do<TService, int>(async s => { await action(s); return 0; });

    private async Task<Book> BookAsync(Guid id)
    {
        using var scope = services.Scope();
        return await TestBooks.LoadAsync(services, scope, id);
    }

    private Task<List<PublishJob>> JobsAsync() => Do<Infrastructure.Data.BookStudioDbContext, List<PublishJob>>(db => db.PublishJobs.Include(j => j.Listing).OrderBy(j => j.Listing!.Store).ToListAsync());

    /// <summary>A book as the app made it before the newest look: general words, page 1 on its cover.</summary>
    private async Task<Guid> OldDraftAsync()
    {
        var id = await TestBooks.DraftAsync(services);
        await Do<Infrastructure.Data.BookStudioDbContext>(db => db.BookVersions.Where(v => v.BookId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.LookRevision, 0).SetProperty(v => v.PrintableWordsJson, (string?)null).SetProperty(v => v.CoverPageNumber, 1)));
        return id;
    }

    private async Task ApproveAsync(Guid id)
    {
        await Do<BookWorkflow>(w => w.ApproveDraftAsync(id, "owner", null));
        await Do<ListingBuilder>(l => l.BuildAsync(id));
        await Do<BookWorkflow>(w => w.ApproveListingAsync(id, "owner", null));
    }

    private async Task<Guid> OldLiveAsync()
    {
        var id = await OldDraftAsync();
        await ApproveAsync(id);
        await Do<Publisher>(p => p.RunDueAsync());
        var kdp = (await JobsAsync()).Single(j => j.Listing!.Store == Store.Kdp).Id;
        await Do<Publisher>(p => p.MarkSubmittedAsync(kdp, null));
        await Do<Publisher>(p => p.MarkLiveAsync(id));
        services.Clock.Advance(TimeSpan.FromMinutes(1));
        return id;
    }

    private async Task UpdateAsync(Guid id, bool words = false, bool cover = false)
    {
        await Do<BookUpdater>(u => u.StartAsync(id, words, cover, "owner"));
        Assert.Equal(nameof(BookJobs.UpdateBook), services.Jobs.Names[^1]);
        await Do<BookUpdater>(u => u.RunAsync(id, words, cover));
        services.Clock.Advance(TimeSpan.FromMinutes(1));
    }

    private Task<int> CostsAsync(Guid id) => Do<Infrastructure.Data.BookStudioDbContext, int>(db => db.Costs.CountAsync(c => c.BookId == id));

    [Fact]
    public async Task A_deleted_book_is_not_updated_until_it_is_back()
    {
        var id = await OldLiveAsync();
        await Do<BookWorkflow>(w => w.ArchiveAsync(id, "owner"));
        Assert.False(BookUpdater.CanUpdate(await BookAsync(id)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Do<BookUpdater>(u => u.StartAsync(id, false, false, "owner")));
        var deleted = await BookAsync(id);
        Assert.Throws<InvalidOperationException>(() => deleted.OpenForUpdate());

        // Deleted while the update waits for the worker: the job does nothing, and the free part is done when it is back.
        await Do<BookWorkflow>(w => w.BringBackAsync(id));
        await Do<Publisher>(p => p.RunDueAsync());
        await Do<BookUpdater>(u => u.StartAsync(id, false, false, "owner"));
        await Do<BookWorkflow>(w => w.ArchiveAsync(id, "owner"));
        await Do<BookJobs>(j => j.UpdateBook(id, false, false, CancellationToken.None));
        var waiting = await BookAsync(id);
        Assert.Throws<InvalidOperationException>(waiting.TakeBackUpdate);
        Assert.True(BookLook.IsUpdating(waiting));
        await Do<BookWorkflow>(w => w.BringBackAsync(id));
        Assert.Equal(nameof(BookJobs.UpdateBook), services.Jobs.Names[^1]);
        await Do<BookJobs>(j => j.UpdateBook(id, false, false, CancellationToken.None));
        var back = await BookAsync(id);
        Assert.Equal((BookUpdater.ReadyNote, BookLook.Current), (back.StatusNote, back.CurrentVersion!.LookRevision));
    }

    [Fact]
    public async Task A_live_book_is_laid_out_again_for_free_and_goes_back_on_sale_after_both_approvals()
    {
        var id = await OldLiveAsync();
        var before = await BookAsync(id);
        var description = before.Listings[0].Description;
        var oldFile = await Do<IFileStore, byte[]>(f => f.ReadAsync(before.CurrentVersion!.PrintablePdfPath!));
        var costs = await CostsAsync(id);
        Assert.True((await Do<BookUpdater, BookUpdatePlan>(u => u.PlanAsync(id))) is { OldLook: true, NeedsWords: true, NeedsCover: true, CanPaintCover: true, CanTakeBack: false });

        await UpdateAsync(id);

        var open = await BookAsync(id);
        Assert.Equal((BookStatus.DraftReady, BookStatus.Live, BookUpdater.ReadyNote), (open.Status, open.UpdatingFrom, open.StatusNote));
        Assert.False(open.HasPassedAllGates());
        Assert.Equal(before.CurrentVersion!.Number + 1, open.CurrentVersion!.Number);
        Assert.Equal(before.CurrentVersion.Pages.OrderBy(p => p.Number).Select(p => (p.ImageAssetId, p.Name, p.Fact)), open.CurrentVersion.Pages.OrderBy(p => p.Number).Select(p => (p.ImageAssetId, p.Name, p.Fact)));
        Assert.False(BookLook.IsOld(open.CurrentVersion));
        Assert.Equal(costs, await CostsAsync(id));
        Assert.Equal(oldFile, await Do<IFileStore, byte[]>(f => f.ReadAsync(before.CurrentVersion.PrintablePdfPath!))); // The old version keeps its files.

        // Gate 2 keeps the listing, so no AI writes it again; then Gate 3.
        services.Jobs.Queued.Clear();
        await Do<BookWorkflow>(w => w.ApproveDraftAsync(id, "owner", null));
        Assert.Empty(services.Jobs.Names);
        Assert.Equal(BookStatus.ListingReady, (await BookAsync(id)).Status);
        await Do<BookWorkflow>(w => w.ApproveListingAsync(id, "owner", null));

        var after = await BookAsync(id);
        Assert.Equal((BookStatus.Live, (BookStatus?)null, description), (after.Status, after.UpdatingFrom, after.Listings[0].Description));
        Assert.True(after.HasPassedAllGates());
        Assert.Contains("upload the new files", after.StatusNote);
        Assert.Equal(2, (await JobsAsync()).Count); // Nothing is published a second time.
        Assert.Equal(costs, await CostsAsync(id));
    }

    [Fact]
    public async Task Ticked_parts_are_paid_and_the_new_cover_and_words_are_on_the_book()
    {
        var id = await OldDraftAsync();
        await Do<Infrastructure.Data.BookStudioDbContext>(db => db.Books.Where(b => b.Id == id).SelectMany(b => b.Versions).SelectMany(v => v.Pages).Where(p => p.Number == 2).ExecuteUpdateAsync(s => s.SetProperty(p => p.Locked, true)));
        var before = (await BookAsync(id)).CurrentVersion!;
        var costs = await CostsAsync(id);

        await UpdateAsync(id, words: true, cover: true);

        var book = await BookAsync(id);
        var version = book.CurrentVersion!;
        Assert.Equal((BookStatus.DraftReady, (BookStatus?)null, BookUpdater.ReadyNote), (book.Status, book.UpdatingFrom, book.StatusNote));
        Assert.Equal("Junior farm animals explorer", version.PrintableWords.Award);
        Assert.Equal("Happy page 1", version.Pages.Single(p => p.Number == 1).Name);
        Assert.Equal(before.Pages.Single(p => p.Number == 2).Name, version.Pages.Single(p => p.Number == 2).Name);
        Assert.True(version.UsesCoverArt);
        Assert.NotEqual(before.CoverArtAssetId, version.CoverArtAssetId);
        Assert.Equal(costs + 3, await CostsAsync(id)); // The words, the cover picture and its check; no page is drawn again.
        Assert.False((await Do<BookUpdater, BookUpdatePlan>(u => u.PlanAsync(id))) is { NeedsWords: true } or { NeedsCover: true });

        // The job running again pays for nothing more.
        await Do<BookUpdater>(u => u.RunAsync(id, true, true));
        Assert.Equal(costs + 3, await CostsAsync(id));
    }

    [Fact]
    public async Task A_slot_waits_while_the_book_is_open_and_stays_within_the_weekly_cap()
    {
        var id = await OldDraftAsync();
        await ApproveAsync(id);
        await UpdateAsync(id);
        services.Clock.Advance(TimeSpan.FromDays(8));
        await Do<Publisher>(p => p.RunDueAsync());
        Assert.All(await JobsAsync(), j => Assert.Equal(PublishJobStatus.Scheduled, j.Status));

        await Do<BookWorkflow>(w => w.ApproveDraftAsync(id, "owner", null));
        await Do<BookWorkflow>(w => w.ApproveListingAsync(id, "owner", null));
        Assert.Equal(BookStatus.Queued, (await BookAsync(id)).Status);
        Assert.All(await JobsAsync(), j => Assert.True(j.ScheduledFor >= services.Clock.GetUtcNow()));
        Assert.Equal(1, await Do<Infrastructure.Data.BookStudioDbContext, int>(db => db.PlatformQuotas.Where(q => q.Store == Store.Kdp).SumAsync(q => q.Used)));
    }

    [Fact]
    public async Task An_unwanted_update_goes_away_but_not_after_the_owner_changed_something()
    {
        var id = await OldLiveAsync();
        var number = (await BookAsync(id)).CurrentVersion!.Number;
        await UpdateAsync(id);
        await Do<BookUpdater>(u => u.TakeBackAsync(id, "owner"));
        var back = await BookAsync(id);
        Assert.Equal((BookStatus.Live, (BookStatus?)null, number), (back.Status, back.UpdatingFrom, back.CurrentVersion!.Number));
        Assert.True(back.HasPassedAllGates());

        await UpdateAsync(id);
        await Do<DraftEditor>(d => d.SavePageWordsAsync(id, 1, "Cow at the Gate", null, "owner", 5));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Do<BookUpdater>(u => u.TakeBackAsync(id, "owner")));
    }

    [Fact]
    public async Task Nothing_can_be_approved_or_edited_while_the_update_runs_and_an_idea_cannot_be_updated()
    {
        var id = await OldDraftAsync();
        await Do<BookUpdater>(u => u.StartAsync(id, false, false, "owner"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Do<BookWorkflow>(w => w.ApproveDraftAsync(id, "owner", null)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Do<DraftEditor>(d => d.RebuildFilesAsync(id)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Do<BookUpdater>(u => u.StartAsync(id, false, false, "owner")));
    }

    [Theory]
    [InlineData(BookStatus.Idea, false)]
    [InlineData(BookStatus.DraftReady, false)]
    [InlineData(BookStatus.DraftApproved, false)]
    [InlineData(BookStatus.ListingReady, true)]
    [InlineData(BookStatus.Rejected, false)]
    public void Only_an_approved_book_can_be_opened_again(BookStatus status, bool allowed)
    {
        var book = new Book();
        BookStatus[] path = [BookStatus.IdeaApproved, BookStatus.Generating, BookStatus.DraftReady, BookStatus.DraftApproved, BookStatus.ListingReady];
        foreach (var next in status == BookStatus.Rejected ? [BookStatus.Rejected] : path.TakeWhile(_ => book.Status != status))
        {
            if (book.Status != status)
            {
                book.MoveTo(next);
            }
        }

        Assert.Equal(status, book.Status);
        if (!allowed)
        {
            Assert.Throws<InvalidOperationException>(() => book.OpenForUpdate());
            return;
        }

        book.OpenForUpdate();
        Assert.Equal((BookStatus.DraftReady, status), (book.Status, book.UpdatingFrom!.Value));
        book.TakeBackUpdate();
        Assert.Equal((status, (BookStatus?)null), (book.Status, book.UpdatingFrom));
    }
}
