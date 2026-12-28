using System.Text.Json;
using BookStudio.Core.Shop;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Shop;

/// <summary>Reads and saves the store settings, and the New Year's page beside them.</summary>
public sealed class ShopSettingsStore(ShopDbContext db, TimeProvider clock)
{
    private const string Store = "store", NewYear = "new-year";

    public Task<StoreSettings> GetAsync(CancellationToken cancellationToken = default) => ReadAsync<StoreSettings>(Store, cancellationToken);
    public Task SaveAsync(StoreSettings settings, CancellationToken cancellationToken = default) => WriteAsync(Store, settings, cancellationToken);
    public Task<NewYearSettings> GetNewYearAsync(CancellationToken cancellationToken = default) => ReadAsync<NewYearSettings>(NewYear, cancellationToken);
    public Task SaveNewYearAsync(NewYearSettings settings, CancellationToken cancellationToken = default) => WriteAsync(NewYear, settings, cancellationToken);

    private async Task<T> ReadAsync<T>(string key, CancellationToken cancellationToken) where T : class, new()
    {
        var row = await db.Settings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == key, cancellationToken);
        return row is null ? new T() : JsonSerializer.Deserialize<T>(row.Json, ShopJson.Options) ?? new T();
    }

    private async Task WriteAsync<T>(string key, T settings, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(settings, ShopJson.Options);
        var row = await db.Settings.FirstOrDefaultAsync(s => s.Key == key, cancellationToken);
        if (row is null)
        {
            db.Settings.Add(new ShopSetting { Key = key, Json = json, UpdatedAt = clock.GetUtcNow() });
        }
        else
        {
            (row.Json, row.UpdatedAt) = (json, clock.GetUtcNow());
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}

public static class ShopJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };
}

/// <summary>Small helpers every shop service uses.</summary>
public static class ShopDb
{
    /// <summary>Runs the work in one database transaction, or as part of the one that is already open.</summary>
    public static async Task<T> InTransactionAsync<T>(this ShopDbContext db, Func<Task<T>> work, CancellationToken cancellationToken = default)
    {
        if (db.Database.CurrentTransaction is not null)
        {
            return await work();
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var result = await work();
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            // What was half done must not be saved by a later call on the same context.
            db.ChangeTracker.Clear();
            throw;
        }
    }

    public static Task InTransactionAsync(this ShopDbContext db, Func<Task> work, CancellationToken cancellationToken = default) =>
        db.InTransactionAsync(async () => { await work(); return true; }, cancellationToken);

    /// <summary>Locks one order until the transaction ends and reads it fresh, so two requests can't both act on it.</summary>
    public static async Task<Order> LockOrderAsync(this ShopDbContext db, Guid orderId, CancellationToken cancellationToken = default)
    {
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM shop.\"Orders\" WHERE \"Id\" = {orderId} FOR UPDATE", cancellationToken);
        var order = await db.Orders.Include(o => o.Items).Include(o => o.Events).FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken)
            ?? throw new ShopRuleException("There is no such order.");
        await db.Entry(order).ReloadAsync(cancellationToken);
        return order;
    }

    /// <summary>The next number of a series without gaps. The row stays locked until the transaction ends.</summary>
    public static async Task<int> NextNumberAsync(this ShopDbContext db, string series, CancellationToken cancellationToken = default) =>
        (await db.Database.SqlQuery<int>($"INSERT INTO shop.\"NumberSeries\" (\"Key\", \"Last\") VALUES ({series}, 1) ON CONFLICT (\"Key\") DO UPDATE SET \"Last\" = shop.\"NumberSeries\".\"Last\" + 1 RETURNING \"Last\"").ToListAsync(cancellationToken)).Single();

    /// <summary>A reference nobody can guess, without letters that look like numbers.</summary>
    public static string Reference(string letters) =>
        $"{letters}-{System.Security.Cryptography.RandomNumberGenerator.GetString("ABCDEFGHJKMNPQRSTUVWXYZ23456789", 8)}";

    public static string Short(string? text, int length = 480)
    {
        text = (text ?? "").ReplaceLineEndings(" ").Trim();
        return text.Length > length ? text[..length] : text;
    }
}

/// <summary>Writes the admin log and tells the team about things to look at. Saved together with the change itself.</summary>
public sealed class ShopLog(ShopDbContext db, TimeProvider clock)
{
    public void Audit(string by, string action, string target, string? details = null, string? ip = null) =>
        db.Audit.Add(new AuditEntry { At = clock.GetUtcNow(), By = by, Action = action, Target = ShopDb.Short(target, 300), Details = details is null ? null : ShopDb.Short(details, 2000), Ip = ip });

    public void Notice(string kind, string message, string? link = null) =>
        db.Notices.Add(new AdminNotice { At = clock.GetUtcNow(), Kind = kind, Message = ShopDb.Short(message), Link = link });
}
