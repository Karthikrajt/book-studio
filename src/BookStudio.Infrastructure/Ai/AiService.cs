using System.Security.Cryptography;
using System.Text.Json;
using BookStudio.Infrastructure.Identity;
using BookStudio.Infrastructure.Settings;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BookStudio.Infrastructure.Ai;

/// <summary>The AI service chosen in Settings: which provider, which models, their prices, and the API key.
/// The key is stored encrypted with ASP.NET Core data protection (keys in /var/bookstudio/keys), so a copy of
/// the database or a backup alone can't reveal it. It is never shown again, only its last four characters.</summary>
public sealed record AiServiceSettings
{
    /// <summary>"Fake" (the stand-in: no key, no cost, placeholder drawings) or "OpenAi" (OpenAI or a service
    /// with the same API).</summary>
    public string Provider { get; set; } = "Fake";
    public string BaseUrl { get; set; } = "https://api.openai.com/v1/";
    public string TextModel { get; set; } = "";
    public string VisionModel { get; set; } = "";
    public string ImageModel { get; set; } = "";

    public decimal TextInputUsdPerMillion { get; set; }
    public decimal TextOutputUsdPerMillion { get; set; }
    public decimal ImageLowUsd { get; set; }
    public decimal ImageMediumUsd { get; set; }
    public decimal ImageHighUsd { get; set; }

    /// <summary>The API key, encrypted. Null when none was saved in Settings.</summary>
    public string? ProtectedApiKey { get; set; }

    /// <summary>The key's last four characters, to recognise it.</summary>
    public string? KeyHint { get; set; }
    public string? KeySavedBy { get; set; }
    public DateTimeOffset? KeySavedAt { get; set; }

    // ---- Google AI Studio, the second drawing service (Phase 59). Settings saved before it have none of these. ----

    public string GoogleImageModel { get; set; } = new Google.GoogleOptions().ImageModel;
    public decimal GoogleInputUsdPerMillion { get; set; } = new Google.GoogleOptions().InputUsdPerMillion;
    public decimal GoogleTextOutputUsdPerMillion { get; set; } = new Google.GoogleOptions().TextOutputUsdPerMillion;
    public decimal GoogleImageOutputUsdPerMillion { get; set; } = new Google.GoogleOptions().ImageOutputUsdPerMillion;

    /// <summary>New books start with Google as the one who draws. The owner can still change each book until Gate 1.</summary>
    public bool GoogleForNewBooks { get; set; }

    /// <summary>The Google key, encrypted like the other one.</summary>
    public string? GoogleProtectedApiKey { get; set; }
    public string? GoogleKeyHint { get; set; }
    public string? GoogleKeySavedBy { get; set; }
    public DateTimeOffset? GoogleKeySavedAt { get; set; }

    public bool UsesFake => !string.Equals(Provider, "OpenAi", StringComparison.OrdinalIgnoreCase);

    public static AiServiceSettings From(AiOptions o) => new()
    {
        Provider = o.UsesFake ? "Fake" : "OpenAi",
        BaseUrl = o.OpenAi.BaseUrl,
        TextModel = o.OpenAi.TextModel,
        VisionModel = o.OpenAi.VisionModel,
        ImageModel = o.OpenAi.ImageModel,
        TextInputUsdPerMillion = o.OpenAi.TextInputUsdPerMillion,
        TextOutputUsdPerMillion = o.OpenAi.TextOutputUsdPerMillion,
        ImageLowUsd = o.OpenAi.ImageLowUsd,
        ImageMediumUsd = o.OpenAi.ImageMediumUsd,
        ImageHighUsd = o.OpenAi.ImageHighUsd,
        GoogleImageModel = o.Google.ImageModel,
        GoogleInputUsdPerMillion = o.Google.InputUsdPerMillion,
        GoogleTextOutputUsdPerMillion = o.Google.TextOutputUsdPerMillion,
        GoogleImageOutputUsdPerMillion = o.Google.ImageOutputUsdPerMillion,
        GoogleForNewBooks = o.Google.ForNewBooks,
    };

