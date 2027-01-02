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

/// <summary>The switch "Publish by itself after Gate 3" of one store, with who last changed it and when.</summary>
public sealed record ReleaseSwitch(bool On, string? By = null, DateTimeOffset? At = null);

/// <summary>What approving a book at Gate 3 does on one store.</summary>
/// <param name="GoesLive">True when the listing goes live by itself in its slot; false when it stops as a draft.</param>
/// <param name="WhyDraft">Why it stays a draft, for the owner.</param>
public sealed record ReleasePlan(bool GoesLive, string? WhyDraft);

/// <summary>Decides whether an approved book's listing goes live by itself on a store with an API (Phases 26 and 28).
/// The owner turns it on per store in Settings, sees the result at Gate 3, and that approval is what allows it.</summary>
public sealed class StoreRelease(
    AppSettings settings,
    EtsyConnection etsy,
    GumroadConnection gumroad,
    Admins admins,
    IFileStore files,
    IOptions<StoreRulesOptions> stores,
    TimeProvider clock,
    ILogger<StoreRelease> logger)
{
    /// <summary>The stores the app can publish on.</summary>
    public static readonly IReadOnlyList<Store> Stores = [Store.Etsy, Store.Gumroad];

    public static string Key(Store store) => $"{store}:AutoRelease";

    public async Task<ReleaseSwitch> GetSwitchAsync(Store store, CancellationToken cancellationToken = default)
    {
        try
        {
            return JsonSerializer.Deserialize<ReleaseSwitch>(await settings.GetAsync(Key(store), "{}", cancellationToken)) ?? new(false);
        }
        catch (JsonException)
        {
            return new(false); // Unreadable means off: nothing goes live by accident.
        }
    }

    /// <summary>Turns automatic release on or off. Only the owner's account can. Returns a problem, or null when saved.</summary>
    public async Task<string?> SetSwitchAsync(Store store, bool on, string userId, string by, CancellationToken cancellationToken = default)
    {
        if (!await admins.IsAdminAsync(userId, cancellationToken))
        {
            return "Only the owner's account (the first one made) can change automatic release.";
        }

        if (on && store == Store.Gumroad && (await gumroad.GetAsync(cancellationToken)).LastTest?.Passed != true)
        {
            return "Press Try an upload first. Automatic release can be turned on after that test has worked.";
        }

        await settings.SetAsync(Key(store), JsonSerializer.Serialize(new ReleaseSwitch(on, by, clock.GetUtcNow())), cancellationToken);
        await settings.SaveAsync(cancellationToken);
        logger.LogInformation("Automatic {Store} release turned {State} by {By}", store, on ? "on" : "off", by);
        return null;
    }

    public async Task<bool> IsConnectedAsync(Store store, CancellationToken cancellationToken = default) => store switch
    {
        Store.Etsy => await etsy.CredentialsAsync(cancellationToken) is not null,
        Store.Gumroad => await gumroad.TokenAsync(cancellationToken) is not null,
        _ => false,
    };

    /// <summary>What approving <paramref name="book"/> (with its versions loaded) at Gate 3 would do on a store.</summary>
    public async Task<ReleasePlan> PlanAsync(Book book, Store store, CancellationToken cancellationToken = default)
    {
        var name = Publisher.StoreName(store);
        if (book.UpdatingFrom is not null && book.Listings.Any(l => l.Store == store && l.StoreListingId is not null))
        {
            return new(false, $"{name} already has this book. After you approve, upload the new files there yourself.");
        }

        if (!(await GetSwitchAsync(store, cancellationToken)).On)
        {
            return new(false, $"Automatic release is off in Settings → {name}.");
        }

        if (stores.Value.For(store).KeepAsDraft.Contains(book.Type))
        {
            return new(false, $"This kind of book stays a draft: {name} bans guides made with AI, and this may count as one. You decide in {name}.");
        }

        if (!await IsConnectedAsync(store, cancellationToken))
        {
            return new(false, $"{name} isn't connected in Settings.");
        }

        if (book.CurrentVersion is not { } version || !files.Exists(BookFiles.Preview(book.Id, version.Number, 1)))
        {
            return new(false, "This book was laid out before the app made page previews, which buyers need to see.");
        }

        return new(true, null);
    }

    /// <summary>The stores where approving the book would put it on sale by itself.</summary>
    public async Task<List<Store>> GoesLiveOnAsync(Book book, CancellationToken cancellationToken = default)
    {
        var live = new List<Store>();
        foreach (var store in Stores.Where(s => book.Listings.Any(l => l.Store == s)))
        {
            if ((await PlanAsync(book, store, cancellationToken)).GoesLive)
            {
                live.Add(store);
            }
        }

        return live;
    }
}
