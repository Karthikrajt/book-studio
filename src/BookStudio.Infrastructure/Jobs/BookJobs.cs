using BookStudio.Core.Books;
using BookStudio.Core.Stories;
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
    BookStudio.Infrastructure.Stories.StoryImprover improver,
    BookStudio.Infrastructure.Books.PictureTest pictureTest,
    BookStudio.Infrastructure.Books.DraftEditor drafts,
    BookStudio.Infrastructure.Books.BookUpdater updater,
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
    private async Task ForBookAsync(Guid bookId, string job, TimeSpan wait, Func<Task> step, CancellationToken cancellationToken = default)
    {
        using var scope = logger.BeginScope(new Dictionary<string, object> { ["BookId"] = bookId, ["Job"] = job });
        await using var held = await locks.AcquireAsync(bookId, wait, cancellationToken);
        // A deleted book: no work until the owner brings it back. Laying out its files again is free, so that carries on.
        if (job != nameof(RebuildDraftFiles) && await db.Books.AnyAsync(b => b.Id == bookId && b.ArchivedAt != null, cancellationToken))
        {
            return;
        }

        await step();
    }

    [AutomaticRetry(Attempts = 2)]
    public Task PrepareIdea(Guid bookId, string? note, CancellationToken cancellationToken) =>
        ForBookAsync(bookId, nameof(PrepareIdea), ShortJob, async () =>
        {
            if (await IsCollectionAsync(bookId))
            {
                await collections.PrepareIdeaAsync(bookId, note, cancellationToken);
            }
            else if (await IsStoryAsync(bookId))
            {
                await stories.PrepareIdeaAsync(bookId, note, cancellationToken);
            }
            else
            {
                await colouring.PrepareIdeaAsync(bookId, note, cancellationToken);
            }
        }, cancellationToken);

    [AutomaticRetry(Attempts = 1)]
    public Task DrawSample(Guid bookId, CancellationToken cancellationToken) =>
        ForBookAsync(bookId, nameof(DrawSample), ShortJob, () => colouring.DrawSampleAsync(bookId, cancellationToken), cancellationToken);

    [AutomaticRetry(Attempts = 1)]
    public Task RedoVisualBible(Guid bookId, string? note) =>
        ForBookAsync(bookId, nameof(RedoVisualBible), ShortJob, () => colouring.RedoVisualBibleAsync(bookId, note));

    [AutomaticRetry(Attempts = 2)]
    public Task Generate(Guid bookId, CancellationToken cancellationToken) =>
        ForBookAsync(bookId, nameof(Generate), LongJob, async () =>
        {
            if (await IsEditionWaitingAsync(bookId))
            {
                await editions.MakeAsync(bookId, cancellationToken);
            }
            else if (await IsCollectionAsync(bookId))
            {
                await collections.GenerateAsync(bookId, cancellationToken);
            }
            else if (await IsStoryAsync(bookId))
            {
                await stories.GenerateAsync(bookId, cancellationToken);
            }
            else
            {
                await colouring.GenerateAsync(bookId, cancellationToken);
            }
        }, cancellationToken);

    [AutomaticRetry(Attempts = 2)]
    public Task RedoPages(Guid bookId, CancellationToken cancellationToken) =>
        ForBookAsync(bookId, nameof(RedoPages), LongJob, async () =>
        {
            if (await IsStoryAsync(bookId))
            {
                await stories.RedoPagesAsync(bookId, cancellationToken);
            }
            else
            {
                await colouring.RedoPagesAsync(bookId, cancellationToken);
            }
        }, cancellationToken);

    /// <summary>Lays out a draft's files again with the current logo. No AI call. A book that has left Gate 2 since
    /// keeps the files that were approved.</summary>
    [AutomaticRetry(Attempts = 2)]
    public Task RebuildDraftFiles(Guid bookId, CancellationToken cancellationToken) =>
        ForBookAsync(bookId, nameof(RebuildDraftFiles), ShortJob, async () =>
        {
            if (await db.Books.AnyAsync(b => b.Id == bookId && b.Status == BookStatus.DraftReady && b.StatusNote != BookLook.UpdatingNote, cancellationToken))
            {
                await drafts.RebuildFilesAsync(bookId, cancellationToken);
            }
        }, cancellationToken);

    /// <summary>The newest look on a book that is already made, with the paid parts the owner chose.</summary>
    [AutomaticRetry(Attempts = 1)]
    public Task UpdateBook(Guid bookId, bool words, bool cover, CancellationToken cancellationToken) =>
        ForBookAsync(bookId, nameof(UpdateBook), ShortJob, () => updater.RunAsync(bookId, words, cover, cancellationToken), cancellationToken);

    /// <summary>A picture story's chart, redrawn with the owner's note before any page is drawn.</summary>
    [AutomaticRetry(Attempts = 1)]
    public Task RedrawStoryChart(Guid bookId, string? note, CancellationToken cancellationToken) =>
        ForBookAsync(bookId, nameof(RedrawStoryChart), ShortJob, () => stories.RedrawChartAsync(bookId, note, cancellationToken), cancellationToken);

    /// <summary>A story collection's current story, written again with the owner's note.</summary>
    [AutomaticRetry(Attempts = 1)]
    public Task RewriteCollectionStory(Guid bookId, int number, string? note, CancellationToken cancellationToken) =>
        ForBookAsync(bookId, nameof(RewriteCollectionStory), ShortJob, () => collections.RewriteStoryAsync(bookId, number, note, cancellationToken), cancellationToken);

    /// <summary>A history book's facts, looked up again for one story or for every story that has none.</summary>
    [AutomaticRetry(Attempts = 1)]
    public Task LookUpHistory(Guid bookId, int? storyNumber, string? note, CancellationToken cancellationToken) =>
        ForBookAsync(bookId, nameof(LookUpHistory), ShortJob, () => collections.LookUpHistoryAsync(bookId, storyNumber, note, cancellationToken), cancellationToken);

    /// <summary>The AI check of a story, asked for by the owner. The words are not changed.</summary>
    [AutomaticRetry(Attempts = 1)]
    public Task CheckStory(Guid bookId, int? storyNumber, CancellationToken cancellationToken) =>
        ForBookAsync(bookId, nameof(CheckStory), ShortJob, () => stories.CheckStoryAsync(bookId, storyNumber, cancellationToken), cancellationToken);

    /// <summary>One page's words, improved the way the owner asked.</summary>
    [AutomaticRetry(Attempts = 1)]
    public Task ImproveWords(Guid bookId, int pageNumber, ImproveKind kind, int? line, string? note, CancellationToken cancellationToken) =>
        ForBookAsync(bookId, nameof(ImproveWords), ShortJob, () => improver.ImproveAsync(bookId, new ImproveRequest(pageNumber, kind, line, note), cancellationToken), cancellationToken);

    /// <summary>One picture of a story collection's current story, redrawn with the owner's note.</summary>
    [AutomaticRetry(Attempts = 1)]
    public Task RedrawCollectionPicture(Guid bookId, int pageNumber, string? note, CancellationToken cancellationToken) =>
        ForBookAsync(bookId, nameof(RedrawCollectionPicture), ShortJob, () => collections.RedrawPictureAsync(bookId, pageNumber, note, cancellationToken), cancellationToken);

    /// <summary>One book of the picture test (Settings). It is never published.</summary>
    [AutomaticRetry(Attempts = 1)]
    public Task DrawPictureTest(Guid bookId, CancellationToken cancellationToken) =>
        ForBookAsync(bookId, nameof(DrawPictureTest), ShortJob, () => pictureTest.DrawAsync(bookId, cancellationToken), cancellationToken);

    // Jobs queued before Phase 23 have no cancellation token: Hangfire finds a queued job by its exact parameters, so
    // these keep jobs that were waiting during that update working. New jobs use the methods above.

    [AutomaticRetry(Attempts = 2)]
    public Task PrepareIdea(Guid bookId, string? note) => PrepareIdea(bookId, note, CancellationToken.None);

    [AutomaticRetry(Attempts = 2)]
    public Task Generate(Guid bookId) => Generate(bookId, CancellationToken.None);

    [AutomaticRetry(Attempts = 2)]
    public Task RedoPages(Guid bookId) => RedoPages(bookId, CancellationToken.None);

    [AutomaticRetry(Attempts = 1)]
    public Task RedrawStoryChart(Guid bookId, string? note) => RedrawStoryChart(bookId, note, CancellationToken.None);

    [AutomaticRetry(Attempts = 1)]
    public Task RewriteCollectionStory(Guid bookId, int number, string? note) => RewriteCollectionStory(bookId, number, note, CancellationToken.None);

    [AutomaticRetry(Attempts = 1)]
    public Task RedrawCollectionPicture(Guid bookId, int pageNumber, string? note) => RedrawCollectionPicture(bookId, pageNumber, note, CancellationToken.None);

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
        var waiting = await db.Books.CountAsync(b => b.ArchivedAt == null && (b.Status == BookStatus.DraftReady || b.Status == BookStatus.ListingReady || b.Status == BookStatus.Idea));
        if (waiting > 0)
        {
            db.Alerts.Add(new Alert { Level = AlertLevel.Info, At = clock.GetUtcNow(), Message = $"Good morning: {waiting} book(s) are waiting for your decision." });
            await db.SaveChangesAsync();
        }
    }
}