    /// <summary>Checks the values. Returns a problem in plain words, or null.</summary>
    public string? Problem()
    {
        if (UsesFake)
        {
            return null;
        }

        if (!Uri.TryCreate(BaseUrl, UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps)
        {
            return "The service address must start with https://.";
        }

        if (new[] { TextModel, VisionModel, ImageModel }.Any(m => string.IsNullOrWhiteSpace(m) || m.Length > 100))
        {
            return "Fill in the three model names (up to 100 characters each).";
        }

        if (string.IsNullOrWhiteSpace(GoogleImageModel) || GoogleImageModel.Length > 100)
        {
            return "Fill in Google's drawing model (up to 100 characters).";
        }

        if (new[] { GoogleInputUsdPerMillion, GoogleTextOutputUsdPerMillion, GoogleImageOutputUsdPerMillion, TextInputUsdPerMillion, TextOutputUsdPerMillion, ImageLowUsd, ImageMediumUsd, ImageHighUsd }.Any(p => p < 0 || p > 1000))
        {
            return "Prices must be between $0 and $1,000. They are used to check the spending limits before each call.";
        }

        return null;
    }
}

/// <summary>What Settings shows about the AI service. The key itself is never included.</summary>
public sealed record AiServiceView(AiServiceSettings Settings, bool HasKey, bool KeyUnreadable, bool FromSettings, bool ServerFileHasKey,
    bool HasGoogleKey, bool GoogleKeyUnreadable, bool ServerFileHasGoogleKey);

/// <summary>The AI settings in use, kept in memory so the AI models can be picked without a database call.
/// It is refreshed after a save and every 30 seconds by <see cref="AiServiceRefresher"/>, so the worker
/// picks up a change made in the web app within half a minute. Before anything is saved in Settings it
/// holds the server's configuration (the "Ai" section and its environment variables).</summary>
public sealed class AiServiceCache(IOptions<AiOptions> options)
{
    private AiOptions? current;

    /// <summary>Services and models that refused an exact answer format, so it isn't tried on every call.
    /// Forgotten when the app restarts.</summary>
    internal System.Collections.Concurrent.ConcurrentDictionary<string, bool> NoExactFormat { get; } = new();

    public AiOptions Current => current ?? options.Value;

    public AiOptions ServerFile => options.Value;

