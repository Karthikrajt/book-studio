using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using BookStudio.Core.Common;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Shop;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BookStudio.Infrastructure.Push;

/// <summary>What the phone shows. Tag: a later message with the same tag takes the place of the earlier one.</summary>
public sealed record PushMessage(string Title, string Body, string Url, string Tag);

public enum PushResult
{
    Sent,

    /// <summary>The app was removed or notifications were switched off in the browser.</summary>
    Gone,
    Failed,
}

/// <summary>Sends notifications to phones and computers, and keeps the list of devices that want them.</summary>
public sealed partial class PushSender(BookStudioDbContext db, ShopSettingsStore shop, IDataProtectionProvider protection, IHttpClientFactory clients, TimeProvider clock, ILogger<PushSender> logger)
{
    public const string Client = "push";
    private const string KeySetting = "Push:Key";
    private const int MaxDevices = 10;
    private string? savedKey;

    private IDataProtector Protector => protection.CreateProtector("BookStudio.Push.v1");

    /// <summary>The public half of the server's own key. A browser accepts only messages signed with the other half.</summary>
    public async Task<string> PublicKeyAsync(CancellationToken cancellationToken = default)
    {
        using var key = await KeyAsync(cancellationToken);
        return WebPush.PublicKey(key);
    }

    /// <summary>Remembers a device. False when the browser sent something that isn't a push address.</summary>
    public async Task<bool> AddAsync(DbContext list, string userId, string? endpoint, string? publicKey, string? authSecret, CancellationToken cancellationToken = default)
    {
        if (endpoint is not { Length: <= 1000 } || !WebPush.IsPushService(endpoint) || !WebPush.AreKeys(publicKey, authSecret))
        {
            return false;
        }

        // One browser belongs to whoever switched it on last.
        await list.Set<PushDevice>().Where(d => d.Endpoint == endpoint).ExecuteDeleteAsync(cancellationToken);
        list.Set<PushDevice>().Add(new PushDevice { UserId = userId, Endpoint = endpoint, PublicKey = publicKey!, AuthSecret = authSecret!, CreatedAt = clock.GetUtcNow() });
        await list.SaveChangesAsync(cancellationToken);
        var old = await list.Set<PushDevice>().Where(d => d.UserId == userId).OrderByDescending(d => d.CreatedAt).Skip(MaxDevices).Select(d => d.Id).ToListAsync(cancellationToken);
        await list.Set<PushDevice>().Where(d => old.Contains(d.Id)).ExecuteDeleteAsync(cancellationToken);
        return true;
    }

    /// <summary>Forgets one device of this person, or all of them when no address is given.</summary>
    public static Task RemoveAsync(DbContext list, string userId, string? endpoint, CancellationToken cancellationToken = default) =>
        list.Set<PushDevice>().Where(d => d.UserId == userId && (endpoint == null || d.Endpoint == endpoint)).ExecuteDeleteAsync(cancellationToken);

    /// <summary>Sends to every device and forgets those that are gone. One device's trouble never stops the others.</summary>
    public async Task SendAsync(DbContext list, IReadOnlyList<PushDevice> devices, PushMessage message, CancellationToken cancellationToken = default)
    {
        foreach (var device in devices)
        {
            await SendAsync(list, device, message, cancellationToken);
        }
    }

    public async Task<PushResult> SendAsync(DbContext list, PushDevice device, PushMessage message, CancellationToken cancellationToken = default)
    {
        var result = await TrySendAsync(device, message, cancellationToken);
        if (result == PushResult.Gone)
        {
            await list.Set<PushDevice>().Where(d => d.Id == device.Id).ExecuteDeleteAsync(cancellationToken);
        }

        return result;
    }

