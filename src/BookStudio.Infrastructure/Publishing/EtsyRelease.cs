using System.Text.Json;
using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Identity;
using BookStudio.Infrastructure.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BookStudio.Infrastructure.Publishing;

/// <summary>The switch "Publish on Etsy by itself after Gate 3", with who last changed it and when.</summary>
public sealed record EtsyReleaseSwitch(bool On, string? By = null, DateTimeOffset? At = null);

/// <summary>What approving a book at Gate 3 does on Etsy.</summary>
/// <param name="GoesLive">True when the listing goes live by itself in its slot; false when it stops as a draft.</param>
/// <param name="WhyDraft">Why it stays a draft, for the owner.</param>
public sealed record EtsyReleasePlan(bool GoesLive, string? WhyDraft);

/// <summary>Decides whether an approved book's Etsy listing goes live by itself (Phase 26). The owner turns it on in
/// Settings, sees the result at Gate 3, and that approval is what allows it.</summary>
public sealed class EtsyRelease(
    AppSettings settings,
    EtsyConnection etsy,
    Admins admins,
    IFileStore files,
    IOptions<StoreRulesOptions> stores,
    TimeProvider clock,
    ILogger<EtsyRelease> logger)
{
    public const string Key = "Etsy:AutoRelease";

    public async Task<EtsyReleaseSwitch> GetSwitchAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return JsonSerializer.Deserialize<EtsyReleaseSwitch>(await settings.GetAsync(Key, "{}", cancellationToken)) ?? new(false);
        }
        catch (JsonException)
        {
            return new(false); // Unreadable means off: nothing goes live by accident.
        }
    }

    /// <summary>Turns automatic release on or off. Only the owner's account can. Returns a problem, or null when saved.</summary>
    public async Task<string?> SetSwitchAsync(bool on, string userId, string by, CancellationToken cancellationToken = default)
    {
        if (!await admins.IsAdminAsync(userId, cancellationToken))
        {
            return "Only the owner's account (the first one made) can change automatic release.";
        }

        await settings.SetAsync(Key, JsonSerializer.Serialize(new EtsyReleaseSwitch(on, by, clock.GetUtcNow())), cancellationToken);
        await settings.SaveAsync(cancellationToken);
        logger.LogInformation("Automatic Etsy release turned {State} by {By}", on ? "on" : "off", by);
        return null;
    }

    /// <summary>What approving <paramref name="book"/> (with its versions loaded) at Gate 3 would do.</summary>
    public async Task<EtsyReleasePlan> PlanAsync(Book book, CancellationToken cancellationToken = default)
    {
        if (!(await GetSwitchAsync(cancellationToken)).On)
        {
            return new(false, "Automatic release is off in Settings → Etsy shop.");
        }

        if (stores.Value.For(Store.Etsy).KeepAsDraft.Contains(book.Type))
        {
            return new(false, "This kind of book stays a draft: Etsy bans guides made with AI, and this may count as one. You decide in Etsy.");
        }

        if (await etsy.CredentialsAsync(cancellationToken) is null)
        {
            return new(false, "Your Etsy shop isn't connected in Settings.");
        }

        if (book.CurrentVersion is not { } version || !files.Exists(BookFiles.Preview(book.Id, version.Number, 1)))
        {
            return new(false, "This book was laid out before the app made page previews, which Etsy asks for.");
        }

        return new(true, null);
    }
}
