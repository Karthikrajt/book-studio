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
using Microsoft.Extensions.Logging;

namespace BookStudio.Infrastructure.Jobs;

/// <summary>The background jobs the worker runs. The web app only queues them.</summary>
public sealed class BookJobs(
    ColouringGenerator colouring,
    BookStudio.Infrastructure.Stories.StoryGenerator stories,
    BookStudio.Infrastructure.Stories.CollectionGenerator collections,
    BookStudio.Infrastructure.Stories.EditionMaker editions,
    ListingBuilder listings,
    Publisher publisher,
    DatabaseBackup backup,
    FilesBackup filesBackup,
    BookStudioDbContext db,
    BookJobLock locks,
    TimeProvider clock,
    ILogger<BookJobs> logger)
{
    private static readonly TimeSpan ShortJob = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan LongJob = TimeSpan.FromHours(1);

    /// <summary>Runs one step for one book: only one long step works on a book at a time (other books run side by
    /// side), and every log line it writes carries the book's id and the job's name.</summary>
    private async Task ForBookAsync(Guid bookId, string job, TimeSpan wait, Func<Task> step)
    {
        using var scope = logger.BeginScope(new Dictionary<string, object> { ["BookId"] = bookId, ["Job"] = job });
        await using var held = await locks.AcquireAsync(bookId, wait);
        await step();
    }

    [AutomaticRetry(Attempts = 2)]
    public Task PrepareIdea(Guid bookId, string? note) =>
        ForBookAsync(bookId, nameof(PrepareIdea), ShortJob, async () =>
        {
            if (await IsCollectionAsync(bookId))
            {
                await collections.PrepareIdeaAsync(bookId, note);
            }
            else if (await IsStoryAsync(bookId))
            {
                await stories.PrepareIdeaAsync(bookId, note);
            }
            else
            {
                await colouring.PrepareIdeaAsync(bookId, note);
            }
        });

    [AutomaticRetry(Attempts = 1)]
    public Task RedoVisualBible(Guid bookId, string? note) =>
        ForBookAsync(bookId, nameof(RedoVisualBible), ShortJob, () => colouring.RedoVisualBibleAsync(bookId, note));

    [AutomaticRetry(Attempts = 2)]
    public Task Generate(Guid bookId) =>
        ForBookAsync(bookId, nameof(Generate), LongJob, async () =>
        {
            if (await IsEditionWaitingAsync(bookId))
            {
                await editions.MakeAsync(bookId);
            }
            else if (await IsCollectionAsync(bookId))
            {
                await collections.GenerateAsync(bookId);
            }
            else if (await IsStoryAsync(bookId))
            {
                await stories.GenerateAsync(bookId);
            }
            else
            {
                await colouring.GenerateAsync(bookId);
            }
        });

    [AutomaticRetry(Attempts = 2)]
    public Task RedoPages(Guid bookId) =>
        ForBookAsync(bookId, nameof(RedoPages), LongJob, async () =>
        {
            if (await IsStoryAsync(bookId))
            {
                await stories.RedoPagesAsync(bookId);
            }
            else
            {
                await colouring.RedoPagesAsync(bookId);
            }
        });

    /// <summary>A picture story's chart, redrawn with the owner's note before any page is drawn.</summary>
    [AutomaticRetry(Attempts = 1)]
    public Task RedrawStoryChart(Guid bookId, string? note) =>
        ForBookAsync(bookId, nameof(RedrawStoryChart), ShortJob, () => stories.RedrawChartAsync(bookId, note));

    /// <summary>A story collection's current story, written again with the owner's note.</summary>
    [AutomaticRetry(Attempts = 1)]
    public Task RewriteCollectionStory(Guid bookId, int number, string? note) =>
        ForBookAsync(bookId, nameof(RewriteCollectionStory), ShortJob, () => collections.RewriteStoryAsync(bookId, number, note));

    /// <summary>One picture of a story collection's current story, redrawn with the owner's note.</summary>
    [AutomaticRetry(Attempts = 1)]
    public Task RedrawCollectionPicture(Guid bookId, int pageNumber, string? note) =>
        ForBookAsync(bookId, nameof(RedrawCollectionPicture), ShortJob, () => collections.RedrawPictureAsync(bookId, pageNumber, note));

    /// <summary>Picture stories and story collections: both use the story pictures, checks and layout.</summary>
    private Task<bool> IsStoryAsync(Guid bookId) =>
        db.Books.AnyAsync(b => b.Id == bookId && (b.Type == BookType.PictureStory || b.Type == BookType.StoryCollection || b.Type == BookType.Comic));

    /// <summary>An edition in another language whose words are not translated yet: its Generating step is the
    /// translation, not drawing.</summary>
    private Task<bool> IsEditionWaitingAsync(Guid bookId) =>
        db.Books.AnyAsync(b => b.Id == bookId && b.EditionOfId != null && !b.Versions.Any());

    private Task<bool> IsCollectionAsync(Guid bookId) =>
        db.Books.AnyAsync(b => b.Id == bookId && b.Type == BookType.StoryCollection);

    [AutomaticRetry(Attempts = 1)]
    public Task DrawCoverOption(Guid bookId, string? note) =>
        ForBookAsync(bookId, nameof(DrawCoverOption), ShortJob, () => colouring.DrawCoverOptionAsync(bookId, note));

    [AutomaticRetry(Attempts = 2)]
    public Task BuildListing(Guid bookId, string? note) =>
        ForBookAsync(bookId, nameof(BuildListing), ShortJob, () => listings.BuildAsync(bookId, note));

    [AutomaticRetry(Attempts = 0)]
    [DisableConcurrentExecution(timeoutInSeconds: 900)]
    public Task PublishDue() => publisher.RunDueAsync();

    [AutomaticRetry(Attempts = 1)]
    public Task NightlyBackup() => backup.RunAsync();

    [AutomaticRetry(Attempts = 1)]
    public Task WeeklyFilesBackup() => filesBackup.RunAsync();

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
