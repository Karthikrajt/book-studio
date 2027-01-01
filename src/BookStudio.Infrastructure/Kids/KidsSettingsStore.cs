using System.Text.Json;
using BookStudio.Core.Kids;
using BookStudio.Infrastructure.Shop;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Kids;

/// <summary>Reads and saves the settings of the kids' app.</summary>
public sealed class KidsSettingsStore(KidsDbContext db, TimeProvider clock)
{
    private const string App = "app";

    public async Task<KidsSettings> GetAsync(CancellationToken cancellationToken = default)
    {
        var json = await db.Settings.AsNoTracking().Where(s => s.Key == App).Select(s => s.Json).FirstOrDefaultAsync(cancellationToken);
        return json is null ? new KidsSettings() : JsonSerializer.Deserialize<KidsSettings>(json, ShopJson.Options) ?? new KidsSettings();
    }

    public async Task SaveAsync(KidsSettings settings, string by, CancellationToken cancellationToken = default)
    {
        var row = await db.Settings.FirstOrDefaultAsync(s => s.Key == App, cancellationToken);
        if (row is null)
        {
            db.Settings.Add(row = new KidsSetting { Key = App });
        }

        (row.Json, row.UpdatedAt, row.UpdatedBy) = (JsonSerializer.Serialize(settings, ShopJson.Options), clock.GetUtcNow(), by);
        await db.SaveChangesAsync(cancellationToken);
    }
}
