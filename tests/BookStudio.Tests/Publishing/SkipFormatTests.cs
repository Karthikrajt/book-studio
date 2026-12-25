using BookStudio.Core.Books;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Publishing;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Tests.Publishing;

/// <summary>Phase 26, US1: story books made earlier have a Kindle slot but no Kindle file. The owner can skip it.</summary>
public sealed class SkipFormatTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    [Fact]
    public async Task Skipping_the_Kindle_slot_frees_its_week_and_lets_the_book_move_on()
    {
        await using var services = new TestServices(database, new() { ["Stores:0:Formats:0"] = "Paperback" });
        var bookId = await TestBooks.DraftAsync(services);
        Guid paperback, kindle;
        using (var scope = services.Scope())
        {
            var db = services.Db(scope);
            await db.Books.Where(b => b.Id == bookId).ExecuteUpdateAsync(s => s.SetProperty(b => b.Status, BookStatus.Publishing));
            var now = services.Clock.GetUtcNow();
            PublishJob Job(BookFormat format) => new()
            {
                Listing = new Listing { BookId = bookId, Store = Store.Kdp, Format = format, Title = "t" },
                ScheduledFor = now,
                Status = PublishJobStatus.InProgress,
            };
            var (p, k) = (Job(BookFormat.Paperback), Job(BookFormat.Ebook));
            db.PublishJobs.AddRange(p, k);
            db.PlatformQuotas.Add(new PlatformQuota { Store = Store.Kdp, Format = BookFormat.Ebook, WeekStart = new StoreRule().WeekStart(now), Used = 1, Limit = 2 });
            await db.SaveChangesAsync();
            (paperback, kindle) = (p.Id, k.Id);
        }

        using (var scope = services.Scope())
        {
            await services.Get<Publisher>(scope).MarkSubmittedAsync(paperback, null);
            Assert.Equal(BookStatus.Publishing, (await services.Db(scope).Books.SingleAsync(b => b.Id == bookId)).Status);
        }

        using (var scope = services.Scope())
        {
            // A format the app does make can't be skipped this way.
            await Assert.ThrowsAsync<InvalidOperationException>(() => services.Get<Publisher>(scope).SkipAsync(paperback));
            await services.Get<Publisher>(scope).SkipAsync(kindle);
        }

        using (var scope = services.Scope())
        {
            var db = services.Db(scope);
            Assert.Equal(BookStatus.InStoreReview, (await db.Books.SingleAsync(b => b.Id == bookId)).Status);
            Assert.Equal(PublishJobStatus.Cancelled, (await db.PublishJobs.SingleAsync(j => j.Id == kindle)).Status);
            Assert.Equal(0, (await db.PlatformQuotas.SingleAsync()).Used);
        }
    }
}
