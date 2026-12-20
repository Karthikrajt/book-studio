using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Money;
using BookStudio.Infrastructure.Backup;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Listings;
using BookStudio.Infrastructure.Publishing;
using Hangfire;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Jobs;

/// <summary>The background jobs the worker runs. The web app only queues them.</summary>
public sealed class BookJobs(
    ColouringGenerator colouring,
    ListingBuilder listings,
    Publisher publisher,
    DatabaseBackup backup,
    BookStudioDbContext db,
    TimeProvider clock)
{
    [AutomaticRetry(Attempts = 2)]
    [DisableConcurrentExecution(timeoutInSeconds: 600)]
    public Task PrepareIdea(Guid bookId, string? note) => colouring.PrepareIdeaAsync(bookId, note);

    [AutomaticRetry(Attempts = 2)]
    [DisableConcurrentExecution(timeoutInSeconds: 3600)]
    public Task Generate(Guid bookId) => colouring.GenerateAsync(bookId);

    [AutomaticRetry(Attempts = 2)]
    [DisableConcurrentExecution(timeoutInSeconds: 3600)]
    public Task RedoPages(Guid bookId) => colouring.RedoPagesAsync(bookId);

    [AutomaticRetry(Attempts = 1)]
    [DisableConcurrentExecution(timeoutInSeconds: 600)]
    public Task DrawCoverOption(Guid bookId, string? note) => colouring.DrawCoverOptionAsync(bookId, note);

    [AutomaticRetry(Attempts = 2)]
    public Task BuildListing(Guid bookId, string? note) => listings.BuildAsync(bookId, note);

    [AutomaticRetry(Attempts = 0)]
    [DisableConcurrentExecution(timeoutInSeconds: 900)]
    public Task PublishDue() => publisher.RunDueAsync();

    [AutomaticRetry(Attempts = 1)]
    public Task NightlyBackup() => backup.RunAsync();

    /// <summary>Sunday summary of the week's AI spending, shown on the Today screen.</summary>
    public async Task WeeklyCostSummary()
    {
        var now = clock.GetUtcNow();
        var weekAgo = now.AddDays(-7);
        var monthStart = SpendRules.MonthStart(now);
        var week = await db.Costs.Where(c => c.At >= weekAgo).SumAsync(c => c.AmountInr);
        var month = await db.Costs.Where(c => c.At >= monthStart).SumAsync(c => c.AmountInr);
        var books = await db.Costs.Where(c => c.At >= weekAgo && c.BookId != null).Select(c => c.BookId).Distinct().CountAsync();
        db.Alerts.Add(new Alert
        {
            Level = AlertLevel.Info,
            At = now,
            Message = $"This week's AI spending: ₹{week:N0} on {books} book(s). This month so far: ₹{month:N0}.",
        });
        await db.SaveChangesAsync();
    }

    /// <summary>7 AM India time: one line about drafts waiting for review.</summary>
    public async Task MorningSummary()
    {
        var waiting = await db.Books.CountAsync(b => b.Status == BookStatus.DraftReady || b.Status == BookStatus.ListingReady || b.Status == BookStatus.Idea);
        if (waiting > 0)
        {
            db.Alerts.Add(new Alert { Level = AlertLevel.Info, At = clock.GetUtcNow(), Message = $"Good morning: {waiting} book(s) are waiting for your decision." });
            await db.SaveChangesAsync();
        }
    }
}
