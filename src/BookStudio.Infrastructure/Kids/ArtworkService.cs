using System.Security.Cryptography;
using System.Text;
using BookStudio.Core.Common;
using BookStudio.Core.Kids;
using BookStudio.Infrastructure.Imaging;
using BookStudio.Infrastructure.Shop;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Kids;

/// <summary>What a phone sends of a picture. The time and the version are the server's.</summary>
public sealed record ArtworkToSave(Guid Id, int BasedOn, Guid? TitleId, int? Page, string Name, bool Finished, bool Favourite, byte[] Steps, byte[] Thumb);

public enum ArtworkAnswer
{
    Saved,

    /// <summary>Another phone changed it since. Nothing was replaced.</summary>
    Newer,

    /// <summary>The account has no room left.</summary>
    Full,

    /// <summary>It isn't a picture of the app.</summary>
    Unreadable,
}

/// <summary>Keeps the pictures of signed-in accounts. Every question holds the account's number, so nobody can reach a picture
/// of somebody else, not even to learn that it exists. The files are private: only the API hands them out.</summary>
public sealed class ArtworkService(KidsDbContext db, IFileStore files, TimeProvider clock)
{
    public const string Folder = "kids/artwork";

    public Task<List<Artwork>> ListAsync(string userId, CancellationToken cancellationToken) =>
        db.Artworks.AsNoTracking().Where(a => a.UserId == userId).OrderByDescending(a => a.ChangedAt).ToListAsync(cancellationToken);

    public async Task<(int Pictures, long Bytes)> SpaceAsync(string userId, CancellationToken cancellationToken) =>
        (await db.Artworks.CountAsync(a => a.UserId == userId && a.DeletedAt == null, cancellationToken), await db.ArtworkVersions.Where(v => v.UserId == userId).SumAsync(v => (long)v.Bytes, cancellationToken));

