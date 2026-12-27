using System.Text;
using BookStudio.Core.Shop;
using BookStudio.Infrastructure.Shop;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Shop;

public sealed class ShopPaymentTests(ShopWorld shop) : IClassFixture<ShopWorld>
{
    private Task RunAsync(Func<PaymentService, Task> work) => shop.RunAsync(sp => work(sp.GetRequiredService<PaymentService>()));

    [Fact]
    public async Task The_server_works_out_the_price_and_a_paid_order_gets_an_invoice_and_emails()
    {
        var variant = await shop.ProductAsync(price: 118, tax: 18);
        var order = await shop.PaidOrderAsync(variant, 2);
        Assert.Equal((OrderStatus.Confirmed, 286m, 286m), (order.Status, order.Total, order.Paid)); // 2 × 118 + 50 delivery
        var invoice = await shop.DbAsync(db => db.Invoices.SingleAsync(i => i.OrderId == order.Id));
        Assert.StartsWith("DRA/26-27/", invoice.Number);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(InvoiceService.Pdf(invoice)[..5]));
        var emails = await shop.DbAsync(db => db.Emails.Where(e => e.OrderId == order.Id).Select(e => e.Template).ToListAsync());
        Assert.Equal(["order-confirmed", "payment-receipt"], emails.Order());
    }

    [Fact]
    public async Task A_forged_answer_from_the_browser_pays_nothing()
    {
        var order = await shop.OrderAsync(await shop.ProductAsync());
        await RunAsync(async p =>
        {
            var start = await p.StartAsync(order.Id);
            await Assert.ThrowsAsync<ShopRuleException>(() => p.VerifyAsync(order.Id, start.ProviderOrderId!, "pay_made_up", ShopWorld.Sign("nonsense", ShopWorld.KeySecret)));
        });
        Assert.Equal(OrderStatus.PendingPayment, (await shop.ReadAsync(order.Id)).Status);
    }

    [Fact]
    public async Task Another_orders_payment_cannot_be_used()
    {
        var variant = await shop.ProductAsync();
        var (mine, other) = (await shop.OrderAsync(variant), await shop.OrderAsync(variant));
        await RunAsync(async p =>
        {
            await p.StartAsync(mine.Id);
            var start = await p.StartAsync(other.Id);
            var pay = shop.Gateway.Pay(start.ProviderOrderId!, other.Total);
            await Assert.ThrowsAsync<ShopRuleException>(() => p.VerifyAsync(mine.Id, start.ProviderOrderId!, pay, ShopWorld.Sign($"{start.ProviderOrderId}|{pay}", ShopWorld.KeySecret)));
        });
    }

    [Fact]
    public async Task Ten_webhooks_and_the_browser_at_once_confirm_the_order_once()
    {
        var variant = await shop.ProductAsync(stock: 10);
        var order = await shop.OrderAsync(variant, 2);
        var start = await shop.RunAsync(sp => sp.GetRequiredService<PaymentService>().StartAsync(order.Id));
        var pay = shop.Gateway.Pay(start.ProviderOrderId!, order.Total);
        await Task.WhenAll(Enumerable.Range(0, 10).Select(i => shop.WebhookAsync(i % 2 == 0 ? "payment.captured" : "order.paid", shop.Gateway.Payment(pay), "evt-same-" + (i % 3) + order.Number)));
        Assert.Equal((8, 0), ((await shop.StockAsync(variant)).OnHand, (await shop.StockAsync(variant)).Reserved));
        await shop.DbAsync(async db =>
        {
            Assert.Equal(1, await db.Invoices.CountAsync(i => i.OrderId == order.Id));
            Assert.Equal(0, await db.Refunds.CountAsync(r => r.OrderId == order.Id));
            Assert.Equal(1, await db.Emails.CountAsync(e => e.OrderId == order.Id && e.Template == "order-confirmed"));
            return true;
        });
        Assert.Equal(order.Total, (await shop.ReadAsync(order.Id)).Paid);
    }

    [Fact]
    public async Task A_webhook_with_a_wrong_signature_is_refused_and_not_kept()
    {
        var payment = new GatewayPayment("pay_x", "order_x", "captured", 1, "INR", null, null);
        Assert.False(await shop.WebhookAsync("payment.captured", payment, "evt-forged", "00"));
        Assert.False(await shop.DbAsync(db => db.WebhookEvents.AnyAsync(w => w.EventId == "evt-forged")));
    }

    [Fact]
    public async Task Old_news_of_a_failed_try_does_not_undo_a_payment()
    {
        var order = await shop.OrderAsync(await shop.ProductAsync());
        var start = await shop.RunAsync(sp => sp.GetRequiredService<PaymentService>().StartAsync(order.Id));
        var failed = shop.Gateway.Pay(start.ProviderOrderId!, order.Total, "failed");
        await shop.WebhookAsync("payment.failed", shop.Gateway.Payment(failed));
        Assert.Equal(OrderStatus.PendingPayment, (await shop.ReadAsync(order.Id)).Status);
        var good = shop.Gateway.Pay(start.ProviderOrderId!, order.Total);
        await shop.WebhookAsync("payment.captured", shop.Gateway.Payment(good));
        await shop.WebhookAsync("payment.failed", shop.Gateway.Payment(failed));
        Assert.Equal(OrderStatus.Confirmed, (await shop.ReadAsync(order.Id)).Status);
    }

    [Fact]
    public async Task Paying_twice_sends_the_second_payment_back()
    {
        var order = await shop.PaidOrderAsync(await shop.ProductAsync());
        var provider = await shop.DbAsync(db => db.Payments.Where(p => p.OrderId == order.Id).Select(p => p.ProviderOrderId).FirstAsync());
        await shop.WebhookAsync("payment.captured", shop.Gateway.Payment(shop.Gateway.Pay(provider, order.Total)));
        var after = await shop.ReadAsync(order.Id);
        Assert.Equal((OrderStatus.Confirmed, order.Total, 0m), (after.Status, after.Paid, after.Refunded));
        Assert.Equal(RefundStatus.Processed, await shop.DbAsync(db => db.Refunds.Where(r => r.OrderId == order.Id).Select(r => r.Status).SingleAsync()));
    }

    [Fact]
    public async Task A_wrong_amount_never_confirms_an_order()
    {
        var order = await shop.OrderAsync(await shop.ProductAsync());
        var start = await shop.RunAsync(sp => sp.GetRequiredService<PaymentService>().StartAsync(order.Id));
        await shop.WebhookAsync("payment.captured", shop.Gateway.Payment(shop.Gateway.Pay(start.ProviderOrderId!, 1)));
        Assert.Equal(OrderStatus.PendingPayment, (await shop.ReadAsync(order.Id)).Status);
        Assert.Equal(1, await shop.DbAsync(db => db.Refunds.Where(r => r.OrderId == order.Id).SumAsync(r => r.Amount)));
    }

    [Fact]
    public async Task Unpaid_orders_free_their_stock_and_a_late_payment_is_kept_when_the_things_are_still_there()
    {
        var variant = await shop.ProductAsync(stock: 1);
        var order = await shop.OrderAsync(variant);
        var start = await shop.RunAsync(sp => sp.GetRequiredService<PaymentService>().StartAsync(order.Id));
        await ExpireAsync(order.Id);
        Assert.Equal((OrderStatus.Cancelled, 0), ((await shop.ReadAsync(order.Id)).Status, (await shop.StockAsync(variant)).Reserved));

        await shop.WebhookAsync("payment.captured", shop.Gateway.Payment(shop.Gateway.Pay(start.ProviderOrderId!, order.Total)));
        Assert.Equal((OrderStatus.Confirmed, 0), ((await shop.ReadAsync(order.Id)).Status, (await shop.StockAsync(variant)).OnHand));
    }

    [Fact]
    public async Task A_late_payment_goes_back_when_the_things_were_sold_since()
    {
        var variant = await shop.ProductAsync(stock: 1);
        var late = await shop.OrderAsync(variant);
        var start = await shop.RunAsync(sp => sp.GetRequiredService<PaymentService>().StartAsync(late.Id));
        await ExpireAsync(late.Id);
        await shop.PaidOrderAsync(variant);
        await shop.WebhookAsync("payment.captured", shop.Gateway.Payment(shop.Gateway.Pay(start.ProviderOrderId!, late.Total)));
        Assert.Equal(OrderStatus.Cancelled, (await shop.ReadAsync(late.Id)).Status);
        Assert.Equal((late.Total, RefundStatus.Processed), await shop.DbAsync(async db => { var r = await db.Refunds.SingleAsync(x => x.OrderId == late.Id); return (r.Amount, r.Status); }));
    }

    [Fact]
    public async Task The_worker_finds_a_payment_whose_news_never_arrived()
    {
        var order = await shop.OrderAsync(await shop.ProductAsync());
        var start = await shop.RunAsync(sp => sp.GetRequiredService<PaymentService>().StartAsync(order.Id));
        shop.Gateway.Pay(start.ProviderOrderId!, order.Total, "authorized");
        await ExpireAsync(order.Id); // It asks before it gives the stock away.
        Assert.Equal(OrderStatus.Confirmed, (await shop.ReadAsync(order.Id)).Status);
    }

    [Fact]
    public async Task Refunds_go_back_in_parts_but_never_more_than_was_paid()
    {
        var order = await shop.PaidOrderAsync(await shop.ProductAsync(price: 118, tax: 18), 2);
        await RunAsync(async p =>
        {
            await p.RefundAsync(order.Id, 100, "Part", "admin");
            await Assert.ThrowsAsync<ShopRuleException>(() => p.RefundAsync(order.Id, order.Total, "Too much", "admin"));
        });
        await RunAsync(p => p.RefundAsync(order.Id, order.Total - 100, "Rest", "admin"));
        var after = await shop.ReadAsync(order.Id);
        Assert.Equal(order.Total, after.Refunded);
        var notes = await shop.DbAsync(db => db.Invoices.Where(i => i.OrderId == order.Id && i.Kind == InvoiceKind.CreditNote).ToListAsync());
        Assert.Equal((2, order.Total), (notes.Count, notes.Sum(n => n.Amount)));
        Assert.All(notes, n => Assert.Equal(n.Amount, InvoiceService.Read(n).Lines.Sum(l => l.Total)));
    }

    [Fact]
    public async Task Two_admins_pressing_refund_at_once_send_the_money_once()
    {
        var order = await shop.PaidOrderAsync(await shop.ProductAsync());
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(async _ =>
        {
            try { await RunAsync(p => p.RefundAsync(order.Id, order.Total, "Same", "admin")); return true; }
            catch (ShopRuleException) { return false; }
        }));
        Assert.Equal((1, order.Total), (results.Count(r => r), (await shop.ReadAsync(order.Id)).Refunded));
    }

    [Fact]
    public async Task A_refund_without_an_answer_is_sent_again_with_the_same_key()
    {
        var order = await shop.PaidOrderAsync(await shop.ProductAsync());
        shop.Gateway.RefundAnswer = null;
        var before = shop.Gateway.RefundsMade;
        try
        {
            await RunAsync(p => p.RefundAsync(order.Id, order.Total, "Lost", "admin"));
            Assert.Equal(0, (await shop.ReadAsync(order.Id)).Refunded);
        }
        finally
        {
            shop.Gateway.RefundAnswer = "processed";
        }

        shop.Services.Clock.Advance(TimeSpan.FromMinutes(3));
        await RunAsync(p => p.ReconcileAsync());
        Assert.Equal((order.Total, before + 1), ((await shop.ReadAsync(order.Id)).Refunded, shop.Gateway.RefundsMade));
    }

    [Fact]
    public async Task Invoice_numbers_have_no_gaps_even_when_many_pay_at_once()
    {
        var variant = await shop.ProductAsync(stock: 50);
        var orders = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => shop.OrderAsync(variant)));
        await Task.WhenAll(orders.Select(shop.PayAsync));
        var numbers = (await shop.DbAsync(db => db.Invoices.Where(i => i.Kind == InvoiceKind.Invoice).Select(i => i.Number).ToListAsync())).Select(n => int.Parse(n.Split('/')[^1], System.Globalization.CultureInfo.InvariantCulture)).Order().ToList();
        Assert.Equal(Enumerable.Range(1, numbers.Count), numbers);
    }

    [Fact]
    public async Task The_same_tap_twice_makes_one_order_and_the_last_coupon_is_used_once()
    {
        var variant = await shop.ProductAsync(price: 200);
        var code = "LAST" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        await shop.DbAsync(async db => { db.Coupons.Add(new Coupon { Code = code, Name = code, Kind = DiscountKind.Percent, Value = 10, UsageLimit = 1 }); return await db.SaveChangesAsync(); });
        var request = ShopWorld.Request(ShopWorld.NewEmail(), new CartLine(variant, 1)) with { Coupon = code };
        var twice = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => shop.RunAsync(sp => sp.GetRequiredService<CheckoutService>().PlaceAsync(request, null)).ContinueWith(t => t.IsFaulted ? Guid.Empty : t.Result.Id)));
        Assert.Single(twice.Where(id => id != Guid.Empty).Distinct());
        Assert.Equal(1, await shop.DbAsync(db => db.CouponUses.CountAsync(u => db.Coupons.Any(c => c.Id == u.CouponId && c.Code == code))));
        await Assert.ThrowsAsync<ShopRuleException>(() => shop.RunAsync(sp => sp.GetRequiredService<CheckoutService>().PlaceAsync(ShopWorld.Request(ShopWorld.NewEmail(), new CartLine(variant, 1)) with { Coupon = code }, null)));
    }

    [Fact]
    public async Task Files_are_delivered_at_once_and_cost_no_delivery()
    {
        var pdf = await shop.ProductAsync(price: 60, digital: true);
        var order = await shop.PaidOrderAsync(pdf);
        Assert.Equal((OrderStatus.Delivered, 60m, 0m), (order.Status, order.Total, order.Shipping));

        var book = await shop.ProductAsync(price: 100);
        var quote = await shop.RunAsync(sp => sp.GetRequiredService<CheckoutService>().QuoteAsync(ShopWorld.Request("a@b.test", new CartLine(pdf, 1), new CartLine(book, 1)), null));
        Assert.Equal((210m, 50m, true), (quote.Total, quote.Shipping, quote.NeedsDelivery));
    }

    [Fact]
    public async Task A_return_puts_good_pieces_back_and_counts_broken_ones_apart()
    {
        var variant = await shop.ProductAsync(stock: 5);
        var order = await shop.PaidOrderAsync(variant, 3);
        await shop.RunAsync(async sp =>
        {
            var service = sp.GetRequiredService<OrderService>();
            await Assert.ThrowsAsync<ShopRuleException>(() => service.AskReturnAsync(order.Id, "Not what I wanted"));
            foreach (var to in new[] { OrderStatus.Processing, OrderStatus.Packed, OrderStatus.Shipped, OrderStatus.Delivered }) await service.MoveAsync(order.Id, to, "admin", null);
            await service.AskReturnAsync(order.Id, "One is torn");
            var id = await sp.GetRequiredService<ShopDbContext>().Returns.Where(r => r.OrderId == order.Id).Select(r => r.Id).SingleAsync();
            await service.AnswerReturnAsync(id, true, "Send it back", "admin");
            await service.ReceiveReturnAsync(id, new Dictionary<Guid, int> { [variant] = 1 }, "admin");
        });
        var stock = await shop.StockAsync(variant);
        Assert.Equal((4, 1, OrderStatus.Returned), (stock.OnHand, stock.Damaged, (await shop.ReadAsync(order.Id)).Status));
    }

    // Only this order's time runs out; the clock is shared by all tests of the class.
    private async Task ExpireAsync(Guid order)
    {
        await shop.DbAsync(db => db.Orders.Where(o => o.Id == order).ExecuteUpdateAsync(s => s.SetProperty(o => o.ExpiresAt, shop.Services.Clock.GetUtcNow().AddMinutes(-1))));
        await RunAsync(p => p.ExpireAsync());
    }
}