    public void Set(AiOptions value) => current = value;
}

/// <summary>Reads and saves the AI service settings. Only the admin (the first account) may change them.</summary>
public sealed class AiServiceStore(
    AppSettings settings,
    IDataProtectionProvider protection,
    AiServiceCache cache,
    Admins admins,
    TimeProvider clock,
    ILogger<AiServiceStore> logger)
{
    public const string Key = "Ai:Service";
    private const string Purpose = "BookStudio.AiApiKey.v1";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private IDataProtector Protector => protection.CreateProtector(Purpose);

    public async Task<AiServiceView> GetAsync(CancellationToken cancellationToken = default)
    {
        var saved = await LoadAsync(cancellationToken);
        var server = cache.ServerFile;
        var value = saved ?? AiServiceSettings.From(server);
        var unreadable = saved?.ProtectedApiKey is { } p && Unprotect(p) is null;
        var googleUnreadable = saved?.GoogleProtectedApiKey is { } g && Unprotect(g) is null;
        return new AiServiceView(
            value with { ProtectedApiKey = null, GoogleProtectedApiKey = null },
            HasKey: saved?.ProtectedApiKey is not null && !unreadable,
            KeyUnreadable: unreadable,
            FromSettings: saved is not null,
            ServerFileHasKey: !string.IsNullOrWhiteSpace(server.OpenAi.ApiKey),
            HasGoogleKey: saved?.GoogleProtectedApiKey is not null && !googleUnreadable,
            GoogleKeyUnreadable: googleUnreadable,
            ServerFileHasGoogleKey: server.Google.HasKey);
    }

    /// <summary>Saves the provider, models and prices. A non-empty <paramref name="newApiKey"/> replaces the key;
    /// <paramref name="removeKey"/> deletes it. The Google key works the same way. Returns a problem in plain words, or null when saved.</summary>
    public async Task<string?> SaveAsync(AiServiceSettings value, string? newApiKey, bool removeKey, string userId, string by,
        string? newGoogleKey = null, bool removeGoogleKey = false, CancellationToken cancellationToken = default)
    {
        if (!await admins.IsAdminAsync(userId, cancellationToken))
        {
            return "Only the owner's account (the first one made) can change the AI service.";
        }

        var saved = await LoadAsync(cancellationToken);
        var next = value with
        {
            Provider = value.UsesFake ? "Fake" : "OpenAi",
            BaseUrl = EnsureSlash(value.BaseUrl.Trim()),
            TextModel = value.TextModel.Trim(),
            VisionModel = value.VisionModel.Trim(),
            ImageModel = value.ImageModel.Trim(),
            ProtectedApiKey = saved?.ProtectedApiKey,
            KeyHint = saved?.KeyHint,
            KeySavedBy = saved?.KeySavedBy,
            KeySavedAt = saved?.KeySavedAt,
            GoogleImageModel = value.GoogleImageModel.Trim(),
            GoogleProtectedApiKey = saved?.GoogleProtectedApiKey,
            GoogleKeyHint = saved?.GoogleKeyHint,
            GoogleKeySavedBy = saved?.GoogleKeySavedBy,
            GoogleKeySavedAt = saved?.GoogleKeySavedAt,
        };

        newApiKey = newApiKey?.Trim();
        if (!string.IsNullOrEmpty(newApiKey))
        {
            if (!LooksLikeAKey(newApiKey))
            {
                return "That doesn't look like an API key. Paste the whole key, with no spaces.";
            }

            next = next with
            {
                ProtectedApiKey = Protector.Protect(newApiKey),
                KeyHint = newApiKey[^4..],
                KeySavedBy = by,
                KeySavedAt = clock.GetUtcNow(),
            };
        }
        else if (removeKey)
        {
            next = next with { ProtectedApiKey = null, KeyHint = null, KeySavedBy = by, KeySavedAt = clock.GetUtcNow() };
        }

        newGoogleKey = newGoogleKey?.Trim();
        if (!string.IsNullOrEmpty(newGoogleKey))
        {
            if (!LooksLikeAKey(newGoogleKey))
            {
                return "That doesn't look like a Google API key. Paste the whole key, with no spaces.";
            }

            next = next with
            {
                GoogleProtectedApiKey = Protector.Protect(newGoogleKey),
                GoogleKeyHint = newGoogleKey[^4..],
                GoogleKeySavedBy = by,
                GoogleKeySavedAt = clock.GetUtcNow(),
            };
        }
        else if (removeGoogleKey)
        {
            next = next with { GoogleProtectedApiKey = null, GoogleKeyHint = null, GoogleKeySavedBy = by, GoogleKeySavedAt = clock.GetUtcNow() };
        }

        if (next.Problem() is { } problem)
        {
            return problem;
        }

        if (!next.UsesFake && next.ProtectedApiKey is null && string.IsNullOrWhiteSpace(cache.ServerFile.OpenAi.ApiKey))
        {
            return "Add the API key to use this service.";
        }

        await settings.SetAsync(Key, JsonSerializer.Serialize(next, Json), cancellationToken);
        await settings.SaveAsync(cancellationToken);
        cache.Set(Effective(next));
        // Who changed it and when, never the key.
        logger.LogInformation("AI service changed by {By}: provider {Provider}, key {KeyChange}, Google key {GoogleKeyChange}", by, next.Provider,
            Change(newApiKey, removeKey), Change(newGoogleKey, removeGoogleKey));
        return null;

        static string Change(string? key, bool remove) => !string.IsNullOrEmpty(key) ? "replaced" : remove ? "removed" : "unchanged";
    }

    private static bool LooksLikeAKey(string key) => key.Length is >= 8 and <= 400 && key.All(c => c is > ' ' and <= '~');

    /// <summary>Forgets the Settings choice and goes back to the server's configuration.</summary>
    public async Task<string?> ResetAsync(string userId, CancellationToken cancellationToken = default)
    {
        if (!await admins.IsAdminAsync(userId, cancellationToken))
        {
            return "Only the owner's account (the first one made) can change the AI service.";
        }

        await settings.SetAsync(Key, "", cancellationToken);
        await settings.SaveAsync(cancellationToken);
        cache.Set(cache.ServerFile);
        return null;
    }

    /// <summary>Loads the saved choice into the cache. Called at start-up and every 30 seconds.</summary>
    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        var saved = await LoadAsync(cancellationToken);
        cache.Set(saved is null ? cache.ServerFile : Effective(saved));
    }

