using System.Security.Cryptography;
using System.Text.Json;
using BookStudio.Core.Shop;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace BookStudio.Infrastructure.Shop;

/// <summary>One value of a connection, for the form in the admin portal.</summary>
public sealed record IntegrationField(string Name, string Label, bool Secret = false, bool Optional = false, string? Hint = null);

public sealed record IntegrationKind(string Key, string Name, bool HasModes, string? WebhookPath, IReadOnlyList<IntegrationField> Fields);

/// <summary>What the admin portal shows about a connection. Of a secret only its last four characters.</summary>
public sealed record IntegrationView(
    string Key, string Name, bool Enabled, bool Live, bool HasModes, bool Configured, string State, string? WebhookPath,
    DateTimeOffset? LastOkAt, DateTimeOffset? LastErrorAt, string? LastError, DateTimeOffset? LastWebhookAt,
    IReadOnlyList<IntegrationFieldView> Fields);

public sealed record IntegrationFieldView(string Name, string Label, bool Secret, bool Optional, string? Hint, string? Value, bool Saved);

/// <summary>The values of one connection, for the code that uses it.</summary>
public sealed class IntegrationValues(IntegrationKind kind, bool enabled, bool live, IReadOnlyDictionary<string, string> values)
{
    public bool Live => live;
    public string this[string name] => values.GetValueOrDefault(name) ?? "";
    public bool Configured => kind.Fields.Where(f => !f.Optional).All(f => this[f.Name].Length > 0);
    public bool Ready => enabled && Configured;

    public void EnsureReady()
    {
        if (!Ready)
        {
            throw new ShopRuleException($"{kind.Name} isn't connected yet.");
        }
    }
}

/// <summary>Keeps the connections to other companies. Secrets are encrypted with ASP.NET Core data protection, like the
/// AI key. A value that isn't saved can also come from the server's settings (<c>Shop__razorpay__KeyId</c>).</summary>
public sealed class IntegrationStore(ShopDbContext db, IDataProtectionProvider protection, IConfiguration configuration, TimeProvider clock)
{
    public const string Google = "google", Razorpay = "razorpay", Shiprocket = "shiprocket", Delhivery = "delhivery", Email = "email";

    // The companies' webhook pages refuse addresses with the courier's own name in them, so ours use plain words.
    public static readonly IReadOnlyList<IntegrationKind> Kinds =
    [
        new(Google, "Google sign-in", HasModes: false, null,
        [
            new("ClientId", "Client ID"), new("ClientSecret", "Client secret", Secret: true),
        ]),
        new(Razorpay, "Razorpay payments", HasModes: true, "/api/v1/payments/webhooks/razorpay",
        [
            new("KeyId", "Key ID", Hint: "Starts with rzp_test_ or rzp_live_"), new("KeySecret", "Key secret", Secret: true),
            new("WebhookSecret", "Webhook secret", Secret: true, Hint: "The secret you typed on Razorpay's webhook page"),
        ]),
        new(Shiprocket, "Shiprocket", HasModes: false, "/api/v1/shipping/webhooks/parcel",
        [
            new("Email", "API user's email"), new("Password", "API user's password", Secret: true),
            new("WebhookToken", "Webhook token", Secret: true, Optional: true, Hint: "The same token as on Shiprocket's webhook page (x-api-key)"),
        ]),
        new(Delhivery, "Delhivery", HasModes: true, "/api/v1/shipping/webhooks/express",
        [
            new("Token", "API token", Secret: true), new("ClientName", "Client name", Hint: "Exactly as registered with Delhivery"),
            new("WebhookToken", "Webhook token", Secret: true, Optional: true, Hint: "Ask Delhivery to send it as the x-api-key header"),
        ]),
        new(Email, "Email", HasModes: false, null,
        [
            new("Provider", "Way of sending", Hint: "gmail or smtp"), new("SenderName", "Sender name"), new("SenderEmail", "Sender email"),
            new("SmtpHost", "SMTP server", Optional: true), new("SmtpPort", "SMTP port", Optional: true, Hint: "Usually 587"),
            new("SmtpUser", "SMTP user name", Optional: true), new("SmtpPassword", "SMTP password or key", Secret: true, Optional: true),
            new("GmailRefreshToken", "Gmail permission", Secret: true, Optional: true, Hint: "Filled in by “Connect Gmail”"),
        ]),
    ];

    private IDataProtector Protector => protection.CreateProtector("BookStudio.Shop.Integrations.v1");

    public static IntegrationKind Kind(string key) => Kinds.FirstOrDefault(k => k.Key == key) ?? throw new ShopRuleException("There is no such connection.");

