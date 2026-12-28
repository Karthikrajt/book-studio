using System.Net;
using System.Text;
using BookStudio.Core.Shop;
using BookStudio.Infrastructure.Shop;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Shop;

public sealed class ShopShippingTests(ShopWorld shop) : IClassFixture<ShopWorld>
{
    private Task<T> ShipAsync<T>(Func<ShippingService, Task<T>> work) => shop.RunAsync(sp => work(sp.GetRequiredService<ShippingService>()));
    private Task ShipAsync(Func<ShippingService, Task> work) => shop.RunAsync(sp => work(sp.GetRequiredService<ShippingService>()));
    private Task<Shipment> ParcelAsync(Guid id) => shop.DbAsync(db => db.Shipments.AsNoTracking().Include(s => s.Events).FirstAsync(s => s.Id == id));

    private async Task<ParcelInput> InputAsync(string provider = IntegrationStore.Shiprocket) => new(provider, await shop.DbAsync(ShopWorld.WarehouseAsync), null, 400, 22, 16, 3, null, provider == "manual" ? "India Post" : null, provider == "manual" ? "EE" + Guid.NewGuid().ToString("N")[..8] : null, null, null, false);

    [Fact]
    public async Task A_parcel_goes_from_label_to_door_and_the_order_follows()
    {
        var order = await shop.PaidOrderAsync(await shop.ProductAsync());
        var input = await InputAsync();
        var id = await ShipAsync(s => s.CreateAsync(order.Id, input, "admin"));
        await ShipAsync(s => s.AwbAsync(id, "7"));
        await ShipAsync(s => s.LabelAsync(id));
        await ShipAsync(s => s.PickupAsync(id, shop.Services.Clock.GetUtcNow().AddDays(1)));
        var parcel = await ParcelAsync(id);
        Assert.Equal((ShipmentStatus.PickupScheduled, "https://courier.test/label.pdf"), (parcel.Status, parcel.LabelUrl));

        var at = shop.Services.Clock.GetUtcNow();
        TrackingNews[] news = [new(ShipmentStatus.Shipped, "Picked up", "Chennai", at), new(ShipmentStatus.OutForDelivery, "Out", "Town", at.AddHours(1))];
        await ShipAsync(s => s.ApplyAsync(id, news));
        await ShipAsync(s => s.ApplyAsync(id, news)); // The same news again.
        Assert.Equal((2, OrderStatus.Shipped), ((await ParcelAsync(id)).Events.Count, (await shop.ReadAsync(order.Id)).Status));
        await ShipAsync(s => s.ApplyAsync(id, [new(ShipmentStatus.Delivered, "Delivered", "Town", at.AddHours(2)), new(ShipmentStatus.InTransit, "Late news", "Hub", at.AddMinutes(30))]));
        Assert.Equal((ShipmentStatus.Delivered, OrderStatus.Delivered), ((await ParcelAsync(id)).Status, (await shop.ReadAsync(order.Id)).Status));
        var emails = await shop.DbAsync(db => db.Emails.Where(e => e.OrderId == order.Id).GroupBy(e => e.Template).Select(g => new { g.Key, Count = g.Count() }).ToListAsync());
        Assert.All(emails, e => Assert.Equal(1, e.Count));
        Assert.Contains(emails, e => e.Key == "delivered");
    }

    [Fact]
    public async Task Everything_of_an_order_is_sent_once()
    {
        var order = await shop.PaidOrderAsync(await shop.ProductAsync(), 2);
        var input = await InputAsync();
        await ShipAsync(s => s.CreateAsync(order.Id, input with { Items = [new(order.Items[0].Id, 1)] }, "admin"));
        await ShipAsync(s => s.CreateAsync(order.Id, input, "admin"));
        await Assert.ThrowsAsync<ShopRuleException>(() => ShipAsync(s => s.CreateAsync(order.Id, input, "admin")));
    }

    [Fact]
    public async Task Unpaid_orders_and_orders_of_files_get_no_parcel()
    {
        var input = await InputAsync();
        var unpaid = await shop.OrderAsync(await shop.ProductAsync());
        await Assert.ThrowsAsync<ShopRuleException>(() => ShipAsync(s => s.CreateAsync(unpaid.Id, input, "admin")));
        var files = await shop.PaidOrderAsync(await shop.ProductAsync(digital: true));
        await Assert.ThrowsAsync<ShopRuleException>(() => ShipAsync(s => s.CreateAsync(files.Id, input, "admin")));
    }

