using BookStudio.Core.Common;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Shop;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Push;

/// <summary>Turns new alerts of Book Studio and new notices of the shop into notifications. It reads what both already
/// write down, so nothing that makes books or takes orders waits for a phone.</summary>
public sealed class PushNews(BookStudioDbContext studio, ShopDbContext shop, PushSender sender, TimeProvider clock)
{
    /// <summary>More news than this at once becomes one notification.</summary>
    private const int Apart = 3;

    /// <summary>After a long stop of the server nobody wants a pile of old news.</summary>
    private static readonly TimeSpan TooOld = TimeSpan.FromHours(24);

    private static readonly TimeSpan India = new(5, 30, 0);

    /// <summary>Books are made at night. Their news waits for the morning; orders don't.</summary>
    public static bool IsNight(DateTimeOffset at) => at.ToOffset(India).Hour is >= 22 or < 7;

    public async Task SendAsync(CancellationToken cancellationToken = default)
    {
        await SendShopAsync(cancellationToken);
        if (!IsNight(clock.GetUtcNow()))
        {
            await SendStudioAsync(cancellationToken);
        }
    }

    private async Task SendStudioAsync(CancellationToken cancellationToken)
    {
        // Marked before it is sent: a stop in between loses a notification, and never sends one twice. The news itself stays on Today.
        var news = await studio.Alerts.FromSql($"UPDATE \"Alerts\" SET \"Pushed\" = TRUE WHERE NOT \"Pushed\" RETURNING *").AsNoTracking().ToListAsync(cancellationToken);
        var fresh = news.Where(a => !a.Dismissed && a.At > clock.GetUtcNow() - TooOld).OrderBy(a => a.At).ToList();
        if (fresh.Count == 0 || await studio.PushDevices.AsNoTracking().ToListAsync(cancellationToken) is not { Count: > 0 } devices)
        {
            return;
        }

        foreach (var message in Together([.. fresh.Select(a => new PushMessage(a.Level == AlertLevel.Info ? "Book Studio" : "Needs your attention", a.Message, a.BookId is { } id ? $"/studio/books/{id}" : "/studio/", a.Id.ToString()))], "/studio/"))
        {
            await sender.SendAsync(studio, devices, message, cancellationToken);
        }
    }

    private async Task SendShopAsync(CancellationToken cancellationToken)
    {
        var news = await shop.Notices.FromSql($"UPDATE shop.\"Notices\" SET \"Pushed\" = TRUE WHERE NOT \"Pushed\" RETURNING *").AsNoTracking().ToListAsync(cancellationToken);
        var fresh = news.Where(n => n.ReadAt is null && n.At > clock.GetUtcNow() - TooOld).OrderBy(n => n.At).ToList();
        if (fresh.Count == 0)
        {
            return;
        }

        // Someone who left the team, or was blocked, hears nothing more.
        var devices = await shop.PushDevices.AsNoTracking().Where(d => shop.Users.Any(u => u.Id == d.UserId && u.IsStaff && !u.Blocked)).ToListAsync(cancellationToken);
        if (devices.Count == 0)
        {
            return;
        }

        foreach (var message in Together([.. fresh.Select(n => new PushMessage(n.Kind, n.Message, n.Link?.StartsWith("#/", StringComparison.Ordinal) == true ? "/admin/" + n.Link : "/admin/#/notices", n.Id.ToString()))], "/admin/#/notices"))
        {
            await sender.SendAsync(shop, devices, message, cancellationToken);
        }
    }

    private static List<PushMessage> Together(List<PushMessage> news, string url) => news.Count <= Apart ? news
        : [new($"{news.Count} new messages", string.Join("\n", news.AsEnumerable().Reverse().Take(Apart).Select(n => "• " + n.Body)), url, news[^1].Tag)];
}
