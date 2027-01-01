using BookStudio.Core.Kids;
using Hangfire;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Kids;

/// <summary>The kids' app's work in the background. It shares the shop's thread, so a book that is being drawn for hours
/// doesn't hold it up. Every job can run twice without harm.</summary>
[Queue(Queue)]
[AutomaticRetry(Attempts = 0)]
public sealed class KidsJobs(KidsDbContext db, ReleaseBuilder builder, TitleService titles, ArtworkService artworks)
{
    public const string Queue = "kids";

    public async Task Prepare(Guid titleId, DateTimeOffset asked, string by, CancellationToken cancellationToken)
    {
        try
        {
            await builder.BuildAsync(titleId, asked, by, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var problem = ex is KidsRuleException ? ex.Message[..Math.Min(ex.Message.Length, 300)] : "Something went wrong while preparing. Please try again.";
            await db.Titles.Where(t => t.Id == titleId && t.PreparingSince == asked)
                .ExecuteUpdateAsync(t => t.SetProperty(x => x.PreparingSince, (DateTimeOffset?)null).SetProperty(x => x.Problem, problem), CancellationToken.None);
            if (ex is not KidsRuleException)
            {
                throw; // To the log and to Today.
            }
        }
    }

    public Task CleanArtworks(CancellationToken cancellationToken) => artworks.CleanAsync(cancellationToken);

    public Task WatchBooks(CancellationToken cancellationToken) => titles.WatchAsync(cancellationToken);
}
