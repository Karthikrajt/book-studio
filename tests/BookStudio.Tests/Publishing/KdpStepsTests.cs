using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Publishing;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Tests.Publishing;

/// <summary>The KDP page: ticked steps are remembered, and nothing counts as published before its slot.</summary>

public sealed class KdpStepsTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    [Fact]
    public async Task Ticked_steps_are_remembered_in_KDPs_order()
    {
        await using var services = new TestServices(database);
        var (_, jobId) = await JobAsync(services, services.Clock.GetUtcNow());
        await ActAsync(services, p => p.SetStepAsync(jobId, KdpSteps.Files, true));
        await ActAsync(services, p => p.SetStepAsync(jobId, KdpSteps.Details, true));
        await ActAsync(services, p => p.SetStepAsync(jobId, KdpSteps.Details, true)); // a second tap changes nothing
        Assert.Equal([KdpSteps.Details, KdpSteps.Files], await DoneAsync(services, jobId));

        await ActAsync(services, p => p.SetStepAsync(jobId, KdpSteps.Files, false));
        Assert.Equal([KdpSteps.Details], await DoneAsync(services, jobId));
        await Assert.ThrowsAsync<ArgumentException>(() => ActAsync(services, p => p.SetStepAsync(jobId, "sign-in", true)));
    }

    [Fact]
    public async Task A_book_is_not_published_before_its_slot()
    {
        await using var services = new TestServices(database);
        var (bookId, jobId) = await JobAsync(services, services.Clock.GetUtcNow().AddDays(1));
        await ActAsync(services, p => p.RunDueAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => ActAsync(services, p => p.MarkSubmittedAsync(jobId, null)));
        using (var scope = services.Scope())
        {
            Assert.Equal(BookStatus.Queued, (await services.Db(scope).Books.SingleAsync(b => b.Id == bookId)).Status);
            Assert.Empty(await services.Db(scope).Alerts.ToListAsync());
        }

        services.Clock.Advance(TimeSpan.FromDays(1));
        await ActAsync(services, p => p.RunDueAsync());
        await ActAsync(services, p => p.MarkSubmittedAsync(jobId, null));
        using var after = services.Scope();
        Assert.Equal(BookStatus.InStoreReview, (await services.Db(after).Books.SingleAsync(b => b.Id == bookId)).Status);
        Assert.Equal("Ready for KDP: Kite Day", (await services.Db(after).Alerts.SingleAsync()).Message);
    }

    private static async Task ActAsync(TestServices services, Func<Publisher, Task> action)
    {
        using var scope = services.Scope();
        await action(services.Get<Publisher>(scope));
    }

    private static async Task<List<string>> DoneAsync(TestServices services, Guid jobId)
    {
        using var scope = services.Scope();
        return KdpSteps.Done(await services.Db(scope).PublishJobs.SingleAsync(j => j.Id == jobId));
    }

    private static async Task<(Guid BookId, Guid JobId)> JobAsync(TestServices services, DateTimeOffset slot)
    {
        using var scope = services.Scope();
        var db = services.Db(scope);
        var book = new Book { Title = "Kite Day" };
        for (var gate = 1; gate <= 3; gate++)
        {
            book.Approvals.Add(new Approval { Gate = gate, Decision = ApprovalDecision.Approved, By = "owner" });
        }

        foreach (var status in new[] { BookStatus.IdeaApproved, BookStatus.Generating, BookStatus.DraftReady, BookStatus.DraftApproved, BookStatus.ListingReady, BookStatus.ListingApproved, BookStatus.Queued })
        {
            book.MoveTo(status);
        }

        var listing = new Listing { Store = Store.Kdp, Format = BookFormat.Paperback, Title = book.Title };
        book.Listings.Add(listing);
        db.Books.Add(book);
        var job = new PublishJob { ListingId = listing.Id, ScheduledFor = slot };
        db.PublishJobs.Add(job);
        await db.SaveChangesAsync();
        return (book.Id, job.Id);
    }
}