    public async Task<IntegrationValues> GetAsync(string key, CancellationToken cancellationToken = default)
    {
        var kind = Kind(key);
        var row = await db.Integrations.AsNoTracking().FirstOrDefaultAsync(i => i.Key == key, cancellationToken);
        return new IntegrationValues(kind, row?.Enabled ?? configuration.GetValue($"Shop:{key}:Enabled", false), row?.Live ?? configuration.GetValue($"Shop:{key}:Live", false), Values(kind, row));
    }

    public async Task<IReadOnlyList<IntegrationView>> ViewAsync(CancellationToken cancellationToken = default)
    {
        var rows = await db.Integrations.AsNoTracking().ToDictionaryAsync(i => i.Key, cancellationToken);
        return Kinds.Select(kind =>
        {
            var row = rows.GetValueOrDefault(kind.Key);
            var values = Values(kind, row);
            var all = new IntegrationValues(kind, row?.Enabled ?? configuration.GetValue($"Shop:{kind.Key}:Enabled", false), row?.Live ?? configuration.GetValue($"Shop:{kind.Key}:Live", false), values);
            var enabled = row?.Enabled ?? configuration.GetValue($"Shop:{kind.Key}:Enabled", false);

            // "Connected" only after a real answer from the company, and only while nothing went wrong since.
            var state = !all.Configured ? "Not set up" : !enabled ? "Switched off"
                : row?.LastOkAt is null && row?.LastErrorAt is null ? "Not tested"
                : row.LastErrorAt > (row.LastOkAt ?? DateTimeOffset.MinValue) ? "Problem" : "Connected";
            return new IntegrationView(kind.Key, kind.Name, enabled, all.Live, kind.HasModes, all.Configured, state, kind.WebhookPath,
                row?.LastOkAt, row?.LastErrorAt, row?.LastError, row?.LastWebhookAt,
                [.. kind.Fields.Select(f => new IntegrationFieldView(f.Name, f.Label, f.Secret, f.Optional, f.Hint, f.Secret ? Hint(values.GetValueOrDefault(f.Name)) : values.GetValueOrDefault(f.Name), values.ContainsKey(f.Name)))]);
        }).ToList();
    }

