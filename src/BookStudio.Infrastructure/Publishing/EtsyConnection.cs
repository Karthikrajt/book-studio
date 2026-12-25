using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using BookStudio.Infrastructure.Identity;
using BookStudio.Infrastructure.Settings;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BookStudio.Infrastructure.Publishing;

/// <summary>What is saved about the Etsy shop connection (setting <see cref="EtsyConnection.Key"/>). The shared
/// secret and the refresh token are encrypted with ASP.NET Core data protection, like the AI key, and are never
/// shown again.</summary>
public sealed record EtsyConnectionSettings
{
    /// <summary>The app's keystring from etsy.com/developers (Etsy calls it the API key). Not a secret on its own.</summary>
    public string? KeyString { get; set; }
    public string? ProtectedSecret { get; set; }
    public string? SecretHint { get; set; }
    public string? KeysSavedBy { get; set; }
    public DateTimeOffset? KeysSavedAt { get; set; }

    public string? ProtectedRefreshToken { get; set; }
    public string? ShopId { get; set; }
    public string? ShopName { get; set; }
    public string? ConnectedBy { get; set; }
    public DateTimeOffset? ConnectedAt { get; set; }

    /// <summary>The sign-in in progress: the state sent to Etsy and the PKCE verifier (encrypted), valid 15 minutes.</summary>
    public string? PendingState { get; set; }
    public string? ProtectedVerifier { get; set; }
    public DateTimeOffset? PendingAt { get; set; }

    public DateTimeOffset? LastSalesImportAt { get; set; }
    public string? LastSalesImportNote { get; set; }

    /// <summary>Why the last Connect didn't work, shown in Settings after Etsy sends the owner back.</summary>
    public string? LastProblem { get; set; }
}

/// <summary>What Settings shows about Etsy. No secret is included.</summary>
public sealed record EtsyConnectionView(
    string? KeyString,
    string? SecretHint,
    bool HasKeys,
    bool Connected,
    string? ShopId,
    string? ShopName,
    string? ConnectedBy,
    DateTimeOffset? ConnectedAt,
    bool Unreadable,
    bool FromServerFile,
    DateTimeOffset? LastSalesImportAt,
    string? LastSalesImportNote,
    string? LastProblem);

/// <summary>The keys and tokens to call Etsy with.</summary>
public sealed record EtsyCredentials(string KeyString, string Secret, string RefreshToken, string ShopId)
{
    /// <summary>Etsy's x-api-key header: "keystring:shared secret".</summary>
    public string ApiKeyHeader => $"{KeyString}:{Secret}";
}

