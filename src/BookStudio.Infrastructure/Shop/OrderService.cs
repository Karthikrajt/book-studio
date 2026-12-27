using BookStudio.Core.Shop;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Shop;

/// <summary>Everything that happens to an order after it was made. All status changes go through
/// <see cref="Order.MoveTo"/>, under a lock on the order.</summary>
public sealed class OrderService(ShopDbContext db, StockService stock, InvoiceService invoices, ShopSettingsStore settings, Mailer mailer, ShopLog log, TimeProvider clock)
{
    public const string Expired = "expired";

    /// <summary>The money for an order is in: takes the stock, makes the invoice and tells everybody. Call it inside a
    /// transaction with the order locked.</summary>
    public async Task ConfirmAsync(Order order, string? paymentNumber, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        if (order.Status == OrderStatus.Cancelled)
        {
            // The time to pay had run out and the pieces were given free. Throws when they have been sold since.
            await stock.ReserveAsync(order, cancellationToken);
            await db.CouponUses.Where(c => c.OrderId == order.Id).ExecuteUpdateAsync(s => s.SetProperty(c => c.Cancelled, false), cancellationToken);
            order.CancelReason = null;
        }

        await stock.CommitAsync(order, cancellationToken);
        order.MoveTo(OrderStatus.Confirmed, "shop", paymentNumber is null ? "Nothing to pay" : "Payment received", now);
        await invoices.IssueAsync(order, cancellationToken);
        await mailer.OrderAsync("order-confirmed", order, cancellationToken: cancellationToken);
        if (paymentNumber is not null)
        {
            await mailer.OrderAsync("payment-receipt", order, new Dictionary<string, string> { ["payment"] = paymentNumber }, cancellationToken);
        }

        log.Notice("New order", $"{order.Number}: {Mailer.Rupees(order.Total)} from {order.Address.Name}.", $"#/orders/{order.Id}");
        await mailer.TeamAsync(Permissions.OrdersEdit, $"New order {order.Number}", $"{order.Address.Name} ordered for {Mailer.Rupees(order.Total)}.", $"#/orders/{order.Id}", cancellationToken);
        if (!order.NeedsDelivery)
        {
            order.MoveTo(OrderStatus.Delivered, "shop", "The files are ready to download", now);
        }

        if (order.UserId is { } buyer)
        {
            var bought = order.Items.Select(i => i.VariantId).ToList();
            await db.CartItems.Where(c => c.UserId == buyer && bought.Contains(c.VariantId)).ExecuteDeleteAsync(cancellationToken);
        }

        if (order.EnquiryId is { } enquiry)
        {
            await db.Enquiries.Where(e => e.Id == enquiry).ExecuteUpdateAsync(s => s.SetProperty(e => e.Status, EnquiryStatus.Accepted), cancellationToken);
        }
    }

    /// <summary>The team moves an order on by hand. Money, returns and couriers have their own ways.</summary>
    public Task MoveAsync(Guid orderId, OrderStatus to, string by, string? note, CancellationToken cancellationToken = default) => db.InTransactionAsync(async () =>
    {
        if (to is not (OrderStatus.Processing or OrderStatus.Packed or OrderStatus.Shipped or OrderStatus.Delivered))
        {
            throw new ShopRuleException("Use the button for payments, cancelling or returns instead.");
        }

        var order = await db.LockOrderAsync(orderId, cancellationToken);
        order.MoveTo(to, by, note, clock.GetUtcNow());
        if (to is OrderStatus.Shipped or OrderStatus.Delivered)
        {
            await mailer.OrderAsync(to == OrderStatus.Shipped ? "shipped" : "delivered", order, new Dictionary<string, string> { ["courier"] = "our courier", ["awb"] = "" }, cancellationToken);
        }
    }, cancellationToken);

    /// <summary>Walks an order forward to where its parcel already is.</summary>
    public void Follow(Order order, OrderStatus to, string by, string note)
    {
        OrderStatus[] way = [OrderStatus.Confirmed, OrderStatus.Packed, OrderStatus.Shipped, OrderStatus.Delivered];
        var from = order.Status == OrderStatus.Processing ? 0 : Array.IndexOf(way, order.Status);
        for (var i = from + 1; from >= 0 && i <= Array.IndexOf(way, to); i++)
        {
            order.MoveTo(way[i], by, note, clock.GetUtcNow());
        }
    }

    /// <summary>Cancels an order: gives the stock back and frees the coupon. Returns how much money has to go back.</summary>
    public Task<decimal> CancelAsync(Guid orderId, string by, string reason, bool byCustomer, CancellationToken cancellationToken = default) => db.InTransactionAsync(async () =>
    {
        var order = await db.LockOrderAsync(orderId, cancellationToken);
        if (byCustomer && !OrderStatusRules.CustomerMayCancel(order.Status))
        {
            throw new ShopRuleException("This order can't be cancelled any more. You can ask for a return when it arrives.");
        }

        if (await db.Shipments.AnyAsync(s => s.OrderId == orderId && !s.IsReturn && s.Status != ShipmentStatus.Cancelled && s.Status != ShipmentStatus.Pending, cancellationToken))
        {
            throw new ShopRuleException("Cancel the parcel at the courier first.");
        }

        var paid = order.Status != OrderStatus.PendingPayment;
        order.MoveTo(OrderStatus.Cancelled, by, reason, clock.GetUtcNow());
        order.CancelReason = reason;
        if (paid)
        {
            await stock.PutBackAsync(order, StockMoveType.CancelledSale, null, by, cancellationToken);
        }
        else
        {
            await stock.ReleaseAsync(order, cancellationToken);
        }

        await db.CouponUses.Where(c => c.OrderId == order.Id).ExecuteUpdateAsync(s => s.SetProperty(c => c.Cancelled, true), cancellationToken);
        var back = order.Paid - order.Refunded;
        if (reason != Expired)
        {
            await mailer.OrderAsync("order-cancelled", order, new Dictionary<string, string> { ["note"] = back > 0 ? $"We send {Mailer.Rupees(back)} back the way you paid." : "You paid nothing." }, cancellationToken);
        }

        return back;
    }, cancellationToken);

