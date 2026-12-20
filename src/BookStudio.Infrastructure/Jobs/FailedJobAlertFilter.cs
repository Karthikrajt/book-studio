using BookStudio.Core.Common;
using BookStudio.Infrastructure.Data;
using Hangfire.States;
using Hangfire.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Infrastructure.Jobs;

/// <summary>When a background job ends in Failed (its retries are used up), adds an alert for the owner on the
/// Today screen. The alert names the job and the error type only: error messages can hold provider details, and
/// the full error stays in the job dashboard and the worker log.</summary>
public sealed class FailedJobAlertFilter(IServiceScopeFactory scopes) : IApplyStateFilter
{
    public void OnStateApplied(ApplyStateContext context, IWriteOnlyTransaction transaction)
    {
        if (context.NewState is not FailedState failed)
        {
            return;
        }

        var job = context.BackgroundJob.Job;
        var name = job is null ? "A background job" : $"{job.Type.Name}.{job.Method.Name}";
        Guid? bookId = job?.Args.OfType<Guid>().FirstOrDefault() is { } id && id != Guid.Empty ? id : null;
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<BookStudioDbContext>();
            var bookExists = bookId is { } b && db.Books.Any(x => x.Id == b);
            db.Alerts.Add(new Alert
            {
                Level = AlertLevel.Warning,
                BookId = bookExists ? bookId : null,
                At = DateTimeOffset.UtcNow,
                Message = Message(name, failed.Exception),
            });
            db.SaveChanges();
        }
        catch (Exception)
        {
            // An alert must never break the job queue.
        }
    }

    public void OnStateUnapplied(ApplyStateContext context, IWriteOnlyTransaction transaction)
    {
    }

    public static string Message(string job, Exception? error) =>
        $"Background job {job} failed after its retries ({error?.GetType().Name ?? "unknown error"}). Open Jobs for details.";
}
