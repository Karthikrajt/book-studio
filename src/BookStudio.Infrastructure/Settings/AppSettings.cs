using System.Globalization;
using BookStudio.Core.Common;
using BookStudio.Core.Money;
using BookStudio.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace BookStudio.Infrastructure.Settings;

/// <summary>Values the owner can change in Settings. A saved row wins; otherwise the configuration default is used.</summary>
public sealed class AppSettings(BookStudioDbContext db, IConfiguration configuration)
{
    public const string MonthlyLimitKey = "Spending:MonthlyLimitInr";
    public const string ColouringLimitKey = "Spending:ColouringBookLimitInr";
    public const string StoryLimitKey = "Spending:StoryBookLimitInr";
    public const string MaxRedosKey = "Spending:MaxRedosPerPage";
    public const string PenNameKey = "Books:DefaultPenName";

    public async Task<SpendLimits> GetSpendLimitsAsync(CancellationToken cancellationToken = default)
    {
        var saved = await db.Settings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);
        return new SpendLimits(
            Decimal(saved, MonthlyLimitKey, 9500m),
            Decimal(saved, ColouringLimitKey, 150m),
            Decimal(saved, StoryLimitKey, 300m),
            (int)Decimal(saved, MaxRedosKey, 3m));
    }

    public async Task SaveSpendLimitsAsync(SpendLimits limits, CancellationToken cancellationToken = default)
    {
        await SetAsync(MonthlyLimitKey, limits.MonthlyInr.ToString(CultureInfo.InvariantCulture), cancellationToken);
        await SetAsync(ColouringLimitKey, limits.ColouringBookInr.ToString(CultureInfo.InvariantCulture), cancellationToken);
        await SetAsync(StoryLimitKey, limits.StoryBookInr.ToString(CultureInfo.InvariantCulture), cancellationToken);
        await SetAsync(MaxRedosKey, limits.MaxRedosPerPage.ToString(CultureInfo.InvariantCulture), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<string> GetAsync(string key, string fallback, CancellationToken cancellationToken = default)
    {
        var row = await db.Settings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == key, cancellationToken);
        return row?.Value ?? configuration[key] ?? fallback;
    }

    public async Task SetAsync(string key, string value, CancellationToken cancellationToken = default)
    {
        var row = await db.Settings.FirstOrDefaultAsync(s => s.Key == key, cancellationToken);
        if (row is null)
        {
            db.Settings.Add(new Setting { Key = key, Value = value });
        }
        else
        {
            row.Value = value;
            row.UpdatedAt = DateTimeOffset.UtcNow;
        }
    }

    public Task SaveAsync(CancellationToken cancellationToken = default) => db.SaveChangesAsync(cancellationToken);

    private decimal Decimal(Dictionary<string, string> saved, string key, decimal fallback)
    {
        var text = saved.GetValueOrDefault(key) ?? configuration[key];
        return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var value) ? value : fallback;
    }
}
