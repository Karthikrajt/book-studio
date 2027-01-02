using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Jobs;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BookStudio.Infrastructure.Ai;

/// <summary>Follows the pictures ordered at half price, and starts a book's work again when all of its pictures are drawn
/// (or refused). Asking is free.</summary>
public sealed class PictureOrders(BookStudioDbContext db, AiGateway ai, IBackgroundJobClient jobs, TimeProvider clock, ILogger<PictureOrders> logger)
{
    public async Task CheckAsync(CancellationToken cancellationToken = default)
    {
        var open = await db.PictureOrders
            .Where(o => o.UsedAt == null && db.Books.Any(b => b.Id == o.BookId && b.Status == BookStatus.Generating && b.ArchivedAt == null))
            .OrderBy(o => o.OrderedAt).ToListAsync(cancellationToken);
        foreach (var order in open.Where(IsWaiting))
        {
            try
            {
                await ai.CheckOrderAsync(order, cancellationToken);
            }
            catch (AiServiceException ex)
            {
                // The service or the key has a problem now: the next round asks again.
                logger.LogWarning(ex, "Could not check the half-price pictures");
                return;
            }
        }

        foreach (var book in open.GroupBy(o => o.BookId).Where(g => !g.Any(IsWaiting) && g.Any(o => o.ResumedAt is null && o.State != PictureOrderState.Waiting)))
        {
            foreach (var order in book)
            {
                order.ResumedAt = clock.GetUtcNow();
            }

            await db.SaveChangesAsync(cancellationToken);
            jobs.Enqueue<BookJobs>(j => j.Generate(book.Key, CancellationToken.None));
        }
    }

    private static bool IsWaiting(PictureOrder order) => order is { State: PictureOrderState.Waiting, RemoteId: not null };
}