    private async Task<PushResult> TrySendAsync(PushDevice device, PushMessage message, CancellationToken cancellationToken)
    {
        if (!WebPush.IsPushService(device.Endpoint))
        {
            return PushResult.Gone;
        }

        var endpoint = new Uri(device.Endpoint);
        var text = JsonSerializer.Serialize(new { title = Cut(message.Title, 80), body = Cut(message.Body, 400), url = message.Url, tag = message.Tag });
        using var key = await KeyAsync(cancellationToken);
        for (var attempt = 1; ; attempt++)
        {
            string problem;
            var again = true;
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = new ByteArrayContent(WebPush.Encrypt(text, device.PublicKey, device.AuthSecret)) };
                request.Content.Headers.ContentEncoding.Add("aes128gcm");
                request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
                request.Headers.TryAddWithoutValidation("Authorization", WebPush.Pass(key, endpoint, await ContactAsync(cancellationToken), clock.GetUtcNow()));
                request.Headers.Add("TTL", "86400"); // A phone that is off gets it within a day.
                request.Headers.Add("Urgency", "high");
                using var answer = await clients.CreateClient(Client).SendAsync(request, cancellationToken);
                if (answer.IsSuccessStatusCode)
                {
                    return PushResult.Sent;
                }

                if (answer.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
                {
                    return PushResult.Gone;
                }

                problem = $"answer {(int)answer.StatusCode}";
                again = (int)answer.StatusCode is >= 500 or 429;
            }
            catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
            {
                problem = ex.GetType().Name;
            }

            if (!again || attempt >= 3)
            {
                NotSent(endpoint.Host, problem); // The address itself is as good as a key, so only the company is logged.
                return PushResult.Failed;
            }

            await Task.Delay(TimeSpan.FromSeconds(attempt), cancellationToken);
        }
    }

    /// <summary>Whom the push company may ask about these messages: the site itself. No person's address is given away.</summary>
    private async Task<string> ContactAsync(CancellationToken cancellationToken) =>
        (await shop.GetAsync(cancellationToken)).SiteUrl is { } site && site.StartsWith("https://", StringComparison.Ordinal) ? site : "https://bookstudio.invalid";

    /// <summary>Made once by the app itself and kept encrypted. A key that can't be read any more is replaced; every device
    /// then has to be switched on again.</summary>
    private async Task<ECDsa> KeyAsync(CancellationToken cancellationToken)
    {
        savedKey ??= await db.Settings.AsNoTracking().Where(s => s.Key == KeySetting).Select(s => s.Value).FirstOrDefaultAsync(cancellationToken);
        if (Open(savedKey) is { } saved)
        {
            return saved;
        }

        using var made = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var fresh = Protector.Protect(Convert.ToBase64String(made.ExportPkcs8PrivateKey()));
        var (unreadable, now) = (savedKey ?? "", clock.GetUtcNow());
        // The web app and the worker may do this at the same moment: the first one wins.
        await db.Database.ExecuteSqlAsync($"INSERT INTO \"Settings\" (\"Key\", \"Value\", \"UpdatedAt\") VALUES ({KeySetting}, {fresh}, {now}) ON CONFLICT (\"Key\") DO UPDATE SET \"Value\" = EXCLUDED.\"Value\", \"UpdatedAt\" = EXCLUDED.\"UpdatedAt\" WHERE \"Settings\".\"Value\" = {unreadable}", cancellationToken);
        savedKey = await db.Settings.AsNoTracking().Where(s => s.Key == KeySetting).Select(s => s.Value).FirstAsync(cancellationToken);
        return Open(savedKey) ?? throw new InvalidOperationException("The key for notifications can't be read.");
    }

    private ECDsa? Open(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        try
        {
            var key = ECDsa.Create();
            key.ImportPkcs8PrivateKey(Convert.FromBase64String(Protector.Unprotect(value)), out _);
            return key;
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            return null;
        }
    }

    private static string Cut(string text, int length) => text.Length > length ? text[..(length - 1)] + "…" : text;

    [LoggerMessage(Level = LogLevel.Warning, Message = "A notification wasn't sent through {Service}: {Problem}")]
    private partial void NotSent(string service, string problem);
}
