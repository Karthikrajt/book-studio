using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using BookStudio.Infrastructure.Identity;
using BookStudio.Infrastructure.Settings;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BookStudio.Infrastructure.Publishing;

/// <summary>Gumroad settings ("Gumroad" section).</summary>
public sealed class GumroadOptions
{
    public string BaseUrl { get; set; } = "https://api.gumroad.com/v2/";
}

/// <summary>What is saved about Gumroad (setting <see cref="GumroadConnection.Key"/>). The access token is encrypted
/// with ASP.NET Core data protection, like the Etsy secret, and is never shown again.</summary>
public sealed record GumroadSettings
{
    public string? ProtectedToken { get; set; }
    public string? TokenHint { get; set; }
    public string? AccountName { get; set; }
    public string? SavedBy { get; set; }
    public DateTimeOffset? SavedAt { get; set; }

    /// <summary>The last test upload made with this token.</summary>
    public GumroadTestReport? LastTest { get; set; }
    public DateTimeOffset? LastSalesImportAt { get; set; }
    public string? LastSalesImportNote { get; set; }
}

/// <summary>What Settings shows about Gumroad. The token is not included.</summary>
public sealed record GumroadView(bool Connected, string? AccountName, string? TokenHint, DateTimeOffset? SavedAt, bool Unreadable, GumroadTestReport? LastTest, DateTimeOffset? LastSalesImportAt, string? LastSalesImportNote);

