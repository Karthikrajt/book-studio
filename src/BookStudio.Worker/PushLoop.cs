using BookStudio.Infrastructure.Push;

namespace BookStudio.Worker;

/// <summary>Looks for news every 15 seconds and sends it to the phones and computers that asked for it. Not a Hangfire job:
/// those run at most once a minute and could wait behind a book that is being drawn.</summary>
public sealed partial class PushLoop(IServiceScopeFactory scopes, ILogger<PushLoop> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<PushNews>().SendAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
            {
                Problem(ex); // Such as a database that is restarting. The next look is the retry.
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Looking for notifications to send failed")]
    private partial void Problem(Exception ex);
}
