namespace BookStudio.Worker;

/// <summary>
/// Placeholder background service. Later tasks replace this with Hangfire jobs
/// (generate, check, lay out, publish, import sales, back up).
/// </summary>
public sealed class Worker(ILogger<Worker> logger) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("worker started");
        return Task.CompletedTask;
    }
}