/// <summary>Keeps the owner's Gumroad access token and makes the authorised calls. The owner makes the token once in
/// Gumroad and pastes it in Settings; there is no sign-in page to come back from. Only the admin can change it.</summary>
public sealed class GumroadConnection(
    HttpClient http,
    AppSettings settings,
    IDataProtectionProvider protection,
    Admins admins,
    IOptions<GumroadOptions> options,
    TimeProvider clock,
    ILogger<GumroadConnection> logger)
{
    public const string Key = "Gumroad:Connection";
    private const string Purpose = "BookStudio.Gumroad.v1";
    public const string OnlyOwner = "Only the owner's account (the first one made) can change the Gumroad connection.";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private IDataProtector Protector => protection.CreateProtector(Purpose);

    public async Task<GumroadView> GetAsync(CancellationToken cancellationToken = default)
    {
        var saved = await LoadAsync(cancellationToken);
        var readable = saved.ProtectedToken is { } p && Unprotect(p) is not null;
        return new GumroadView(readable, saved.AccountName, saved.TokenHint, saved.SavedAt, Unreadable: saved.ProtectedToken is not null && !readable, saved.LastTest, saved.LastSalesImportAt, saved.LastSalesImportNote);
    }

    /// <summary>Asks Gumroad whose token it is and saves it only when Gumroad accepts it. Returns a problem in plain
    /// words, or null when saved.</summary>
    public async Task<string?> SaveTokenAsync(string token, string userId, string by, CancellationToken cancellationToken = default)
    {
        if (!await admins.IsAdminAsync(userId, cancellationToken))
        {
            return OnlyOwner;
        }

        token = token.Trim();
        if (token.Length is < 20 or > 300 || !token.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.'))
        {
            return "That doesn't look like a Gumroad access token. Copy all of it, with no spaces.";
        }

        string name;
        try
        {
            using var request = Request(HttpMethod.Get, "user", token);
            var user = (await SendAsync(request, cancellationToken))["user"];
            name = user?["name"]?.ToString() is { Length: > 0 } n ? n : "your Gumroad account";
        }
        catch (Exception ex) when (IsStoreProblem(ex))
        {
            logger.LogWarning("Gumroad didn't accept a token: {Reason}", ex.Message);
            return $"Nothing was saved. {Plain(ex)}";
        }

        await SaveAsync(new GumroadSettings
        {
            ProtectedToken = Protector.Protect(token),
            TokenHint = token[^4..],
            AccountName = name.Length > 100 ? name[..100] : name,
            SavedBy = by,
            SavedAt = clock.GetUtcNow(),
        }, cancellationToken);
        logger.LogInformation("Gumroad connected by {By}", by);
        return null;
    }

    /// <summary>Forgets the token. The owner can also delete it in Gumroad.</summary>
    public async Task<string?> DisconnectAsync(string userId, string by, CancellationToken cancellationToken = default)
    {
        if (!await admins.IsAdminAsync(userId, cancellationToken))
        {
            return OnlyOwner;
        }

        await SaveAsync(new GumroadSettings(), cancellationToken);
        logger.LogInformation("Gumroad disconnected by {By}", by);
        return null;
    }

    /// <summary>The saved token, or null when Gumroad isn't connected.</summary>
    public async Task<string?> TokenAsync(CancellationToken cancellationToken = default) =>
        (await LoadAsync(cancellationToken)).ProtectedToken is { } p ? Unprotect(p) : null;

    public async Task SaveTestAsync(GumroadTestReport report, CancellationToken cancellationToken = default) =>
        await SaveAsync(await LoadAsync(cancellationToken) with { LastTest = report }, cancellationToken);

    /// <summary>Notes when sales were last imported, for Settings.</summary>
    public async Task NoteSalesImportAsync(string note, CancellationToken cancellationToken = default) =>
        await SaveAsync(await LoadAsync(cancellationToken) with { LastSalesImportAt = clock.GetUtcNow(), LastSalesImportNote = note }, cancellationToken);

    /// <summary>An authorised request to Gumroad (path relative to the base address).</summary>
    public HttpRequestMessage Request(HttpMethod method, string path, string token)
    {
        var request = new HttpRequestMessage(method, new Uri(new Uri(options.Value.BaseUrl), path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    /// <summary>Sends a request and returns Gumroad's answer. Gumroad often answers 200 with "success": false, which
    /// counts as a failure here.</summary>
    public async Task<JsonObject> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken = default)
    {
        using var response = await http.SendAsync(request, cancellationToken);
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        JsonObject? answer = null;
        try
        {
            answer = JsonNode.Parse(text) as JsonObject;
        }
        catch (JsonException)
        {
            // Handled below: an answer that isn't JSON is a problem whatever its status.
        }

        if (!response.IsSuccessStatusCode || answer is null || (answer["success"] is JsonValue ok && ok.TryGetValue<bool>(out var success) && !success))
        {
            var said = answer?["message"]?.ToString() ?? answer?["error"]?.ToString() ?? "";
            var status = response.IsSuccessStatusCode && answer is null ? "something the app can't read" : ((int)response.StatusCode).ToString(System.Globalization.CultureInfo.InvariantCulture);
            throw new HttpRequestException(said.Length == 0 ? $"Gumroad answered {status}." : $"Gumroad said: {Short(said)}.", null, response.StatusCode);
        }

        return answer;
    }

    /// <summary>Sends bytes to an upload address Gumroad gave. The token is not sent there. Returns the receipt (ETag),
    /// which can be null.</summary>
    public async Task<string?> PutBytesAsync(string address, byte[] bytes, IReadOnlyDictionary<string, string> headers, CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException("Gumroad gave an upload address the app can't use.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Put, uri) { Content = new ByteArrayContent(bytes) };
        foreach (var (name, value) in headers)
        {
            if (!request.Content.Headers.TryAddWithoutValidation(name, value))
            {
                request.Headers.TryAddWithoutValidation(name, value);
            }
        }

        using var response = await http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            // The address is a temporary key, so it is never put in a message.
            throw new HttpRequestException($"Gumroad's file storage answered {(int)response.StatusCode}.", null, response.StatusCode);
        }

        return response.Headers.TryGetValues("ETag", out var tags) ? tags.FirstOrDefault() : null;
    }

    public static bool IsStoreProblem(Exception ex) => ex is HttpRequestException or InvalidOperationException or TaskCanceledException;

    /// <summary>A store problem in words for the owner.</summary>
    public static string Plain(Exception ex) => ex switch
    {
        HttpRequestException { StatusCode: HttpStatusCode.Unauthorized } => "Gumroad doesn't accept this token. Make a new one with Full access and paste it again.",
        HttpRequestException { StatusCode: HttpStatusCode.Forbidden } => "This token isn't allowed to do that. Make a new one with Full access and paste it again.",
        HttpRequestException { StatusCode: null } => "Gumroad can't be reached right now. Try again in a few minutes.",
        TaskCanceledException => "Gumroad took too long to answer. Try again in a few minutes.",
        _ => ex.Message,
    };

    private static string Short(string text)
    {
        text = text.ReplaceLineEndings(" ").Trim().TrimEnd('.');
        return text.Length > 200 ? text[..200] + "…" : text;
    }

    private async Task<GumroadSettings> LoadAsync(CancellationToken cancellationToken)
    {
        try
        {
            return JsonSerializer.Deserialize<GumroadSettings>(await settings.GetAsync(Key, "{}", cancellationToken), Json) ?? new();
        }
        catch (JsonException)
        {
            return new();
        }
    }

    private async Task SaveAsync(GumroadSettings value, CancellationToken cancellationToken)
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
}