    public Task AskReturnAsync(Guid orderId, string reason, CancellationToken cancellationToken = default) => db.InTransactionAsync(async () =>
    {
        var order = await db.LockOrderAsync(orderId, cancellationToken);
        var store = await settings.GetAsync(cancellationToken);
        if (!order.NeedsDelivery)
        {
            throw new ShopRuleException("Files can't be sent back. Write to us if something is wrong with yours.");
        }

        if (reason.Trim().Length < 5)
        {
            throw new ShopRuleException("Please tell us in a few words what is wrong.", "reason");
        }

        if (store.ReturnDays > 0 && order.DeliveredAt is { } delivered && clock.GetUtcNow() > delivered.AddDays(store.ReturnDays))
        {
            throw new ShopRuleException($"The {store.ReturnDays} days for a return are over. If your things were damaged or wrong, please write to us: your legal rights stay.");
        }

        order.MoveTo(OrderStatus.ReturnRequested, "customer", ShopDb.Short(reason), clock.GetUtcNow());
        db.Returns.Add(new ReturnRequest { OrderId = order.Id, Reason = ShopDb.Short(reason, 1000), CreatedAt = clock.GetUtcNow() });
        log.Notice("Return request", $"{order.Number}: {ShopDb.Short(reason, 200)}", $"#/orders/{order.Id}");
        await mailer.TeamAsync(Permissions.OrdersEdit, $"Return request for {order.Number}", reason, $"#/orders/{order.Id}", cancellationToken);
    }, cancellationToken);

    public Task AnswerReturnAsync(Guid returnId, bool approve, string answer, string by, CancellationToken cancellationToken = default) => db.InTransactionAsync(async () =>
    {
        var (request, order) = await LockReturnAsync(returnId, ReturnStatus.Requested, cancellationToken);
        (request.Status, request.Answer, request.DecidedBy, request.DecidedAt) = (approve ? ReturnStatus.Approved : ReturnStatus.Rejected, answer, by, clock.GetUtcNow());
        if (!approve)
        {
            if (answer.Trim().Length == 0)
            {
                throw new ShopRuleException("Tell the customer why.", "answer");
            }

            order.MoveTo(OrderStatus.Delivered, by, "Return turned down", clock.GetUtcNow());
        }

        await mailer.OrderAsync("return-status", order, new Dictionary<string, string> { ["note"] = (approve ? "Your return is approved. " : "We can’t take this back. ") + answer }, cancellationToken);
    }, cancellationToken);

    /// <summary>The goods are back. Good pieces go on the shelf again, broken ones are counted apart. The refund is a
    /// step of its own, by someone who may send money.</summary>
    public Task ReceiveReturnAsync(Guid returnId, IReadOnlyDictionary<Guid, int> damaged, string by, CancellationToken cancellationToken = default) => db.InTransactionAsync(async () =>
    {
        var (request, order) = await LockReturnAsync(returnId, ReturnStatus.Approved, cancellationToken);
        request.Status = ReturnStatus.Received;
        order.MoveTo(OrderStatus.Returned, by, "The goods came back", clock.GetUtcNow());
        await stock.PutBackAsync(order, StockMoveType.Returned, damaged, by, cancellationToken);
        await mailer.OrderAsync("return-status", order, new Dictionary<string, string> { ["note"] = "Your things are back with us. We look at them and write to you about your money." }, cancellationToken);
    }, cancellationToken);

    /// <summary>The courier brought the parcel back undelivered.</summary>
    public async Task CameBackAsync(Order order, string by, CancellationToken cancellationToken = default)
    {
        if (order.Status == OrderStatus.Shipped)
        {
            order.MoveTo(OrderStatus.Returned, by, "The courier brought it back", clock.GetUtcNow());
            await stock.PutBackAsync(order, StockMoveType.Returned, null, by, cancellationToken);
            log.Notice("Parcel came back", $"{order.Number} couldn’t be delivered. Decide about a refund or send it again.", $"#/orders/{order.Id}");
        }
    }

    private async Task<(ReturnRequest Request, Order Order)> LockReturnAsync(Guid returnId, ReturnStatus must, CancellationToken cancellationToken)
    {
        var orderId = await db.Returns.Where(r => r.Id == returnId).Select(r => (Guid?)r.OrderId).FirstOrDefaultAsync(cancellationToken) ?? throw new ShopRuleException("There is no such return.");
        var order = await db.LockOrderAsync(orderId, cancellationToken);
        var request = await db.Returns.FirstAsync(r => r.Id == returnId, cancellationToken);
        await db.Entry(request).ReloadAsync(cancellationToken);
        return request.Status == must ? (request, order) : throw new ShopRuleException($"This return is already {request.Status}.");
    }
}