    [Fact]
    public async Task A_courier_that_does_not_answer_leaves_a_parcel_to_try_again()
    {
        var order = await shop.PaidOrderAsync(await shop.ProductAsync());
        var input = await InputAsync();
        shop.Courier.Fail = "No answer";
        try
        {
            await Assert.ThrowsAsync<IntegrationException>(() => ShipAsync(s => s.CreateAsync(order.Id, input, "admin")));
        }
        finally
        {
            shop.Courier.Fail = null;
        }

        var parcel = await shop.DbAsync(db => db.Shipments.AsNoTracking().SingleAsync(s => s.OrderId == order.Id));
        Assert.Equal((ShipmentStatus.Pending, "No answer"), (parcel.Status, parcel.LastError));
        await ShipAsync(s => s.SendAsync(parcel.Id));
        Assert.Equal((ShipmentStatus.ShipmentCreated, null), ((await ParcelAsync(parcel.Id)).Status, (await ParcelAsync(parcel.Id)).LastError));
    }

    [Fact]
    public async Task A_parcel_that_comes_back_puts_its_things_on_the_shelf()
    {
        var variant = await shop.ProductAsync(stock: 4);
        var order = await shop.PaidOrderAsync(variant, 2);
        var input = await InputAsync(ManualProvider.Manual);
        var id = await ShipAsync(s => s.CreateAsync(order.Id, input, "admin"));
        await ShipAsync(s => s.SayAsync(id, ShipmentStatus.Shipped));
        await Assert.ThrowsAsync<ShopRuleException>(() => shop.RunAsync(sp => sp.GetRequiredService<PaymentService>().CancelAsync(order.Id, "admin", "Too late", false)));
        await ShipAsync(s => s.SayAsync(id, ShipmentStatus.RtoDelivered));
        Assert.Equal((OrderStatus.Returned, 4), ((await shop.ReadAsync(order.Id)).Status, (await shop.StockAsync(variant)).OnHand));
    }

    [Fact]
    public async Task Courier_messages_need_the_token_and_count_once()
    {
        var order = await shop.PaidOrderAsync(await shop.ProductAsync());
        var input = await InputAsync();
        var id = await ShipAsync(s => s.CreateAsync(order.Id, input, "admin"));
        await ShipAsync(s => s.AwbAsync(id, null));
        var awb = (await ParcelAsync(id)).Awb;
        var body = Encoding.UTF8.GetBytes($$"""{"awb":"{{awb}}","current_status":"IN TRANSIT","current_timestamp":"23 12 2026 15:40:19","scans":[{"location":"Hub"}]}""");
        Assert.False(await ShipAsync(s => s.WebhookAsync(IntegrationStore.Shiprocket, body, "wrong")));
        Assert.True(await ShipAsync(s => s.WebhookAsync(IntegrationStore.Shiprocket, body, ShopWorld.CourierToken)));
        Assert.True(await ShipAsync(s => s.WebhookAsync(IntegrationStore.Shiprocket, body, ShopWorld.CourierToken)));
        var parcel = await ParcelAsync(id);
        Assert.Equal((ShipmentStatus.InTransit, 1), (parcel.Status, parcel.Events.Count));
        Assert.Equal(new DateTimeOffset(2026, 12, 23, 10, 10, 19, TimeSpan.Zero), parcel.Events[0].At); // Indian time
    }

    [Fact]
    public async Task Live_prices_fall_back_to_the_fixed_charge()
    {
        var variant = await shop.ProductAsync();
        await shop.RunAsync(async sp =>
        {
            var settings = sp.GetRequiredService<ShopSettingsStore>();
            var db = sp.GetRequiredService<ShopDbContext>();
            await db.Warehouses.ExecuteUpdateAsync(s => s.SetProperty(w => w.Pin, "600001"));
            var store = ShopWorld.OpenStore();
            store.LiveRatesFrom = IntegrationStore.Shiprocket;
            await settings.SaveAsync(store);
            try
            {
                var checkout = sp.GetRequiredService<CheckoutService>();
                var request = ShopWorld.Request("a@b.test", new CartLine(variant, 1));
                Assert.Equal([45m, 81m], (await checkout.QuoteAsync(request, null)).DeliveryOptions.Select(o => o.Price));
                shop.Courier.Fail = "down";
                Assert.Equal([50m], (await checkout.QuoteAsync(request, null)).DeliveryOptions.Select(o => o.Price));
                store.NoDeliveryStates = [request.Address!.StateCode];
                await settings.SaveAsync(store);
                var refused = await checkout.QuoteAsync(request, null);
                Assert.Empty(refused.DeliveryOptions);
                Assert.Contains(refused.Problems, p => p.StartsWith("Sorry, we don't deliver to ", StringComparison.Ordinal));
            }
            finally
            {
                shop.Courier.Fail = null;
                await settings.SaveAsync(ShopWorld.OpenStore());
            }
        });
    }

