using BookStudio.Infrastructure.Planning;
using Hangfire;

namespace BookStudio.Infrastructure.Jobs;

/// <summary>The income planner's weekly run. It only suggests books; the owner decides.</summary>
public sealed class PlannerJobs(IncomePlanner planner)
{
    [AutomaticRetry(Attempts = 1)]
    [DisableConcurrentExecution(timeoutInSeconds: 600)]
    public Task PlanWeek(CancellationToken cancellationToken) => planner.RunWeeklyAsync(cancellationToken);
}
