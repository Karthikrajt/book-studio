using System.IO.Compression;
using BookStudio.Core.Books;
using BookStudio.Core.Publishing;
using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Jobs;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Publishing;
using BookStudio.Infrastructure.Stories;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Books;

/// <summary>Phase 23, T040: every kind of book still goes from an idea through the three gates to its KDP package. The
/// background steps are the jobs the app really queues, run in order.</summary>
public sealed class EveryBookTypeTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    private static async Task Step(TestServices services, Func<IServiceProvider, Task> action)
    {
        using var scope = services.Scope();
        await action(scope.ServiceProvider);
    }

    private static Task Gate(TestServices services, Func<BookWorkflow, Task> action) => Step(services, sp => action(sp.GetRequiredService<BookWorkflow>()));

    private static async Task<Book> BookAsync(TestServices services, Guid id)
    {
        using var scope = services.Scope();
        return await TestBooks.LoadAsync(services, scope, id);
    }

    /// <summary>Runs what the app queued, as the worker does, until nothing is left. Publishing itself is left out.</summary>
    private static async Task RunJobsAsync(TestServices services)
    {
        while (services.Jobs.Queued.Count > 0)
        {
            var job = services.Jobs.Queued[0];
            services.Jobs.Queued.RemoveAt(0);
            if (job.Method.Name == nameof(BookJobs.PublishDue))
            {
                continue;
            }

            await Step(services, async sp =>
            {
                var target = ActivatorUtilities.GetServiceOrCreateInstance<BookJobs>(sp);
                await (Task)job.Method.Invoke(target, [.. job.Args])!;
            });
        }
    }

    [Theory]
    [InlineData(BookType.Colouring, 10, false)]
    [InlineData(BookType.Colouring, 10, true)]
    [InlineData(BookType.HowToDraw, 10, false)]
    [InlineData(BookType.ColourByExample, 10, false)]
    [InlineData(BookType.Activity, 12, false)]
    [InlineData(BookType.PictureStory, 12, false)]
    [InlineData(BookType.Comic, 12, false)]
    [InlineData(BookType.StoryCollection, 3, false)]
    [InlineData(BookType.PictureStory, 12, true)]
    [InlineData(BookType.Comic, 12, true)]
    [InlineData(BookType.StoryCollection, 3, true)]
    public async Task A_book_goes_from_idea_to_package(BookType type, int size, bool superheroes)
    {
        await using var services = new TestServices(database);
        await Step(services, sp => sp.GetRequiredService<PromptLibrary>().SeedAsync());
        Guid id = default;
        await Gate(services, async w => id = (await w.CreateIdeaAsync(new NewIdea(type, "Dishu and Ruva fly a kite", "Kite Day", "kites", "5-7", size, null, null, Superheroes: superheroes), "owner")).Id);
        await RunJobsAsync(services);
        var story = BookTypes.IsStory(type);
        await Gate(services, w => w.ApproveIdeaAsync(id, "owner", null));
        await RunJobsAsync(services);
        if (story)
        {
            await Gate(services, w => w.ApproveStoryChartAsync(id, "owner"));
            await RunJobsAsync(services);
        }

        if (type == BookType.StoryCollection)
        {
            for (var n = 1; n <= size; n++)
            {
                await Step(services, sp => sp.GetRequiredService<StoryCollectionWorkflow>().ApproveWordsAsync(id, n, "owner"));
                await RunJobsAsync(services);
                await Step(services, sp => sp.GetRequiredService<StoryCollectionWorkflow>().ApprovePicturesAsync(id, n, "owner"));
                await RunJobsAsync(services);
            }
        }

        var book = await BookAsync(services, id);
        Assert.Equal(BookStatus.DraftReady, book.Status);
        Assert.Equal(superheroes, book.Superheroes);

        // Only stories are planned and reviewed; the other books are made as before.
        var version = book.CurrentVersion!;
        Assert.Equal(story, version.StoryPlanJson is not null);
        Assert.Equal(story, version.StoryReviewJson is not null);
        Assert.All(version.StoryReviews.Reviews, r => Assert.True(r.Complete));
        Assert.Equal(type == BookType.StoryCollection ? size : story ? 1 : 0, version.StoryReviews.Reviews.Count);

        if (type is BookType.PictureStory or BookType.Comic)
        {
            await Step(services, sp => sp.GetRequiredService<StoryImprover>().RequestAsync(id, new ImproveRequest(2, ImproveKind.Simpler)));
            await RunJobsAsync(services);
            var improved = await BookAsync(services, id);
            Assert.Equal(version.Number + 1, improved.CurrentVersion!.Number);
            Assert.Null(improved.CurrentVersion.StoryPlan!.RewriteOf(2).Problem);
        }

        await Gate(services, w => w.ApproveDraftAsync(id, "owner", null));
        await RunJobsAsync(services);
        await Gate(services, w => w.ApproveListingAsync(id, "owner", null));
        book = await BookAsync(services, id);
        Assert.Equal(BookStatus.Queued, book.Status);
        Assert.Equal([1, 2, 3], book.Approvals.Where(a => a.Decision == ApprovalDecision.Approved).Select(a => a.Gate).Order());

        await Step(services, async sp =>
        {
            var (_, zip) = await sp.GetRequiredService<PublishingPackage>().BuildAsync(id, Store.Kdp);
            using var archive = new ZipArchive(new MemoryStream(zip));
            Assert.All(new[] { "-interior.pdf", "-cover.pdf" }, end => Assert.True(archive.Entries.Single(e => e.Name.EndsWith(end, StringComparison.Ordinal)).Length > 10_000));
        });

        // Phase 26: only formats the app has files for get a slot, so every kind of book can reach Live.
        await Step(services, async sp =>
        {
            var (_, zip) = await sp.GetRequiredService<PublishingPackage>().BuildAsync(id, Store.Etsy);
            using var archive = new ZipArchive(new MemoryStream(zip));
            Assert.All(new[] { "-letter.pdf", "-a4.pdf" }, end => Assert.True(archive.Entries.Single(e => e.Name.EndsWith(end, StringComparison.Ordinal)).Length > 10_000));
        });
        await Step(services, async sp =>
        {
            var previews = await sp.GetRequiredService<BookStudio.Core.Common.IFileStore>().ReadPreviewsAsync(id, book.CurrentVersion!.Number);
            Assert.Equal(Math.Min(size, BookFiles.PreviewCount), previews.Count);
        });
        await Step(services, sp => sp.GetRequiredService<Publisher>().RunDueAsync());
        await Step(services, async sp =>
        {
            var jobs = await sp.GetRequiredService<BookStudioDbContext>().PublishJobs.Include(j => j.Listing).ToListAsync();
            Assert.Equal([(Store.Kdp, BookFormat.Paperback), (Store.Etsy, BookFormat.PrintablePdf)], jobs.Select(j => (j.Listing!.Store, j.Listing.Format)).Order());
            await sp.GetRequiredService<Publisher>().MarkSubmittedAsync(jobs.Single(j => j.Listing!.Store == Store.Kdp).Id, null);
        });
        Assert.Equal(BookStatus.InStoreReview, (await BookAsync(services, id)).Status);
        await Step(services, sp => sp.GetRequiredService<Publisher>().MarkLiveAsync(id));
        Assert.Equal(BookStatus.Live, (await BookAsync(services, id)).Status);

        if (type == BookType.PictureStory)
        {
            await Gate(services, async w => Assert.Equal(superheroes, (await w.MakeEditionAsync(id, "Tamil", "owner")).Superheroes));
        }
    }
}
