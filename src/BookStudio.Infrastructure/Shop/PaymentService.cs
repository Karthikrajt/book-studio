using System.Text;
using System.Text.Json;
using BookStudio.Core.Shop;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace BookStudio.Infrastructure.Shop;

/// <summary>What the browser needs to open Razorpay's own payment window.</summary>
public sealed record PayStart(bool Paid, string? KeyId, string? ProviderOrderId, long AmountInPaise);

/// <summary>Payments and refunds. An order counts as paid only when Razorpay itself says so to the server: after the
/// browser comes back, by webhook, or when the worker asks. All three end in <see cref="ApplyAsync"/>, which does its
/// work once however often it is called.</summary>
public sealed class PaymentService(
    ShopDbContext db, IPaymentGateway gateway, IntegrationStore integrations, OrderService orders, InvoiceService invoices, Mailer mailer, ShopLog log,
    IDataProtectionProvider protection, TimeProvider clock, ILogger<PaymentService> logger)
{
    private IDataProtector Protector => protection.CreateProtector("BookStudio.Shop.Webhooks.v1");

    /// <summary>Starts a payment, or goes on with the one already started for this order.</summary>
    public async Task<PayStart> StartAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        var order = await db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken) ?? throw new ShopRuleException("There is no such order.");
        if (order.Status != OrderStatus.PendingPayment || order.ExpiresAt <= clock.GetUtcNow())
        {
            throw new ShopRuleException(order.Status is OrderStatus.PendingPayment or OrderStatus.Cancelled ? "The time to pay is over. Please order again." : "This order is already paid.");
        }

        if (order.Total == 0)
        {
            await db.InTransactionAsync(async () =>
            {
                var locked = await db.LockOrderAsync(orderId, cancellationToken);
                if (locked.Status == OrderStatus.PendingPayment)
                {
                    await orders.ConfirmAsync(locked, null, cancellationToken);
                }
            }, cancellationToken);
            return new PayStart(true, null, null, 0);
        }

        var values = await integrations.GetAsync(IntegrationStore.Razorpay, cancellationToken);
        values.EnsureReady();
        var payment = await db.Payments.AsNoTracking().Where(p => p.OrderId == orderId && p.ProviderPaymentId == null && p.Amount == order.Total && p.Live == values.Live)
            .OrderByDescending(p => p.CreatedAt).FirstOrDefaultAsync(cancellationToken);
        if (payment is null)
        {
            payment = new Payment { OrderId = orderId, Amount = order.Total, Live = values.Live, CreatedAt = clock.GetUtcNow(), ProviderOrderId = await gateway.CreateOrderAsync(order.Number, order.Total, cancellationToken) };
            db.Payments.Add(payment);
            await db.SaveChangesAsync(cancellationToken);
        }

        return new PayStart(false, values["KeyId"], payment.ProviderOrderId, (long)(order.Total * 100));
    }

    /// <summary>The browser says it paid. Its word is checked twice: the signature, then Razorpay itself.</summary>
    public async Task VerifyAsync(Guid orderId, string providerOrderId, string paymentId, string signature, CancellationToken cancellationToken = default)
    {
        var values = await integrations.GetAsync(IntegrationStore.Razorpay, cancellationToken);
        if (!RazorpayGateway.CheckoutSignatureFits(providerOrderId, paymentId, signature, values["KeySecret"])
            || !await db.Payments.AnyAsync(p => p.OrderId == orderId && p.ProviderOrderId == providerOrderId, cancellationToken))
        {
            logger.LogWarning("A payment for order {OrderId} came with a wrong signature", orderId);
            throw new ShopRuleException("This payment couldn't be checked. If money left your account, we will find it: please wait a few minutes.");
        }

        await ApplyAsync(await gateway.GetPaymentAsync(paymentId, cancellationToken), cancellationToken);
    }

    /// <summary>Brings the shop in line with what Razorpay says about one payment. Returns false when it isn't ours.</summary>
    public async Task<bool> ApplyAsync(GatewayPayment news, CancellationToken cancellationToken = default)
    {
        var known = news.OrderId is null ? null : await db.Payments.AsNoTracking().Where(p => p.ProviderOrderId == news.OrderId).OrderBy(p => p.CreatedAt).FirstOrDefaultAsync(cancellationToken);
        if (known is null)
        {
            return false;
        }

        if (news.Status == "authorized")
        {
            // The bank holds the money. Taking it is a separate step unless Razorpay does it by itself.
            news = await gateway.CaptureAsync(news.Id, news.Amount, cancellationToken);
        }

        Guid? giveBack = null;
        try
        {
            giveBack = await db.InTransactionAsync(() => ApplyLockedAsync(known.OrderId, news, tryAgain: true, cancellationToken), cancellationToken);
        }
        catch (ShopRuleException ex) when (ex.Field == "stock")
        {
            // Paid too late, and the things have been sold since: the money goes back.
            giveBack = await db.InTransactionAsync(() => ApplyLockedAsync(known.OrderId, news, tryAgain: false, cancellationToken), cancellationToken);
        }

        if (giveBack is { } refund)
        {
            await SendRefundAsync(refund, cancellationToken);
        }

        return true;
    }

    private async Task<Guid?> ApplyLockedAsync(Guid orderId, GatewayPayment news, bool tryAgain, CancellationToken cancellationToken)
    {
        var order = await db.LockOrderAsync(orderId, cancellationToken);
        var payments = await db.Payments.Where(p => p.OrderId == orderId).ToListAsync(cancellationToken);
        foreach (var p in payments)
        {
            await db.Entry(p).ReloadAsync(cancellationToken);
        }

        if (news.Status == "failed")
        {
            var tried = payments.Find(p => p.ProviderOrderId == news.OrderId && p.ProviderPaymentId is null);
            if (tried is null || order.Status != OrderStatus.PendingPayment)
            {
                return null; // Old news: another try has worked since.
            }

            var first = tried.Status != PaymentStatus.Failed;
            (tried.Status, tried.Error, tried.Method) = (PaymentStatus.Failed, ShopDb.Short(news.Error), news.Method);
            if (first)
            {
                await mailer.OrderAsync("payment-failed", order, cancellationToken: cancellationToken);
                log.Notice("Payment failed", $"{order.Number}: {ShopDb.Short(news.Error, 200)}", $"#/orders/{order.Id}");
            }

            return null;
        }

        if (news.Status is not ("captured" or "refunded") || payments.Exists(p => p.ProviderPaymentId == news.Id))
        {
            return null; // Not finished yet, or done before.
        }

        var payment = payments.Find(p => p.ProviderOrderId == news.OrderId && p.ProviderPaymentId is null);
        if (payment is null)
        {
            payment = new Payment { OrderId = orderId, ProviderOrderId = news.OrderId!, Amount = news.Amount, CreatedAt = clock.GetUtcNow(), Live = payments[0].Live };
            db.Payments.Add(payment);
        }

        var right = news.Currency == "INR" && news.Amount == order.Total;
        (payment.ProviderPaymentId, payment.Status, payment.Method, payment.Error, payment.CapturedAt, payment.Amount) = (news.Id, PaymentStatus.Captured, news.Method, null, clock.GetUtcNow(), news.Amount);
        await db.SaveChangesAsync(cancellationToken);
        var wanted = order.Status == OrderStatus.PendingPayment || (order.Status == OrderStatus.Cancelled && order.CancelReason == OrderService.Expired && tryAgain);
        if (right && wanted)
        {
            order.Paid += news.Amount;
            await orders.ConfirmAsync(order, news.Id, cancellationToken);
            return null;
        }

        if (news.Status == "refunded")
        {
            return null;
        }

        // Paid twice, paid after cancelling, or paid a wrong amount: the whole payment goes back.
        log.Notice("Payment sent back", $"{order.Number}: {Mailer.Rupees(news.Amount)} arrived but doesn’t belong to an open order, so it goes back.", $"#/orders/{order.Id}");
        var refund = new Refund { PaymentId = payment.Id, OrderId = orderId, Amount = news.Amount, Reason = right ? "The order was no longer open" : "The amount was wrong", By = "shop", CreatedAt = clock.GetUtcNow() };
        db.Refunds.Add(refund);
        await db.SaveChangesAsync(cancellationToken);
        return refund.Id;
    }

    /// <summary>Gives money back, all or a part. Never more than was paid.</summary>
    public async Task<Refund> RefundAsync(Guid orderId, decimal amount, string reason, string by, CancellationToken cancellationToken = default)
    {
        amount = PriceCalculator.Round(amount);
        var refund = await db.InTransactionAsync(async () =>
        {
            var order = await db.LockOrderAsync(orderId, cancellationToken);
            if (reason.Trim().Length == 0)
            {
                throw new ShopRuleException("Write why the money goes back.", "reason");
            }

            var payments = await db.Payments.Include(p => p.Refunds).Where(p => p.OrderId == orderId && p.ProviderPaymentId != null).ToListAsync(cancellationToken);
            var open = payments.Select(p => (Payment: p, Left: p.Amount - p.Refunds.Where(r => r.Status != RefundStatus.Failed).Sum(r => r.Amount))).Where(p => p.Left > 0).ToList();
            var from = open.Find(p => p.Left >= amount);
            if (amount <= 0 || from.Payment is null)
            {
                throw new ShopRuleException(open.Count == 0 ? "There is no money to give back." : $"At most {Mailer.Rupees(open.Max(p => p.Left))} can go back.", "amount");
            }

            var made = new Refund { PaymentId = from.Payment.Id, OrderId = order.Id, Amount = amount, Reason = ShopDb.Short(reason), By = by, CreatedAt = clock.GetUtcNow() };
            db.Refunds.Add(made);
            log.Audit(by, "Refund", order.Number, $"{Mailer.Rupees(amount)}: {reason}");
            await db.SaveChangesAsync(cancellationToken);
            return made;
        }, cancellationToken);
        await SendRefundAsync(refund.Id, cancellationToken);
        return await db.Refunds.AsNoTracking().FirstAsync(r => r.Id == refund.Id, cancellationToken);
    }

    /// <summary>Cancels an order and gives all its money back.</summary>
    public async Task CancelAsync(Guid orderId, string by, string reason, bool byCustomer, CancellationToken cancellationToken = default)
    {
        var back = await orders.CancelAsync(orderId, by, reason, byCustomer, cancellationToken);
        if (back > 0)
        {
            await RefundAsync(orderId, back, reason, by, cancellationToken);
        }
    }

    /// <summary>Sends a saved refund to Razorpay. Without a clear answer it stays waiting and the worker sends it again
    /// with the same key, so the customer never gets it twice.</summary>
    private async Task SendRefundAsync(Guid refundId, CancellationToken cancellationToken)
    {
        var refund = await db.Refunds.AsNoTracking().Include(r => r.Payment).FirstAsync(r => r.Id == refundId, cancellationToken);
        try
        {
            await ApplyRefundAsync(refund.Id, await gateway.RefundAsync(refund.Payment!.ProviderPaymentId!, refund.Amount, refund.Id.ToString("N"), cancellationToken), cancellationToken);
        }
        catch (IntegrationException ex)
        {
            await db.InTransactionAsync(async () =>
            {
                await db.LockOrderAsync(refund.OrderId, cancellationToken);
                var row = await db.Refunds.FirstAsync(r => r.Id == refundId, cancellationToken);
                await db.Entry(row).ReloadAsync(cancellationToken);
                if (row.Status == RefundStatus.Waiting)
                {
                    (row.Error, row.Status) = (ShopDb.Short(ex.Message), ex.Passing ? RefundStatus.Waiting : RefundStatus.Failed);
                    if (!ex.Passing)
                    {
                        log.Notice("Refund failed", $"{Mailer.Rupees(row.Amount)} didn’t go back: {ex.Message}", $"#/orders/{row.OrderId}");
                    }
                }
            }, cancellationToken);
        }
        catch (ShopRuleException ex)
        {
            logger.LogWarning("Refund {Refund} waits: {Reason}", refundId, ex.Message); // Razorpay is switched off just now.
        }
    }

    private Task ApplyRefundAsync(Guid refundId, GatewayRefund news, CancellationToken cancellationToken) => db.InTransactionAsync(async () =>
    {
        var orderId = await db.Refunds.Where(r => r.Id == refundId).Select(r => r.OrderId).FirstAsync(cancellationToken);
        var order = await db.LockOrderAsync(orderId, cancellationToken);
        var refund = await db.Refunds.Include(r => r.Payment).FirstAsync(r => r.Id == refundId, cancellationToken);
        await db.Entry(refund).ReloadAsync(cancellationToken);
        await db.Entry(refund.Payment!).ReloadAsync(cancellationToken);
        if (refund.Status is RefundStatus.Processed or RefundStatus.Failed)
        {
            return;
        }

        refund.ProviderRefundId ??= news.Id;
        refund.Error = null;
        if (news.Status == "failed")
        {
            refund.Status = RefundStatus.Failed;
            log.Notice("Refund failed", $"{order.Number}: {Mailer.Rupees(refund.Amount)} didn’t go back. Look at it in Razorpay.", $"#/orders/{order.Id}");
            return;
        }

        if (news.Status != "processed")
        {
            refund.Status = RefundStatus.Pending;
            return;
        }

        (refund.Status, refund.ProcessedAt) = (RefundStatus.Processed, clock.GetUtcNow());
        var payment = refund.Payment!;
        payment.Refunded += refund.Amount;
        payment.Status = payment.Refunded >= payment.Amount ? PaymentStatus.Refunded : PaymentStatus.PartiallyRefunded;

        // Money that never counted for the order (paid twice, or too late) doesn't change the order.
        if (order.Paid - order.Refunded >= refund.Amount && refund.Reason is not ("The order was no longer open" or "The amount was wrong"))
        {
            order.Refunded += refund.Amount;
            var to = order.Refunded >= order.Paid ? OrderStatus.Refunded : OrderStatus.PartiallyRefunded;
            if (OrderStatusRules.CanMove(order.Status, to))
            {
                order.MoveTo(to, refund.By, $"{Mailer.Rupees(refund.Amount)} sent back", clock.GetUtcNow());
            }

            await invoices.CreditAsync(order, refund, cancellationToken);
        }

        await mailer.OrderAsync("refund", order, new Dictionary<string, string> { ["amount"] = Mailer.Rupees(refund.Amount) }, cancellationToken);
    }, cancellationToken);

    /// <summary>Takes a webhook in: checks the signature over the exact bytes, saves it once, and works on it. A failure
    /// is tried again by the worker. Returns false when the signature is wrong.</summary>
    public async Task<bool> WebhookAsync(byte[] body, string signature, string? eventId, CancellationToken cancellationToken = default)
    {
        var values = await integrations.GetAsync(IntegrationStore.Razorpay, cancellationToken);
        if (!RazorpayGateway.SignatureFits(body, signature, values["WebhookSecret"]))
        {
            return false;
        }

        var text = Encoding.UTF8.GetString(body);
        using var json = JsonDocument.Parse(text);
        var id = eventId is { Length: > 0 and <= 200 } ? eventId : Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(body));
        var saved = new WebhookEvent { Source = IntegrationStore.Razorpay, EventId = id, Type = ShopDb.Short(json.RootElement.At("event").Text(), 100), ProtectedPayload = Protector.Protect(text), ReceivedAt = clock.GetUtcNow() };
        db.WebhookEvents.Add(saved);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            return true; // Seen before.
        }

        await integrations.NoteWebhookAsync(IntegrationStore.Razorpay, cancellationToken);
        await WorkOnAsync(saved.Id, cancellationToken);
        return true;
    }

    /// <summary>Works on one saved webhook.</summary>
    public async Task WorkOnAsync(Guid webhookId, CancellationToken cancellationToken = default)
    {
        db.ChangeTracker.Clear();
        var row = await db.WebhookEvents.AsNoTracking().FirstAsync(w => w.Id == webhookId, cancellationToken);
        var (status, error) = (WebhookStatus.Processed, (string?)null);
        try
        {
            using var json = JsonDocument.Parse(Protector.Unprotect(row.ProtectedPayload));
            status = await HandleAsync(row.Type, json.RootElement, cancellationToken) ? WebhookStatus.Processed : WebhookStatus.Ignored;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Webhook {Id} ({Type}) failed", row.Id, row.Type);
            (status, error) = (WebhookStatus.Failed, ShopDb.Short(ex is ShopRuleException or IntegrationException ? ex.Message : ex.GetType().Name));
        }

        db.ChangeTracker.Clear();
        await db.WebhookEvents.Where(w => w.Id == webhookId).ExecuteUpdateAsync(s => s
            .SetProperty(w => w.Status, status).SetProperty(w => w.Error, error).SetProperty(w => w.Attempts, w => w.Attempts + 1)
            .SetProperty(w => w.ProcessedAt, clock.GetUtcNow()), cancellationToken);
    }

    private async Task<bool> HandleAsync(string type, JsonElement json, CancellationToken cancellationToken)
    {
        switch (type)
        {
            case "payment.authorized" or "payment.captured" or "payment.failed" or "order.paid":
                // Messages can be late or in the wrong order, so the message only says where to look: Razorpay is asked anew.
                return json.At("payload", "payment", "entity", "id").Text() is { } id && await ApplyAsync(await gateway.GetPaymentAsync(id, cancellationToken), cancellationToken);
            case "refund.created" or "refund.processed" or "refund.failed" or "refund.speed_changed":
                var news = RazorpayGateway.ReadRefund(json.At("payload", "refund", "entity"));
                var key = json.At("payload", "refund", "entity", "receipt").Text();
                var refund = await db.Refunds.AsNoTracking().FirstOrDefaultAsync(r => r.ProviderRefundId == news.Id, cancellationToken)
                    ?? (Guid.TryParse(key, out var ours) ? await db.Refunds.AsNoTracking().FirstOrDefaultAsync(r => r.Id == ours, cancellationToken) : null);
                if (refund is null)
                {
                    if (await db.Payments.AsNoTracking().Include(p => p.Order).FirstOrDefaultAsync(p => p.ProviderPaymentId == news.PaymentId, cancellationToken) is { } payment && type == "refund.processed")
                    {
                        log.Notice("Refund made in Razorpay", $"{payment.Order!.Number}: {Mailer.Rupees(news.Amount)} was sent back on Razorpay’s own page. The shop’s books don’t have it.", $"#/orders/{payment.OrderId}");
                        await db.SaveChangesAsync(cancellationToken);
                    }

                    return false;
                }

                await ApplyRefundAsync(refund.Id, await gateway.GetRefundAsync(news.Id, cancellationToken), cancellationToken);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Asks Razorpay about everything that isn't settled: payments whose news never arrived, and refunds on their way.</summary>
    public async Task ReconcileAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var open = await db.Payments.AsNoTracking().Where(p => p.ProviderPaymentId == null && p.CreatedAt > now.AddDays(-3) && p.CreatedAt < now.AddMinutes(-2))
            .OrderBy(p => p.CreatedAt).Select(p => p.ProviderOrderId).Take(100).ToListAsync(cancellationToken);
        foreach (var id in open)
        {
            await QuietlyAsync(() => AskAsync(id, cancellationToken), "payments of " + id);
        }

        var refunds = await db.Refunds.AsNoTracking().Where(r => (r.Status == RefundStatus.Waiting && r.CreatedAt < now.AddMinutes(-2)) || (r.Status == RefundStatus.Pending && r.CreatedAt > now.AddDays(-30)))
            .OrderBy(r => r.CreatedAt).Take(100).ToListAsync(cancellationToken);
        foreach (var refund in refunds)
        {
            await QuietlyAsync(async () =>
            {
                if (refund.ProviderRefundId is { } id)
                {
                    await ApplyRefundAsync(refund.Id, await gateway.GetRefundAsync(id, cancellationToken), cancellationToken);
                }
                else
                {
                    await SendRefundAsync(refund.Id, cancellationToken);
                }
            }, "refund " + refund.Id);
        }
    }

    /// <summary>Gives the kept stock of unpaid orders free, after asking Razorpay once more whether money came.</summary>
    public async Task ExpireAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var late = await db.Orders.AsNoTracking().Where(o => o.Status == OrderStatus.PendingPayment && o.ExpiresAt < now).Select(o => o.Id).Take(200).ToListAsync(cancellationToken);
        foreach (var id in late)
        {
            foreach (var asked in await db.Payments.AsNoTracking().Where(p => p.OrderId == id && p.ProviderPaymentId == null).Select(p => p.ProviderOrderId).ToListAsync(cancellationToken))
            {
                await QuietlyAsync(() => AskAsync(asked, cancellationToken), "payments of " + asked);
            }

            await QuietlyAsync(async () =>
            {
                if (await db.Orders.AsNoTracking().AnyAsync(o => o.Id == id && o.Status == OrderStatus.PendingPayment, cancellationToken))
                {
                    await orders.CancelAsync(id, "shop", OrderService.Expired, byCustomer: false, cancellationToken);
                }
            }, "expired order " + id);
        }
    }

    private async Task AskAsync(string providerOrderId, CancellationToken cancellationToken)
    {
        // A payment that worked comes first, so an earlier failed try doesn't send a worrying email.
        foreach (var payment in (await gateway.GetOrderPaymentsAsync(providerOrderId, cancellationToken)).OrderBy(p => p.Status == "failed"))
        {
            await ApplyAsync(payment, cancellationToken);
        }
    }

    // One order's trouble must not stop the others.
    private async Task QuietlyAsync(Func<Task> work, string what)
    {
        try
        {
            await work();
        }
        catch (Exception ex) when (ex is IntegrationException or ShopRuleException or DbUpdateException)
        {
            logger.LogWarning("The shop couldn't settle {What}: {Reason}", what, ex.Message);
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }
}