    [Fact]
    public async Task Shiprocket_signs_in_once_and_sends_what_its_documents_ask_for()
    {
        var web = new FakeWeb(r => r.Path switch
        {
            "/v1/external/auth/login" => """{"token":"abc"}""",
            "/v1/external/orders/create/adhoc" => """{"order_id":11,"shipment_id":22,"status":"NEW"}""",
            "/v1/external/courier/assign/awb" => """{"awb_assign_status":1,"response":{"data":{"awb_code":"999","courier_name":"Quick","freight_charges":61.5}}}""",
            _ => """{"message":"no"}""",
        });
        await shop.RunAsync(async sp =>
        {
            var courier = new ShiprocketProvider(new HttpClient(web), sp.GetRequiredService<IntegrationStore>(), sp.GetRequiredService<IConfiguration>(), TimeProvider.System);
            var shipment = new Shipment { WeightGrams = 250, LengthCm = 20, WidthCm = 15, HeightCm = 2, Items = [new ShipmentItem { Quantity = 1, OrderItem = new OrderItem { Name = "Book", Sku = "S", UnitPrice = 90 } }] };
            var made = await courier.CreateAsync(new ParcelRequest(shipment, new Order { Address = ShopWorld.Home(), Email = "a@b.test" }, new Warehouse { ShiprocketPickup = "Home" }, new StoreSettings()));
            Assert.Equal(("11", "22"), (made.ProviderOrderId, made.ProviderShipmentId));
            (shipment.ProviderShipmentId, shipment.CourierId) = ("22", "7");
            Assert.Equal(("999", 61.5m), ((await courier.AwbAsync(shipment)).Awb, (await courier.AwbAsync(shipment)).Cost));
            var refused = await Assert.ThrowsAsync<IntegrationException>(() => courier.LabelAsync(shipment));
            Assert.False(refused.Passing);
        });
        Assert.Single(web.Seen, r => r.Path.EndsWith("login", StringComparison.Ordinal));
        Assert.Contains("\"weight\":0.25", web.Seen.First(r => r.Path.EndsWith("adhoc", StringComparison.Ordinal)).Body);
        Assert.All(web.Seen.Skip(1), r => Assert.Equal("Bearer abc", r.Authorization));
    }

    [Fact]
    public async Task Delhivery_gets_its_token_and_test_mode_uses_the_test_server()
    {
        var web = new FakeWeb(r => r.Path.Contains("create", StringComparison.Ordinal) ? """{"success":true,"upload_wbn":"U1","packages":[{"status":"Success","waybill":"W1"}]}"""
            : r.Path.Contains("pin-codes", StringComparison.Ordinal) ? """{"delivery_codes":[{"postal_code":{"pre_paid":"Y"}}]}""" : """[{"total_amount":72.4}]""");
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Shop:delhivery:Enabled"] = "true", ["Shop:delhivery:Token"] = "tok", ["Shop:delhivery:ClientName"] = "ME" }).Build();
        await shop.RunAsync(async sp =>
        {
            var store = new IntegrationStore(sp.GetRequiredService<ShopDbContext>(), sp.GetRequiredService<IDataProtectionProvider>(), configuration, TimeProvider.System);
            var courier = new DelhiveryProvider(new HttpClient(web), store, configuration, TimeProvider.System);
            Assert.Equal(72.4m, (await courier.RatesAsync(new RateQuestion("600001", "600042", 300, 20, 15, 2, 100))).Single().Price);
            var shipment = new Shipment { WeightGrams = 250, Items = [new ShipmentItem { Quantity = 1, OrderItem = new OrderItem { Name = "Book & pens" } }] };
            Assert.Equal("W1", (await courier.CreateAsync(new ParcelRequest(shipment, new Order { Address = ShopWorld.Home() }, new Warehouse { DelhiveryPickup = "Home" }, new StoreSettings()))).Awb);
        });
        Assert.All(web.Seen, r => Assert.Equal(("Token tok", "staging-express.delhivery.com"), (r.Authorization, r.Host)));
        Assert.StartsWith("format=json&data=", web.Seen[^1].Body);
        Assert.DoesNotContain("%26", web.Seen[^1].Body); // Delhivery refuses "&" inside the data.
    }

    private sealed record Seen(string Host, string Path, string Body, string? Authorization);

    private sealed class FakeWeb(Func<Seen, string> answer) : HttpMessageHandler
    {
        public List<Seen> Seen { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var seen = new Seen(request.RequestUri!.Host, request.RequestUri.AbsolutePath, request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken), request.Headers.Authorization?.ToString());
            Seen.Add(seen);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answer(seen), Encoding.UTF8, "application/json") };
        }
    }
}