    /// <summary>Saves a picture as a new version, or says why not. The same picture sent twice is saved once.</summary>
    public async Task<(ArtworkAnswer Answer, Artwork? Now)> SaveAsync(string userId, ArtworkToSave sent, CancellationToken cancellationToken)
    {
        if (!ArtworkRules.IsPicture(sent.Steps) || Small(sent.Thumb) is not { } thumb)
        {
            return (ArtworkAnswer.Unreadable, null);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await OneAtATimeAsync(userId, cancellationToken);
        var (now, hash) = (clock.GetUtcNow(), Convert.ToHexStringLower(SHA256.HashData(sent.Steps)));
        var here = await db.Artworks.FirstOrDefaultAsync(a => a.UserId == userId && a.Id == sent.Id, cancellationToken);
        var versions = await db.ArtworkVersions.Where(v => v.UserId == userId && v.ArtworkId == sent.Id).ToListAsync(cancellationToken);
        var newest = versions.MaxBy(v => v.Number);
        var name = ShopDb.Short(new string([.. sent.Name.Where(c => !char.IsControl(c))]), ArtworkRules.MaxName);
        if (here is { DeletedAt: null } && newest?.Hash == hash && (here.Name, here.Finished, here.Favourite) == (name, sent.Finished, sent.Favourite))
        {
            return (ArtworkAnswer.Saved, here); // The answer to the first time was lost on the way.
        }

        if (here is not null && !ArtworkRules.MaySave(here, sent.BasedOn))
        {
            return (ArtworkAnswer.Newer, here);
        }

        var (pictures, bytes) = await SpaceAsync(userId, cancellationToken);
        var size = sent.Steps.Length + thumb.Length;
        if ((here is null or { DeletedAt: not null } && pictures >= ArtworkRules.MostPictures) || bytes + size > ArtworkRules.MostBytes)
        {
            return (ArtworkAnswer.Full, here);
        }

        if (here is null)
        {
            db.Artworks.Add(here = new Artwork { UserId = userId, Id = sent.Id, TitleId = sent.TitleId, Page = sent.Page });
        }

        here.Version++;
        (here.Name, here.Finished, here.Favourite, here.ChangedAt, here.DeletedAt) = (name, sent.Finished, sent.Favourite, now, null);
        string[] written = [];
        IReadOnlyList<ArtworkVersion> old = [];
        try
        {
            if (newest?.Hash != hash)
            {
                var version = new ArtworkVersion { UserId = userId, ArtworkId = sent.Id, Number = here.Version, Hash = hash, Bytes = size, Finished = sent.Finished, SavedAt = now };
                db.ArtworkVersions.Add(version);
                written = PathsOf(version);
                await files.SaveAsync(written[0], sent.Steps, cancellationToken);
                await files.SaveAsync(written[1], thumb, cancellationToken);
                old = ArtworkRules.TooOld([.. versions, version]);
                db.ArtworkVersions.RemoveRange(old);
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            Delete(written);
            throw;
        }

        Delete(old.SelectMany(PathsOf));
        return (ArtworkAnswer.Saved, here);
    }

    /// <summary>Into the bin, where it stays for 30 days. Null: there is no such picture. False: another phone changed it since, so it stays.</summary>
    public async Task<(bool Done, Artwork Now)?> ThrowAwayAsync(string userId, Guid id, int basedOn, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await OneAtATimeAsync(userId, cancellationToken);
        if (await db.Artworks.FirstOrDefaultAsync(a => a.UserId == userId && a.Id == id, cancellationToken) is not { } here)
        {
            return null;
        }

        if (here.DeletedAt is not null || here.Version != basedOn)
        {
            return (here.DeletedAt is not null, here);
        }

        here.Version++;
        here.ChangedAt = clock.GetUtcNow();
        here.DeletedAt = here.ChangedAt;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (true, here);
    }

    /// <summary>Where the newest file of a picture of this account is. Null: there is none.</summary>
    public async Task<string?> FileAsync(string userId, Guid id, bool thumb, CancellationToken cancellationToken)
    {
        var newest = await db.ArtworkVersions.AsNoTracking().Where(v => v.UserId == userId && v.ArtworkId == id).OrderByDescending(v => v.Number).FirstOrDefaultAsync(cancellationToken);
        var path = newest is null ? null : PathsOf(newest)[thumb ? 1 : 0];
        return path is not null && files.Exists(path) ? files.FullPath(path) : null;
    }

    /// <summary>Every night: what was in the bin for 30 days goes for good, and so do files that belong to nothing any more, such as
    /// those of an account that was deleted.</summary>
    public async Task CleanAsync(CancellationToken cancellationToken)
    {
        var before = clock.GetUtcNow() - ArtworkRules.InBin;
        await db.Artworks.Where(a => a.DeletedAt < before).ExecuteDeleteAsync(cancellationToken);
        var root = files.FullPath(Folder);
        if (!Directory.Exists(root))
        {
            return;
        }

        var yesterday = clock.GetUtcNow().UtcDateTime.AddDays(-1); // A younger one may be on its way into the database.
        var found = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Where(f => File.GetLastWriteTimeUtc(f) < yesterday).ToList();
        var known = (await db.ArtworkVersions.AsNoTracking().ToListAsync(cancellationToken)).SelectMany(PathsOf).Select(files.FullPath).ToHashSet(StringComparer.Ordinal);
        foreach (var file in found.Where(f => !known.Contains(f)))
        {
            File.Delete(file);
        }
    }

    /// <summary>The files of an account that is being deleted.</summary>
    public static async Task<List<string>> FilesOfAsync(KidsDbContext db, string userId, CancellationToken cancellationToken) =>
        [.. (await db.ArtworkVersions.AsNoTracking().Where(v => v.UserId == userId).ToListAsync(cancellationToken)).SelectMany(PathsOf)];

    private Task OneAtATimeAsync(string userId, CancellationToken cancellationToken) =>
        db.Accounts.FromSql($"SELECT * FROM kids.\"Accounts\" WHERE \"UserId\" = {userId} FOR UPDATE").AsNoTracking().FirstOrDefaultAsync(cancellationToken);

    private static string[] PathsOf(ArtworkVersion version)
    {
        var account = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(version.UserId)))[..32];
        var place = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Folder}/{account}/{version.ArtworkId:N}/{version.Number}");
        return [place + ".steps", place + ".webp"];
    }

    private void Delete(IEnumerable<string> paths)
    {
        foreach (var path in paths)
        {
            files.Delete(path);
        }
    }

    /// <summary>The small picture, drawn anew, so that what is kept is surely a picture. Null: it can't be read.</summary>
    private static byte[]? Small(byte[] picture)
    {
        try
        {
            return picture.Length is > 0 and <= ArtworkRules.MostThumb && ColourPicture.Size(picture) is { Width: > 0 and <= 1000, Height: > 0 and <= 1500 } ? WebPicture.From(picture, 600) : null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }
}
