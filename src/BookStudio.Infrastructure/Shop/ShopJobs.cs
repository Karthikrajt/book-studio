using BookStudio.Core.Shop;
using Hangfire;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Shop;

/// <summary>The shop's regular work. It has its own queue and its own thread, so a book that takes hours to draw doesn't
/// hold up an order's email. Every job can run twice without harm.</summary>
[Queue(Queue)]
[AutomaticRetry(Attempts = 0)] // The next run is the retry.
[DisableConcurrentExecution(5)]
public sealed class ShopJobs(ShopDbContext db, MailSender mail, PaymentService payments, ShippingService shipping, BookSync books, StockService stock, ShopReports reports, Mailer mailer, TimeProvider clock)
{
    public const string Queue = "shop";
    private const int MaxWebhookTries = 8;

    public Task SendEmails(CancellationToken cancellationToken) => mail.SendWaitingAsync(cancellationToken);

    public Task ExpireOrders(CancellationToken cancellationToken) => payments.ExpireAsync(cancellationToken);

    public Task SettlePayments(CancellationToken cancellationToken) => payments.ReconcileAsync(cancellationToken);

    public Task FollowParcels(CancellationToken cancellationToken) => shipping.TrackAllAsync(cancellationToken);

    public Task SyncBooks(CancellationToken cancellationToken) => books.SyncAsync(cancellationToken);

    /// <summary>Works again on messages that failed, or that were saved just before the web app stopped.</summary>
    public async Task RetryWebhooks(CancellationToken cancellationToken)
    {
        var before = clock.GetUtcNow().AddMinutes(-2);
        var open = await db.WebhookEvents.AsNoTracking().Where(w => (w.Status == WebhookStatus.Failed || w.Status == WebhookStatus.Received) && w.Attempts < MaxWebhookTries && w.ReceivedAt < before)
            .OrderBy(w => w.ReceivedAt).Take(100).Select(w => new { w.Id, w.Source }).ToListAsync(cancellationToken);
        foreach (var w in open)
        {
            await (w.Source == IntegrationStore.Razorpay ? payments.WorkOnAsync(w.Id, cancellationToken) : shipping.WorkOnAsync(w.Id, cancellationToken));
        }
    }

    /// <summary>Each morning: low stock, a short report for the team, and tidying up.</summary>
    public async Task Morning(CancellationToken cancellationToken)
    {
        await stock.WarnLowAsync(await db.Stock.Select(s => s.VariantId).Distinct().ToListAsync(cancellationToken), cancellationToken);
        var day = reports.Today.AddDays(-1);
        var d = await reports.DashboardAsync(day, day, cancellationToken);
        if (d.Orders + d.ToPack + d.ReturnRequests + d.LowStock + d.OutOfStock + d.NewEnquiries > 0)
        {
            await mailer.TeamAsync(Permissions.Reports, $"The shop on {day:d MMM}",
                $"Sales: {Mailer.Rupees(d.Sales)} from {d.Orders} orders.\nTo pack: {d.ToPack}. On the way: {d.OnTheWay}. Returns to look at: {d.ReturnRequests}.\nLow stock: {d.LowStock}. Out of stock: {d.OutOfStock}. New enquiries: {d.NewEnquiries}.", "", cancellationToken);
        }

        // Customers' details in old messages and emails aren't kept longer than they are useful.
        var old = clock.GetUtcNow().AddDays(-90);
        await db.WebhookEvents.Where(w => w.ReceivedAt < old && w.ProtectedPayload != "").ExecuteUpdateAsync(s => s.SetProperty(w => w.ProtectedPayload, ""), cancellationToken);
        await db.Emails.Where(e => e.CreatedAt < old && e.Html != "" && e.Status != EmailStatus.Waiting).ExecuteUpdateAsync(s => s.SetProperty(e => e.Html, ""), cancellationToken);
        await db.Notices.Where(n => n.At < old).ExecuteDeleteAsync(cancellationToken);
    }
}
