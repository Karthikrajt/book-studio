using BookStudio.Infrastructure.Planning;
using Hangfire;

namespace BookStudio.Infrastructure.Jobs;

/// <summary>Follows the half-price pictures.</summary>
public sealed class PictureJobs(BookStudio.Infrastructure.Ai.PictureOrders orders)
{
    [AutomaticRetry(Attempts = 0)]
    [DisableConcurrentExecution(timeoutInSeconds: 60)]
    public Task CheckOrders(CancellationToken cancellationToken) => orders.CheckAsync(cancellationToken);
}

/// <summary>The income planner's weekly run. It only suggests books; the owner decides.</summary>
public sealed class PlannerJobs(IncomePlanner planner)
{
    [AutomaticRetry(Attempts = 1)]
    [DisableConcurrentExecution(timeoutInSeconds: 600)]
    public Task PlanWeek(CancellationToken cancellationToken) => planner.RunWeeklyAsync(cancellationToken);
}
