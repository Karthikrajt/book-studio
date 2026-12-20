using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Listings;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Publishing;
using BookStudio.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Tests.Colouring;

/// <summary>A whole colouring book, idea to store, with the fake AI and the real services.</summary>
public sealed class ColouringPipelineTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    [Fact]
    public async Task Idea_to_store_passes_every_gate_in_order()
    {
        await using var services = new TestServices(database);
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SeedAsync();
        }

        Guid bookId;
        using (var scope = services.Scope())
        {
            var book = await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
                new NewIdea(BookType.Colouring, "Farm animals for toddlers", "", "farm animals", "3-6", 12, "Farm Friends", null), "owner");
            bookId = book.Id;
            Assert.Contains("PrepareIdea", services.Jobs.Names);
        }

        // Gate 1 preparation: a page list only. No picture is drawn (or paid for) before the idea is approved.
        using (var scope = services.Scope())
        {
            await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(bookId, null);
            var book = await Load(services, scope, bookId);
            Assert.Equal(BookStatus.Idea, book.Status);
            Assert.Equal(12, book.CurrentVersion!.Pages.Count);
            Assert.All(book.CurrentVersion.Pages, p => Assert.Null(p.ImageAssetId));
            Assert.False(string.IsNullOrWhiteSpace(book.Title));
            Assert.Equal(["page list", "visual bible"], await services.Db(scope).Costs.Where(c => c.BookId == bookId).OrderBy(c => c.At).ThenBy(c => c.Id).Select(c => c.Purpose).ToListAsync());
            Assert.NotNull(book.CurrentVersion.VisualBible);
        }

        // A draft can't be approved before Gate 1.
        using (var scope = services.Scope())
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => services.Get<BookWorkflow>(scope).ApproveDraftAsync(bookId, "owner", null));
        }

        using (var scope = services.Scope())
        {
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(bookId, "owner", "looks good");
            await services.Get<ColouringGenerator>(scope).GenerateAsync(bookId);
        }

        using (var scope = services.Scope())
        {
            var book = await Load(services, scope, bookId);
            Assert.Equal(BookStatus.DraftReady, book.Status);
            var version = book.CurrentVersion!;
            Assert.All(version.Pages, p => Assert.NotNull(p.ImageAssetId));
            Assert.All(version.Pages, p => Assert.NotEmpty(p.Checks));
            Assert.True(File.Exists(Path.Combine(services.FilesRoot, version.InteriorPdfPath!)));
            Assert.True(File.Exists(Path.Combine(services.FilesRoot, version.CoverPdfPath!)));
            Assert.True(File.Exists(Path.Combine(services.FilesRoot, version.PrintablePdfPath!)));
            var pdf = await File.ReadAllBytesAsync(Path.Combine(services.FilesRoot, version.InteriorPdfPath!));
            Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));
        }

        // Gate 2: redo one page with a note. A new version is made; the old one is kept.
        using (var scope = services.Scope())
        {
            var db = services.Db(scope);
            var book = await Load(services, scope, bookId);
            var page = book.CurrentVersion!.Pages.Single(p => p.Number == 3);
            var oldImage = page.ImageAssetId;
            page.RedoRequested = true;
            page.RedoNote = "make the cow smaller";
            await db.SaveChangesAsync();
            await services.Get<BookWorkflow>(scope).RedoDraftAsync(bookId, "owner");
            await services.Get<ColouringGenerator>(scope).RedoPagesAsync(bookId);

            var after = await Load(services, scope, bookId);
            Assert.Equal(BookStatus.DraftReady, after.Status);
            Assert.Equal(2, after.Versions.Count);
            var redone = after.CurrentVersion!.Pages.Single(p => p.Number == 3);
            Assert.NotEqual(oldImage, redone.ImageAssetId);
            Assert.Equal(1, redone.RedoCount);
            Assert.Equal(oldImage, after.Versions.Single(v => v.Number == 1).Pages.Single(p => p.Number == 3).ImageAssetId);
        }

        services.Clock.Advance(TimeSpan.FromMinutes(10));
        using (var scope = services.Scope())
        {
            await services.Get<BookWorkflow>(scope).ApproveDraftAsync(bookId, "owner", null);
            await services.Get<ListingBuilder>(scope).BuildAsync(bookId);
            var book = await Load(services, scope, bookId);
            Assert.Equal(BookStatus.ListingReady, book.Status);
            var kdp = book.Listings.Single(l => l.Store == Store.Kdp);
            Assert.Equal(7, kdp.Keywords.Count);
            Assert.False(string.IsNullOrWhiteSpace(kdp.AiDisclosure.Statement));
            var etsy = book.Listings.Single(l => l.Store == Store.Etsy);
            Assert.Contains(kdp.AiDisclosure.Statement, etsy.Description);
        }

        using (var scope = services.Scope())
        {
            await services.Get<BookWorkflow>(scope).ApproveListingAsync(bookId, "owner", null);
            var book = await Load(services, scope, bookId);
            Assert.Equal(BookStatus.Queued, book.Status);
            Assert.Equal(3, book.Approvals.Count(a => a.Decision == ApprovalDecision.Approved));
            Assert.Equal(2, await services.Db(scope).PublishJobs.CountAsync());
        }

        using (var scope = services.Scope())
        {
            await services.Get<Publisher>(scope).RunDueAsync();
            var db = services.Db(scope);
            var jobs = await db.PublishJobs.Include(j => j.Listing).ToListAsync();
            Assert.Equal(PublishJobStatus.Submitted, jobs.Single(j => j.Listing!.Store == Store.Etsy).Status);
            var kdpJob = jobs.Single(j => j.Listing!.Store == Store.Kdp);
            Assert.Equal(PublishJobStatus.InProgress, kdpJob.Status);
            Assert.Equal(BookStatus.Publishing, (await Load(services, scope, bookId)).Status);

            await services.Get<Publisher>(scope).MarkSubmittedAsync(kdpJob.Id, "B0TEST1234");
            Assert.Equal(BookStatus.InStoreReview, (await Load(services, scope, bookId)).Status);
            await services.Get<Publisher>(scope).MarkLiveAsync(bookId);
            Assert.Equal(BookStatus.Live, (await Load(services, scope, bookId)).Status);
        }
    }

    [Fact]
    public async Task Gate_1_draws_a_sample_page_only_when_settings_ask_for_one()
    {
        await using var services = new TestServices(database);
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SeedAsync();
            var store = services.Get<BookStudio.Infrastructure.Settings.BookDefaultsStore>(scope);
            var defaults = await store.GetAsync();
            Assert.False(defaults.SampleAtGate1);
            Assert.Null(await store.SaveAsync(defaults with { SampleAtGate1 = true }));
        }

        Guid bookId;
        using (var scope = services.Scope())
        {
            bookId = (await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
                new NewIdea(BookType.Colouring, "Kites for children", "", "kites", "4-8", 10, "Sky Fun", null), "owner")).Id;
            await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(bookId, null);
        }

        using (var scope = services.Scope())
        {
            var book = await Load(services, scope, bookId);
            Assert.NotNull(book.CurrentVersion!.Pages.Single(p => p.Number == 1).ImageAssetId);
            Assert.Null(book.CurrentVersion.Pages.Single(p => p.Number == 2).ImageAssetId);
        }
    }

    [Fact]
    public async Task Kdp_cap_pushes_the_third_book_of_a_week_to_next_week()
    {
        await using var services = new TestServices(database);
        using var scope = services.Scope();
        var db = services.Db(scope);
        var ids = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            var book = new Book { Title = $"Book {i}", Type = BookType.Colouring };
            foreach (var status in new[] { BookStatus.IdeaApproved, BookStatus.Generating, BookStatus.DraftReady, BookStatus.DraftApproved, BookStatus.ListingReady, BookStatus.ListingApproved })
            {
                book.MoveTo(status);
            }

            for (var gate = 1; gate <= 3; gate++)
            {
                book.Approvals.Add(new Approval { Gate = gate, Decision = ApprovalDecision.Approved, By = "owner" });
            }

            book.MoveTo(BookStatus.Queued);
            book.Listings.Add(new Listing { Store = Store.Kdp, Format = BookFormat.Paperback, Title = book.Title });
            db.Books.Add(book);
            ids.Add(book.Id);
        }

        await db.SaveChangesAsync();
        foreach (var id in ids)
        {
            await services.Get<Publisher>(scope).ScheduleAsync(id);
        }

        var slots = await db.PublishJobs.OrderBy(j => j.ScheduledFor).Select(j => j.ScheduledFor).ToListAsync();
        Assert.Equal(services.Clock.GetUtcNow(), slots[0]);
        Assert.Equal(services.Clock.GetUtcNow(), slots[1]);
        Assert.Equal(new DateTimeOffset(2026, 12, 27, 0, 0, 0, TimeSpan.Zero), slots[2]);
        var quota = await db.PlatformQuotas.SingleAsync(q => q.WeekStart == new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero));
        Assert.Equal(2, quota.Used);
    }

    [Fact]
    public async Task A_failed_upload_frees_its_place_in_the_weekly_cap()
    {
        await using var services = new TestServices(database);
        using var scope = services.Scope();
        var db = services.Db(scope);
        var ids = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            var book = QueuedKdpBook($"Book {i}");
            db.Books.Add(book);
            ids.Add(book.Id);
        }

        await db.SaveChangesAsync();
        await services.Get<Publisher>(scope).ScheduleAsync(ids[0]);
        await services.Get<Publisher>(scope).ScheduleAsync(ids[1]);

        // One of this week's two uploads failed, so nothing reached KDP for it.
        var failed = await db.PublishJobs.OrderBy(j => j.CreatedAt).FirstAsync();
        failed.Status = PublishJobStatus.Failed;
        await db.SaveChangesAsync();

        await services.Get<Publisher>(scope).ScheduleAsync(ids[2]);

        var third = await db.PublishJobs.Include(j => j.Listing).SingleAsync(j => j.Listing!.BookId == ids[2]);
        Assert.Equal(services.Clock.GetUtcNow(), third.ScheduledFor);
        var quota = await db.PlatformQuotas.SingleAsync(q => q.WeekStart == new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero));
        Assert.Equal(2, quota.Used);
    }

    private static Book QueuedKdpBook(string title)
    {
        var book = new Book { Title = title, Type = BookType.Colouring };
        foreach (var status in new[] { BookStatus.IdeaApproved, BookStatus.Generating, BookStatus.DraftReady, BookStatus.DraftApproved, BookStatus.ListingReady, BookStatus.ListingApproved })
        {
            book.MoveTo(status);
        }

        for (var gate = 1; gate <= 3; gate++)
        {
            book.Approvals.Add(new Approval { Gate = gate, Decision = ApprovalDecision.Approved, By = "owner" });
        }

        book.MoveTo(BookStatus.Queued);
        book.Listings.Add(new Listing { Store = Store.Kdp, Format = BookFormat.Paperback, Title = book.Title });
        return book;
    }

    private static async Task<Book> Load(TestServices services, IServiceScope scope, Guid id)
    {
        var db = services.Db(scope);
        db.ChangeTracker.Clear();
        return await db.Books.Include(b => b.Versions).ThenInclude(v => v.Pages).Include(b => b.Listings).Include(b => b.Approvals)
            .AsSplitQuery().FirstAsync(b => b.Id == id);
    }

}