    /// <summary>The options the AI clients use: the server file, overridden by what was saved in Settings.</summary>
    internal AiOptions Effective(AiServiceSettings saved)
    {
        var server = cache.ServerFile;
        var key = saved.ProtectedApiKey is { } p ? Unprotect(p) ?? "" : server.OpenAi.ApiKey;
        return new AiOptions
        {
            Provider = saved.UsesFake ? "Fake" : "OpenAi",
            UsdToInr = server.UsdToInr,
            FakeCostUsd = server.FakeCostUsd,
            OpenAi = new OpenAiOptions
            {
                ApiKey = key,
                BaseUrl = saved.BaseUrl,
                TextModel = saved.TextModel,
                VisionModel = saved.VisionModel,
                ImageModel = saved.ImageModel,
                TextInputUsdPerMillion = saved.TextInputUsdPerMillion,
                TextOutputUsdPerMillion = saved.TextOutputUsdPerMillion,
                ImageLowUsd = saved.ImageLowUsd,
                ImageMediumUsd = saved.ImageMediumUsd,
                ImageHighUsd = saved.ImageHighUsd,
                ImageReferenceUsd = server.OpenAi.ImageReferenceUsd,
                ImageModels = server.OpenAi.ImageModels,
                TimeoutSeconds = server.OpenAi.TimeoutSeconds,
                Retries = server.OpenAi.Retries,
                RetryDelaysSeconds = server.OpenAi.RetryDelaysSeconds,
                MaxRetryWaitSeconds = server.OpenAi.MaxRetryWaitSeconds,
            },
            Google = new Google.GoogleOptions
            {
                ApiKey = saved.GoogleProtectedApiKey is { } g ? Unprotect(g) ?? "" : server.Google.ApiKey,
                BaseUrl = server.Google.BaseUrl,
                ImageModel = saved.GoogleImageModel,
                InputUsdPerMillion = saved.GoogleInputUsdPerMillion,
                TextOutputUsdPerMillion = saved.GoogleTextOutputUsdPerMillion,
                ImageOutputUsdPerMillion = saved.GoogleImageOutputUsdPerMillion,
                Image1KTokens = server.Google.Image1KTokens,
                Image2KTokens = server.Google.Image2KTokens,
                ReferenceTokens = server.Google.ReferenceTokens,
                ThinkingTokens = server.Google.ThinkingTokens,
                MaxReferences = server.Google.MaxReferences,
                ForNewBooks = saved.GoogleForNewBooks,
            },
        };
    }

    private async Task<AiServiceSettings?> LoadAsync(CancellationToken cancellationToken)
    {
        var text = await settings.GetAsync(Key, "", cancellationToken);
        if (text.Length == 0)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<AiServiceSettings>(text, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private string? Unprotect(string protectedKey)
    {
        try
        {
            return Protector.Unprotect(protectedKey);
        }
        catch (CryptographicException)
        {
            // The server's data-protection keys changed or were lost: the key must be entered again.
            return null;
        }
    }

    private static string EnsureSlash(string url) => url.EndsWith('/') ? url : url + "/";
}

/// <summary>Keeps <see cref="AiServiceCache"/> in step with the database in both the web app and the worker.</summary>
public sealed class AiServiceRefresher(IServiceScopeFactory scopes, ILogger<AiServiceRefresher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<AiServiceStore>().RefreshAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Could not read the AI service settings; keeping the last ones.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