/// <summary>Connects the owner's Etsy shop with OAuth 2.0 (PKCE) and makes the authorised calls. The owner pastes
/// the app's keystring and shared secret in Settings, presses Connect, signs in at Etsy and comes back to
/// /etsy/callback. Only the admin (the first account) can change it. Before anything is saved in Settings, the
/// server's "Etsy" section (environment variables) is used.</summary>
public sealed class EtsyConnection(
    HttpClient http,
    AppSettings settings,
    IDataProtectionProvider protection,
    Admins admins,
    IOptions<EtsyOptions> options,
    TimeProvider clock,
    ILogger<EtsyConnection> logger)
{
    public const string Key = "Etsy:Connection";

    /// <summary>Drafts (listings_r, listings_w), the shop's name (shops_r) and sales (transactions_r).</summary>
    public const string Scopes = "listings_r listings_w shops_r transactions_r";
    public const string CallbackPath = "/etsy/callback";
    private const string Purpose = "BookStudio.Etsy.v1";
    private const string OnlyOwner = "Only the owner's account (the first one made) can change the Etsy connection.";
    private static readonly TimeSpan PendingLifetime = TimeSpan.FromMinutes(15);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private IDataProtector Protector => protection.CreateProtector(Purpose);

    public async Task<EtsyConnectionView> GetAsync(CancellationToken cancellationToken = default)
    {
        var saved = await LoadAsync(cancellationToken) ?? new EtsyConnectionSettings();
        var unreadable = (saved.ProtectedSecret is { } s && Unprotect(s) is null) || (saved.ProtectedRefreshToken is { } r && Unprotect(r) is null);
        var credentials = await CredentialsAsync(cancellationToken);
        var fromServer = saved.KeyString is null && ServerKeys() is not null;
        return new EtsyConnectionView(
            saved.KeyString ?? ServerKeys()?.KeyString,
            saved.SecretHint ?? (fromServer ? "server file" : null),
            HasKeys: KeysOf(saved) is not null || fromServer,
            Connected: credentials is not null,
            credentials?.ShopId,
            saved.ShopName,
            saved.ConnectedBy,
            saved.ConnectedAt,
            unreadable,
            fromServer,
            saved.LastSalesImportAt,
            saved.LastSalesImportNote,
            saved.LastProblem);
    }

    /// <summary>Saves the app's keystring and shared secret. A new keystring forgets the old shop connection,
    /// because its tokens belong to the old app. Returns a problem in plain words, or null when saved.</summary>
    public async Task<string?> SaveKeysAsync(string keyString, string? secret, string userId, string by, CancellationToken cancellationToken = default)
    {
        if (!await admins.IsAdminAsync(userId, cancellationToken))
        {
            return OnlyOwner;
        }

        keyString = keyString.Trim();
        secret = secret?.Trim();
        if (keyString.Length is < 8 or > 100 || !keyString.All(char.IsAsciiLetterOrDigit))
        {
            return "That doesn't look like an Etsy keystring. Copy it from Your apps on etsy.com/developers (letters and digits only).";
        }

        var saved = await LoadAsync(cancellationToken) ?? new EtsyConnectionSettings();
        var changedApp = saved.KeyString is not null && saved.KeyString != keyString;
        if (string.IsNullOrEmpty(secret) && (saved.ProtectedSecret is null || changedApp))
        {
            return "Paste the shared secret too.";
        }

        if (!string.IsNullOrEmpty(secret) && (secret.Length is < 4 or > 100 || secret.Any(char.IsWhiteSpace) || secret.Contains(':')))
        {
            return "That doesn't look like an Etsy shared secret. Paste it with no spaces.";
        }

        var next = saved with { KeyString = keyString, KeysSavedBy = by, KeysSavedAt = clock.GetUtcNow() };
        if (!string.IsNullOrEmpty(secret))
        {
            next = next with { ProtectedSecret = Protector.Protect(secret), SecretHint = secret[^Math.Min(4, secret.Length)..] };
        }

        if (changedApp)
        {
            next = Forget(next);
        }

        await SaveAsync(next, cancellationToken);
        logger.LogInformation("Etsy app keys changed by {By}", by);
        return null;
    }

    /// <summary>Starts the sign-in: remembers a fresh state and PKCE verifier and returns Etsy's sign-in address.</summary>
    public async Task<(string? Url, string? Problem)> BeginAsync(string userId, string redirectUri, CancellationToken cancellationToken = default)
    {
        if (!await admins.IsAdminAsync(userId, cancellationToken))
        {
            return (null, OnlyOwner);
        }

        var saved = await LoadAsync(cancellationToken) ?? new EtsyConnectionSettings();
        var keys = KeysOf(saved) ?? ServerKeys();
        if (keys is null)
        {
            return (null, "Save the Etsy keystring and shared secret first.");
        }

        var state = Base64Url(RandomNumberGenerator.GetBytes(24));
        var verifier = Base64Url(RandomNumberGenerator.GetBytes(48));
        var challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        await SaveAsync(saved with { PendingState = state, ProtectedVerifier = Protector.Protect(verifier), PendingAt = clock.GetUtcNow() }, cancellationToken);

        var query = new Dictionary<string, string>
        {
            ["response_type"] = "code",
            ["client_id"] = keys.Value.KeyString,
            ["redirect_uri"] = redirectUri,
            ["scope"] = Scopes,
            ["state"] = state,
            ["code_challenge"] = challenge,
            ["code_challenge_method"] = "S256",
        };
        var url = options.Value.ConnectUrl + "?" + string.Join('&', query.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value)}"));
        return (url, null);
    }

    /// <summary>Etsy sent the owner back with a code: swaps it for tokens, finds the shop and saves both.
    /// Returns a problem in plain words, or null when connected.</summary>
    public async Task<string?> CompleteAsync(string userId, string by, string? code, string? state, string? error, string redirectUri, CancellationToken cancellationToken = default)
    {
        var problem = await ConnectAsync(userId, by, code, state, error, redirectUri, cancellationToken);
        var saved = await LoadAsync(cancellationToken) ?? new EtsyConnectionSettings();
        await SaveAsync(saved with { LastProblem = problem }, cancellationToken);
        return problem;
    }

    private async Task<string?> ConnectAsync(string userId, string by, string? code, string? state, string? error, string redirectUri, CancellationToken cancellationToken)
    {
        if (!await admins.IsAdminAsync(userId, cancellationToken))
        {
            return OnlyOwner;
        }

        var saved = await LoadAsync(cancellationToken) ?? new EtsyConnectionSettings();
        var pending = saved.PendingState;
        var verifier = saved.ProtectedVerifier is { } v ? Unprotect(v) : null;
        var fresh = saved.PendingAt is { } at && clock.GetUtcNow() - at < PendingLifetime;
        // The state is single use, whatever happens next.
        await SaveAsync(saved with { PendingState = null, ProtectedVerifier = null, PendingAt = null }, cancellationToken);

        if (!string.IsNullOrEmpty(error))
        {
            return error == "access_denied" ? "Etsy access wasn't allowed, so the shop isn't connected." : $"Etsy said: {Short(error)}.";
        }

        if (pending is null || verifier is null || !fresh || string.IsNullOrEmpty(state)
            || !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(state), Encoding.ASCII.GetBytes(pending)))
        {
            return "That Etsy sign-in is old or didn't start here. Press Connect Etsy shop again.";
        }

        if (string.IsNullOrEmpty(code) || code.Length > 2000)
        {
            return "Etsy sent no code back. Press Connect Etsy shop again.";
        }

        var keys = KeysOf(saved) ?? ServerKeys();
        if (keys is null)
        {
            return "Save the Etsy keystring and shared secret first.";
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, options.Value.TokenUrl)
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "authorization_code",
                    ["client_id"] = keys.Value.KeyString,
                    ["redirect_uri"] = redirectUri,
                    ["code"] = code,
                    ["code_verifier"] = verifier,
                }),
            };
            var tokens = await SendAsync(request, cancellationToken);
            var access = tokens["access_token"]?.GetValue<string>() ?? throw new InvalidOperationException("Etsy returned no access token.");
            var refresh = tokens["refresh_token"]?.GetValue<string>() ?? throw new InvalidOperationException("Etsy returned no refresh token.");

            // The access token starts with the Etsy user's id, then a dot.
            var userIdPart = access.Split('.')[0];
            using var shops = Request(HttpMethod.Get, $"application/users/{Uri.EscapeDataString(userIdPart)}/shops", access, keys.Value.KeyString + ":" + keys.Value.Secret);
            var shop = await SendAsync(shops, cancellationToken);
            // The endpoint answers with the shop itself; some answers wrap it in "results".
            var first = shop["results"] is JsonArray list ? list.FirstOrDefault() : shop;
            var shopId = first?["shop_id"]?.ToString();
            if (string.IsNullOrEmpty(shopId))
            {
                return "This Etsy account has no shop yet. Open a shop on Etsy, then connect again.";
            }

            var latest = await LoadAsync(cancellationToken) ?? saved;
            await SaveAsync(latest with
            {
                ProtectedRefreshToken = Protector.Protect(refresh),
                ShopId = shopId,
                ShopName = first?["shop_name"]?.ToString(),
                ConnectedBy = by,
                ConnectedAt = clock.GetUtcNow(),
            }, cancellationToken);
            logger.LogInformation("Etsy shop {ShopId} connected by {By}", shopId, by);
            return null;
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException or TaskCanceledException or JsonException)
        {
            logger.LogWarning("Connecting Etsy failed: {Reason}", ex.Message);
            return $"Etsy didn't connect: {Short(ex.Message)}";
        }
    }

    /// <summary>Forgets the shop's tokens (the keys stay). Etsy access can also be removed on Etsy's side.</summary>
    public async Task<string?> DisconnectAsync(string userId, string by, CancellationToken cancellationToken = default)
    {
        if (!await admins.IsAdminAsync(userId, cancellationToken))
        {
            return OnlyOwner;
        }

        var saved = await LoadAsync(cancellationToken) ?? new EtsyConnectionSettings();
        await SaveAsync(Forget(saved), cancellationToken);
        logger.LogInformation("Etsy shop disconnected by {By}", by);
        return null;
    }

    /// <summary>The keys and tokens to use, or null when the shop isn't connected.</summary>
    public async Task<EtsyCredentials?> CredentialsAsync(CancellationToken cancellationToken = default)
    {
        var saved = await LoadAsync(cancellationToken);
        var keys = (saved is null ? null : KeysOf(saved)) ?? (saved?.KeyString is null ? ServerKeys() : null);
        if (keys is null)
        {
            return null;
        }

        var o = options.Value;
        var refresh = saved?.ProtectedRefreshToken is { } p ? Unprotect(p) : null;
        var shopId = saved?.ShopId;
        if (refresh is null && saved?.ConnectedAt is null && o.RefreshToken.Length > 0 && o.ShopId.Length > 0)
        {
            refresh = o.RefreshToken;
            shopId = o.ShopId;
        }

        return refresh is null || string.IsNullOrEmpty(shopId) ? null : new EtsyCredentials(keys.Value.KeyString, keys.Value.Secret, refresh, shopId);
    }

    /// <summary>A fresh access token. Etsy access tokens last an hour; refresh tokens about 90 days and change on
    /// each use, so the newest is saved (encrypted) straight away.</summary>
    public async Task<string> AccessTokenAsync(EtsyCredentials credentials, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, options.Value.TokenUrl)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token",
                ["client_id"] = credentials.KeyString,
                ["refresh_token"] = credentials.RefreshToken,
            }),
        };
        var answer = await SendAsync(request, cancellationToken);
        var access = answer["access_token"]?.GetValue<string>() ?? throw new InvalidOperationException("Etsy returned no access token.");
        if (answer["refresh_token"]?.GetValue<string>() is { Length: > 0 } newRefresh && newRefresh != credentials.RefreshToken)
        {
            var saved = await LoadAsync(cancellationToken) ?? new EtsyConnectionSettings();
            await SaveAsync(saved with { ProtectedRefreshToken = Protector.Protect(newRefresh), ShopId = credentials.ShopId }, cancellationToken);
        }

        return access;
    }

    /// <summary>An authorised request to the Etsy Open API v3 (path relative to the base address).</summary>
    public HttpRequestMessage Request(HttpMethod method, string path, string accessToken, string apiKeyHeader)
    {
        var request = new HttpRequestMessage(method, new Uri(new Uri(options.Value.BaseUrl), path));
        request.Headers.Add("x-api-key", apiKeyHeader);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        return request;
    }

    public async Task<JsonNode> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken = default)
    {
        using var response = await http.SendAsync(request, cancellationToken);
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Etsy answered {(int)response.StatusCode}: {Short(text)}", null, response.StatusCode);
        }

        return JsonNode.Parse(text) ?? new JsonObject();
    }

    /// <summary>Notes when sales were last imported, for Settings.</summary>
    public async Task NoteSalesImportAsync(string note, CancellationToken cancellationToken = default)
    {
        var saved = await LoadAsync(cancellationToken) ?? new EtsyConnectionSettings();
        await SaveAsync(saved with { LastSalesImportAt = clock.GetUtcNow(), LastSalesImportNote = note }, cancellationToken);
    }

    private static EtsyConnectionSettings Forget(EtsyConnectionSettings s) =>
        s with { ProtectedRefreshToken = null, ShopId = null, ShopName = null, ConnectedAt = null, ConnectedBy = null, PendingState = null, ProtectedVerifier = null, PendingAt = null };

    private (string KeyString, string Secret)? KeysOf(EtsyConnectionSettings s) =>
        s.KeyString is { Length: > 0 } k && s.ProtectedSecret is { } p && Unprotect(p) is { } secret ? (k, secret) : null;

    /// <summary>The server file's Etsy__ApiKey, "keystring:secret".</summary>
    private (string KeyString, string Secret)? ServerKeys()
    {
        var parts = options.Value.ApiKey.Split(':', 2);
        return parts.Length == 2 && parts[0].Length > 0 && parts[1].Length > 0 ? (parts[0], parts[1]) : null;
    }

    private async Task<EtsyConnectionSettings?> LoadAsync(CancellationToken cancellationToken)
    {
        var text = await settings.GetAsync(Key, "", cancellationToken);
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<EtsyConnectionSettings>(text, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task SaveAsync(EtsyConnectionSettings value, CancellationToken cancellationToken)
    {
        await settings.SetAsync(Key, JsonSerializer.Serialize(value, Json), cancellationToken);
        await settings.SaveAsync(cancellationToken);
    }

    private string? Unprotect(string value)
    {
        try
        {
            return Protector.Unprotect(value);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string Short(string text) => text.Length > 300 ? text[..300] : text;
}
