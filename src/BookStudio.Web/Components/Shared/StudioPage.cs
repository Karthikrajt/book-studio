using BookStudio.Infrastructure.Data;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Web.Components.Shared;

/// <summary>Base for app pages. Each load or action gets its own short-lived service scope (and database
/// context), so a page that stays open on the phone never shows stale data or shares a context between clicks.</summary>
public abstract class StudioPage : ComponentBase, IDisposable
{
    private Timer? poll;

    [Inject] protected IServiceScopeFactory ScopeFactory { get; set; } = default!;
    [Inject] protected NavigationManager Navigation { get; set; } = default!;
    [Inject] private ILoggerFactory LoggerFactory { get; set; } = default!;

    [CascadingParameter] protected Task<AuthenticationState> AuthenticationState { get; set; } = default!;

    /// <summary>An error from the last action, shown at the top of the page.</summary>
    protected string? Error { get; set; }

    /// <summary>A short confirmation from the last action.</summary>
    protected string? Message { get; set; }

    protected bool Busy { get; set; }

    /// <summary>The signed-in account's id, for checks such as "only the admin may change this".</summary>
    protected async Task<string?> UserIdAsync() =>
        (await AuthenticationState).User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

    protected async Task<string> UserNameAsync() =>
        (await AuthenticationState).User.Identity?.Name ?? "owner";

    protected async Task<T> QueryAsync<T>(Func<BookStudioDbContext, Task<T>> query)
    {
        await using var scope = ScopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BookStudioDbContext>();
        db.ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.NoTracking;
        return await query(db);
    }

    /// <summary>Runs an action with fresh services. Rule errors (such as a status move that isn't allowed)
    /// are shown on the page instead of breaking it.</summary>
    protected async Task<bool> ActAsync(Func<IServiceProvider, Task> action, string? success = null)
    {
        if (Busy)
        {
            return false;
        }

        Busy = true;
        Error = null;
        Message = null;
        try
        {
            await using var scope = ScopeFactory.CreateAsyncScope();
            await action(scope.ServiceProvider);
            Message = success;
            return true;
        }
        catch (InvalidOperationException ex)
        {
            Error = ex.Message;
            return false;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Anything unexpected: keep the page (and what the owner typed) and say it plainly; details go to the log.
            LoggerFactory.CreateLogger(GetType()).LogError(ex, "Action failed on {Page}", GetType().Name);
            Error = "Something went wrong and nothing was changed. What you typed is still here, so you can try again. If it keeps happening, the server log has the details.";
            return false;
        }
        finally
        {
            Busy = false;
        }
    }

    /// <summary>Reloads the page every few seconds while background work runs (for example while the
    /// page list is being made), and stops once <paramref name="stillWaiting"/> is false.</summary>
    protected void PollWhile(Func<bool> stillWaiting, Func<Task> reload, int seconds = 4)
    {
        poll?.Dispose();
        if (!stillWaiting())
        {
            return;
        }

        poll = new Timer(_ => _ = InvokeAsync(async () =>
        {
            await reload();
            if (!stillWaiting())
            {
                poll?.Dispose();
                poll = null;
            }

            StateHasChanged();
        }), null, TimeSpan.FromSeconds(seconds), TimeSpan.FromSeconds(seconds));
    }

    public void Dispose()
    {
        poll?.Dispose();
        GC.SuppressFinalize(this);
    }
}