    /// <summary>Saves a connection. An empty secret keeps the saved one. Changing anything asks for a new test.</summary>
    public async Task SaveAsync(string key, bool enabled, bool live, IReadOnlyDictionary<string, string?> changes, CancellationToken cancellationToken = default)
    {
        var kind = Kind(key);
        var row = await RowAsync(key, cancellationToken);
        var plain = Read(row.SettingsJson);
        var secrets = Secrets(row);
        foreach (var field in kind.Fields)
        {
            if (!changes.TryGetValue(field.Name, out var value) || value is null || (field.Secret && value.Trim().Length == 0))
            {
                continue;
            }

            value = value.Trim();
            if (value.Length > 4000 || value.Any(char.IsControl))
            {
                throw new ShopRuleException($"{field.Label} doesn't look right.", field.Name);
            }

            (field.Secret ? secrets : plain)[field.Name] = value;
        }

        if (key == Razorpay && plain.GetValueOrDefault("KeyId") is { Length: > 0 } keyId && keyId.StartsWith("rzp_live_", StringComparison.Ordinal) != live)
        {
            throw new ShopRuleException(live ? "This is a test key. Switch to test mode, or paste the live key." : "This is a live key. Switch to live mode, or paste the test key.", "KeyId");
        }

        (row.Enabled, row.Live) = (enabled, live);
        row.SettingsJson = JsonSerializer.Serialize(plain);
        row.ProtectedSecrets = Protector.Protect(JsonSerializer.Serialize(secrets));
        (row.LastOkAt, row.LastErrorAt, row.LastError, row.UpdatedAt) = (null, null, null, clock.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Notes how a real call to the company went. Used by tests of the connection and by normal work.</summary>
    public async Task NoteAsync(string key, string? error, CancellationToken cancellationToken = default)
    {
        await EnsureRowAsync(key, cancellationToken);
        var now = clock.GetUtcNow();
        var words = error is null ? null : ShopDb.Short(error);
        await db.Integrations.Where(i => i.Key == key).ExecuteUpdateAsync(s => s
            .SetProperty(i => i.LastOkAt, i => error == null ? now : i.LastOkAt)
            .SetProperty(i => i.LastErrorAt, i => error == null ? i.LastErrorAt : now)
            .SetProperty(i => i.LastError, i => error == null ? null : words), cancellationToken);
    }

    public async Task NoteWebhookAsync(string key, CancellationToken cancellationToken = default)
    {
        await EnsureRowAsync(key, cancellationToken);
        var now = clock.GetUtcNow();
        await db.Integrations.Where(i => i.Key == key).ExecuteUpdateAsync(s => s.SetProperty(i => i.LastWebhookAt, now), cancellationToken);
    }

    // A row made only to note something must keep what the server's own settings say.
    private Task EnsureRowAsync(string key, CancellationToken cancellationToken)
    {
        var (enabled, live, now) = (configuration.GetValue($"Shop:{key}:Enabled", false), configuration.GetValue($"Shop:{key}:Live", false), clock.GetUtcNow());
        return db.Database.ExecuteSqlAsync($"INSERT INTO shop.\"Integrations\" (\"Key\", \"Enabled\", \"Live\", \"SettingsJson\", \"UpdatedAt\") VALUES ({key}, {enabled}, {live}, '{{}}', {now}) ON CONFLICT DO NOTHING", cancellationToken);
    }

    private async Task<Integration> RowAsync(string key, CancellationToken cancellationToken)
    {
        await EnsureRowAsync(key, cancellationToken);
        var row = await db.Integrations.FirstAsync(i => i.Key == key, cancellationToken);
        await db.Entry(row).ReloadAsync(cancellationToken);
        return row;
    }

    private Dictionary<string, string> Values(IntegrationKind kind, Integration? row)
    {
        var saved = row is null ? [] : Read(row.SettingsJson).Concat(Secrets(row)).ToDictionary(p => p.Key, p => p.Value);
        foreach (var field in kind.Fields.Where(f => !saved.ContainsKey(f.Name)))
        {
            if (configuration[$"Shop:{kind.Key}:{field.Name}"] is { Length: > 0 } value)
            {
                saved[field.Name] = value;
            }
        }

        return saved;
    }

    private Dictionary<string, string> Secrets(Integration row)
    {
        try
        {
            return row.ProtectedSecrets is { Length: > 0 } text ? Read(Protector.Unprotect(text)) : [];
        }
        catch (CryptographicException)
        {
            return []; // The server's keys were lost: the owner types the secrets again.
        }
    }

    private static Dictionary<string, string> Read(string json) => JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? [];

    private static string? Hint(string? secret) => secret is null ? null : secret.Length > 11 ? $"••••{secret[^4..]}" : "••••";
}

/// <summary>Another company answered with a problem, or not at all.</summary>
public sealed class IntegrationException(string message, bool passing, Exception? inner = null) : Exception(message, inner)
{
    /// <summary>True when trying again later may help (no answer, too busy, their server failed).</summary>
    public bool Passing => passing;
}

/// <summary>Sends requests to other companies and turns every failure into an <see cref="IntegrationException"/> with
/// words that hold no secret.</summary>
public static class IntegrationHttp
{
    public static async Task<JsonElement> JsonAsync(this HttpClient http, HttpRequestMessage request, string company, CancellationToken cancellationToken = default)
    {
        using (request)
        {
            try
            {
                using var response = await http.SendAsync(request, cancellationToken);
                var text = await response.Content.ReadAsStringAsync(cancellationToken);
                var json = Parse(text);
                if (!response.IsSuccessStatusCode)
                {
                    var status = (int)response.StatusCode;
                    throw new IntegrationException($"{company} answered {status}: {Words(json)}", passing: status is 408 or 429 or >= 500);
                }

                return json ?? throw new IntegrationException($"{company} sent an answer the shop can't read.", passing: true);
            }
            catch (HttpRequestException ex)
            {
                throw new IntegrationException($"{company} can't be reached right now.", passing: true, ex);
            }
            catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                throw new IntegrationException($"{company} took too long to answer.", passing: true, ex);
            }
        }
    }

    private static JsonElement? Parse(string text)
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Words(JsonElement? json)
    {
        if (json is not { ValueKind: JsonValueKind.Object } o)
        {
            return "no reason given";
        }

        foreach (var name in new[] { "error_description", "message", "error", "description", "detail", "rmk" })
        {
            if (o.TryGetProperty(name, out var value))
            {
                if (value.ValueKind == JsonValueKind.Object) return Words(value);
                if (value.ValueKind == JsonValueKind.String) return ShopDb.Short(value.GetString(), 250);
            }
        }

        return "no reason given";
    }

    /// <summary>Follows names down into an answer; an empty element when one is missing.</summary>
    public static JsonElement At(this JsonElement json, params string[] path)
    {
        foreach (var name in path)
        {
            if (json.ValueKind == JsonValueKind.Array && int.TryParse(name, out var index))
            {
                if (index >= json.GetArrayLength()) return default;
                json = json[index];
            }
            else if (json.ValueKind != JsonValueKind.Object || !json.TryGetProperty(name, out json))
            {
                return default;
            }
        }

        return json;
    }

    public static string? Text(this JsonElement json) => json.ValueKind switch
    {
        JsonValueKind.String => json.GetString(),
        JsonValueKind.Number => json.GetRawText(),
        _ => null,
    };

    public static decimal? Number(this JsonElement json) =>
        decimal.TryParse(json.Text(), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : null;
}
