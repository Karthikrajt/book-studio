using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Kids;
using BookStudio.Core.Money;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Jobs;
using BookStudio.Infrastructure.Publishing;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Tests.Books;

/// <summary>Phase 89: the owner deletes a book into the archive and can bring it back.</summary>
public sealed class ArchiveTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    [Fact]
    public void A_deleted_book_keeps_its_status_and_does_not_move()
    {
        var book = new Book { Title = "Kite Day" };
        book.Archive("owner", DateTimeOffset.UtcNow);
        Assert.Throws<InvalidOperationException>(() => book.MoveTo(BookStatus.IdeaApproved));
        Assert.Equal(BookStatus.Idea, book.Status);

        book.BringBack();
        Assert.Null(book.ArchivedAt);
        Assert.Null(book.StatusNote);
        book.MoveTo(BookStatus.IdeaApproved);
    }

    [Theory]
    [InlineData(null, "Waiting: " + Book.ArchiveReason)]
    [InlineData("Waiting for you: approve the story picture chart", "Waiting for you: approve the story picture chart")]
    [InlineData("Stopped: no key", "Stopped: no key")]
    public void Work_that_was_going_on_waits_for_the_owner(string? before, string after)
    {
        var book = new Book();
        book.MoveTo(BookStatus.IdeaApproved);
        book.MoveTo(BookStatus.Generating, before);
        book.Archive("owner", DateTimeOffset.UtcNow);
        book.BringBack();
        Assert.Equal(after, book.StatusNote);
    }

    [Fact]
    public async Task Everything_is_kept_and_no_work_or_spending_happens_in_the_archive()
    {
        await using var services = new TestServices(database);
        var id = await TestBooks.DraftAsync(services);
        decimal spent;
        using (var scope = services.Scope())
        {
            var db = services.Db(scope);
            spent = await db.Costs.SumAsync(c => c.AmountInr);
            db.Alerts.Add(new Alert { BookId = id, Message = "Look at this book" });
            await db.SaveChangesAsync();
            await services.Get<BookWorkflow>(scope).ArchiveAsync(id, "owner");
        }

        using (var scope = services.Scope())
        {
            var db = services.Db(scope);
            Assert.True((await db.Alerts.SingleAsync(a => a.Message == "Look at this book")).Dismissed);
            Assert.Equal("owner", (await db.Books.SingleAsync()).ArchivedBy);

            // A job that was waiting does nothing, and a job that is running can't buy anything more.
            await services.Get<BookJobs>(scope).RedoPages(id, CancellationToken.None);
            await services.Get<BookJobs>(scope).DrawCoverOption(id, null);
            var stopped = await Assert.ThrowsAsync<SpendLimitException>(() => services.Get<AiGateway>(scope).ImageAsync(id, "test", new ImageRequest("test", "a kite", 1024, 1024)));
            Assert.Equal(SpendVerdict.BookArchived, stopped.Verdict);
            await Assert.ThrowsAsync<InvalidOperationException>(() => services.Get<BookWorkflow>(scope).ApproveDraftAsync(id, "owner", null));
            Assert.Equal(spent, await db.Costs.SumAsync(c => c.AmountInr));
        }

        using (var scope = services.Scope())
        {
            await services.Get<BookWorkflow>(scope).BringBackAsync(id);
        }

        using (var scope = services.Scope())
        {
            var book = await TestBooks.LoadAsync(services, scope, id);
            Assert.Equal(BookStatus.DraftReady, book.Status);
            Assert.Equal(10, book.CurrentVersion!.Pages.Count);
            await services.Get<BookWorkflow>(scope).ApproveDraftAsync(id, "owner", null);
        }
    }

    [Fact]
    public async Task A_deleted_book_gives_up_its_slot_and_gets_a_free_one_when_it_is_back()
    {
        await using var services = new TestServices(database, new() { ["Stores:0:WeeklyCaps:Paperback"] = "1" });
        var first = await QueuedAsync(services, Store.Kdp);
        var slot = (await JobAsync(services, first)).ScheduledFor;
        await WorkflowAsync(services, w => w.ArchiveAsync(first, "owner"));
        Assert.Equal(PublishJobStatus.Cancelled, (await JobAsync(services, first)).Status);

        // The other book may use the place now.
        var second = await QueuedAsync(services, Store.Kdp);
        var week = new StoreRule();
        Assert.Equal(week.WeekStart(slot), week.WeekStart((await JobAsync(services, second)).ScheduledFor));

        await WorkflowAsync(services, w => w.BringBackAsync(first));
        var job = await JobAsync(services, first);
        Assert.Equal(PublishJobStatus.Scheduled, job.Status);
        Assert.Equal(week.WeekStart(slot).AddDays(7), week.WeekStart(job.ScheduledFor));
        using var scope = services.Scope();
        Assert.All(await services.Db(scope).PlatformQuotas.ToListAsync(), q => Assert.Equal(1, q.Used));
    }

    [Fact]
    public async Task Bringing_a_book_back_never_puts_it_on_sale_by_itself()
    {
        await using var services = new TestServices(database);
        var id = await QueuedAsync(services, Store.Etsy, goesLive: true);
        await WorkflowAsync(services, w => w.ArchiveAsync(id, "owner"));
        await WorkflowAsync(services, w => w.BringBackAsync(id));
        var job = await JobAsync(services, id);
        Assert.Equal(PublishJobStatus.Scheduled, job.Status);
        Assert.NotNull(job.HeldAt);

        services.Clock.Advance(TimeSpan.FromDays(9));
        using var scope = services.Scope();
        await services.Get<Publisher>(scope).RunDueAsync();
        Assert.Equal(0, (await JobAsync(services, id)).Attempts);
    }

    [Fact]
    public async Task A_listing_the_app_put_on_sale_is_taken_off_first()
    {
        await using var services = new TestServices(database);
        var id = await QueuedAsync(services, Store.Etsy, goesLive: true);
        using (var scope = services.Scope())
        {
            await services.Db(scope).PublishJobs.ExecuteUpdateAsync(s => s.SetProperty(j => j.Status, PublishJobStatus.Live).SetProperty(j => j.StoreId, "77"));
        }

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => WorkflowAsync(services, w => w.ArchiveAsync(id, "owner")));
        Assert.Contains("Take it off sale first", error.Message);
        using var after = services.Scope();
        Assert.Null((await services.Db(after).Books.SingleAsync()).ArchivedAt);
    }

    [Fact]
    public void The_kids_app_does_not_show_a_deleted_book()
    {
        var book = Queued(Store.Kdp);
        book.Versions.Add(new BookVersion { Number = 1 });
        Assert.Null(ReleaseRules.WhyNot(book));
        book.Archive("owner", DateTimeOffset.UtcNow);
        Assert.Contains("deleted", ReleaseRules.WhyNot(book));
    }

    private static Book Queued(Store store)
    {
        var book = new Book { Title = "Kite Day" };
        foreach (var status in new[] { BookStatus.IdeaApproved, BookStatus.Generating, BookStatus.DraftReady, BookStatus.DraftApproved, BookStatus.ListingReady, BookStatus.ListingApproved })
        {
            book.MoveTo(status);
        }

        for (var gate = 1; gate <= 3; gate++)
        {
            book.Approvals.Add(new Approval { Gate = gate, Decision = ApprovalDecision.Approved, By = "owner" });
        }

        book.MoveTo(BookStatus.Queued);
        book.Listings.Add(new Listing { Store = store, Format = store == Store.Kdp ? BookFormat.Paperback : BookFormat.PrintablePdf, Title = book.Title });
        return book;
    }

    private static async Task<Guid> QueuedAsync(TestServices services, Store store, bool goesLive = false)
    {
        using var scope = services.Scope();
        var book = Queued(store);
        services.Db(scope).Books.Add(book);
        await services.Db(scope).SaveChangesAsync();
        await services.Get<Publisher>(scope).ScheduleAsync(book.Id, goesLive ? [store] : []);
        return book.Id;
    }

    private static async Task WorkflowAsync(TestServices services, Func<BookWorkflow, Task> action)
    {
        using var scope = services.Scope();
        await action(services.Get<BookWorkflow>(scope));
    }

    private static async Task<PublishJob> JobAsync(TestServices services, Guid bookId)
    {
        using var scope = services.Scope();
        return await services.Db(scope).PublishJobs.AsNoTracking().SingleAsync(j => j.Listing!.BookId == bookId);
    }
}
