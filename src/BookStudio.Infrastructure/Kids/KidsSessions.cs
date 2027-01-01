using System.Security.Cryptography;
using System.Text;
using BookStudio.Core.Common;
using BookStudio.Core.Kids;
using BookStudio.Infrastructure.Shop;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BookStudio.Infrastructure.Kids;

/// <summary>A phone's pair of keys: a short one for every request, and a renewal key that works once.</summary>
public sealed record KidsKeys(string AccessToken, int ExpiresIn, string RefreshToken);

/// <summary>Keeps grown-ups signed in to the kids' app. The short key holds only the session's number and is protected with
/// the server's own keys; every request looks the session up, so signing out and blocking count at once.</summary>
public sealed class KidsSessions(KidsDbContext db, ShopDbContext shop, IFileStore files, IDataProtectionProvider protection, TimeProvider clock)
{
    private static readonly TimeSpan Short = TimeSpan.FromMinutes(15);

    private IDataProtector Protector => protection.CreateProtector("BookStudio.Kids.Access.v1");

    /// <summary>Opens a session for a phone. Null: this statement of Google's already opened one.</summary>
    public async Task<(KidsKeys Keys, bool IsNew)?> OpenAsync(string userId, string statement, string consentVersion, string deviceName, string platform, string appVersion, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var account = await db.Accounts.FindAsync([userId], cancellationToken);
        var isNew = account is null;
        if (account is null)
        {
            db.Accounts.Add(account = new KidsAccount { UserId = userId, CreatedAt = now });
        }

        (account.AdultConfirmedAt, account.ConsentVersion) = (now, ShopDb.Short(consentVersion, 40));
        var key = NewKey();
        // Only the signed part counts: the signature's last letter can be written in more than one way.
        var session = new KidsSession
        {
            UserId = userId, KeyHash = Hash(key), StatementHash = Hash(statement[..statement.LastIndexOf('.')]), CreatedAt = now, LastUsedAt = now,
            DeviceName = ShopDb.Short(deviceName, 100), Platform = ShopDb.Short(platform, 20), AppVersion = ShopDb.Short(appVersion, 20),
        };
        db.Sessions.Add(session);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return null;
        }

        var old = now - KidsSession.KeptAfterEnd;
        await db.Sessions.Where(s => s.UserId == userId && s.EndedAt < old).ExecuteDeleteAsync(cancellationToken);
        return (Keys(session, key), isNew);
    }

    /// <summary>Swaps a renewal key for a new pair. Null: signed out.
    /// A key that comes back after its successor was used has been copied by someone, so the whole session ends. When the
    /// successor was never used, its answer was lost on the way, and the phone simply asks again.</summary>
    public async Task<KidsKeys?> RenewAsync(string renewalKey, CancellationToken cancellationToken)
    {
        var (hash, now) = (Hash(renewalKey), clock.GetUtcNow());
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var session = await db.Sessions.FromSql($"SELECT * FROM kids.\"Sessions\" WHERE \"KeyHash\" = {hash} OR \"OldKeyHash\" = {hash} FOR UPDATE").FirstOrDefaultAsync(cancellationToken);
        if (session is null || !session.IsOpenAt(now) || !await MayAsync(session.UserId, cancellationToken))
        {
            return null;
        }

        string? key = null;
        if (session.KeyHash != hash && session.TurnSeen)
        {
            (session.EndedAt, session.EndReason) = (now, "A used key came back");
        }
        else
        {
            key = NewKey();
            (session.OldKeyHash, session.KeyHash, session.Turn, session.TurnSeen, session.LastUsedAt) = (hash, Hash(key), session.Turn + 1, false, now);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return key is null ? null : Keys(session, key);
    }

    /// <summary>The open session of a short key. Expired: the phone should renew. Null session otherwise: signed out.</summary>
    public async Task<(KidsSession? Session, bool Expired)> FindAsync(string accessToken, CancellationToken cancellationToken)
    {
        string[] parts;
        try
        {
            parts = Protector.Unprotect(accessToken).Split('|');
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            return (null, false);
        }

        var now = clock.GetUtcNow();
        var (id, turn, until) = (Guid.Parse(parts[0]), int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture), DateTimeOffset.FromUnixTimeSeconds(long.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture)));
        if (until <= now)
        {
            return (null, true);
        }

        var session = await db.Sessions.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (session is null || !session.IsOpenAt(now) || !await MayAsync(session.UserId, cancellationToken))
        {
            return (null, false);
        }

        if (!session.TurnSeen && session.Turn == turn)
        {
            await db.Sessions.Where(s => s.Id == id && s.Turn == turn).ExecuteUpdateAsync(s => s.SetProperty(x => x.TurnSeen, true), cancellationToken);
        }

        return (session, false);
    }

    /// <summary>Signs out one phone, or every phone of the account.</summary>
    public Task EndAsync(KidsSession session, bool everywhere, CancellationToken cancellationToken) =>
        db.Sessions.Where(s => s.UserId == session.UserId && (everywhere || s.Id == session.Id) && s.EndedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.EndedAt, clock.GetUtcNow()).SetProperty(x => x.EndReason, "Signed out"), cancellationToken);

    /// <summary>Forgets everything the kids' app keeps about an account. Its phones are signed out with it, and the
    /// files of its pictures go too. One that can't be deleted now goes at night (<see cref="ArtworkService.CleanAsync"/>).</summary>
    public async Task ForgetAsync(string userId, CancellationToken cancellationToken)
    {
        var pictures = await ArtworkService.FilesOfAsync(db, userId, cancellationToken);
        await db.Accounts.Where(a => a.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        foreach (var path in pictures)
        {
            files.Delete(path);
        }
    }

    private Task<bool> MayAsync(string userId, CancellationToken cancellationToken) => shop.Users.AnyAsync(u => u.Id == userId && !u.Blocked, cancellationToken);

    private KidsKeys Keys(KidsSession session, string key) => new(
        Protector.Protect(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{session.Id}|{session.Turn}|{(clock.GetUtcNow() + Short).ToUnixTimeSeconds()}")), (int)Short.TotalSeconds, key);

    private static string NewKey() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

    private static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
