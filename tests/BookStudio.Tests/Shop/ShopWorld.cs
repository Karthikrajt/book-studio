using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BookStudio.Core.Shop;
using BookStudio.Infrastructure.Shop;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Shop;

/// <summary>An open shop in a throw-away database, with a pretend payment company and a pretend courier. No test calls a
/// real one.</summary>
public sealed class ShopWorld : IAsyncLifetime
{
    public const string KeySecret = "test-key-secret", WebhookSecret = "test-webhook-secret", CourierToken = "test-courier-token";
    public TestDatabase Database { get; } = new();
    public TestServices Services { get; private set; } = null!;
    public FakeGateway Gateway { get; } = new();
    public FakeCourier Courier { get; } = new();

    public async Task InitializeAsync()
    {
        await Database.InitializeAsync();
        Services = new TestServices(Database, new()
        {
            ["Shop:razorpay:Enabled"] = "true", ["Shop:razorpay:KeyId"] = "rzp_test_abc", ["Shop:razorpay:KeySecret"] = KeySecret, ["Shop:razorpay:WebhookSecret"] = WebhookSecret,
            ["Shop:shiprocket:Enabled"] = "true", ["Shop:shiprocket:Email"] = "api@shop.test", ["Shop:shiprocket:Password"] = "x", ["Shop:shiprocket:WebhookToken"] = CourierToken,
        }, s =>
        {
            s.AddSingleton<IPaymentGateway>(Gateway);
            s.AddSingleton<IShippingProvider>(Courier); // Found before the real one with the same key.
            s.AddScoped<IEnumerable<IShippingProvider>>(sp => [Courier, new ManualProvider()]);
        });
        await RunAsync(async sp =>
        {
            await sp.GetRequiredService<ShopDbContext>().Database.MigrateAsync();
            await sp.GetRequiredService<ShopSeed>().RunAsync();
            await sp.GetRequiredService<ShopSettingsStore>().SaveAsync(OpenStore());
        });
    }

    public static StoreSettings OpenStore() => new()
    {
        Open = true, LegalName = "Test Shop", Address = "1 Test Street", City = "Chennai", StateCode = "33", Pin = "600001", Email = "shop@shop.test", Phone = "9876543210", SiteUrl = "https://shop.test", Gstin = "33ABCDE1234F1Z5", ShippingTaxPercent = 18, DeliveryCharge = 50, ReturnDays = 7,
        Policies = new[] { "terms", "privacy", "shipping", "returns", "refunds", "cancel", "contact" }.ToDictionary(p => p, _ => "Test text"),
    };

    public async Task DisposeAsync()
    {
        await Services.DisposeAsync();
        await Database.DisposeAsync();
    }

    public async Task RunAsync(Func<IServiceProvider, Task> work)
    {
        using var scope = Services.Scope();
        await work(scope.ServiceProvider);
    }

    public async Task<T> RunAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        using var scope = Services.Scope();
        return await work(scope.ServiceProvider);
    }

    public Task<T> DbAsync<T>(Func<ShopDbContext, Task<T>> read) => RunAsync(sp => read(sp.GetRequiredService<ShopDbContext>()));

    /// <summary>A product on sale. Returns its variant.</summary>
    public Task<Guid> ProductAsync(decimal price = 100, int stock = 10, bool digital = false, decimal tax = 0, List<PartInput>? parts = null, string category = "books") => RunAsync(async sp =>
    {
        var db = sp.GetRequiredService<ShopDbContext>();
        var code = Guid.NewGuid().ToString("N")[..10];
        var rate = new TaxCategory { Name = "T" + code, HsnCode = "4903", RatePercent = tax };
        db.TaxCategories.Add(rate);
        await db.SaveChangesAsync();
        var product = await sp.GetRequiredService<CatalogService>().SaveAsync(null, new ProductInput(digital ? ProductType.DigitalBook : ProductType.PhysicalBook, "Thing " + code, null, "Short", "Long text", (await db.Categories.FirstAsync(c => c.Slug == category)).Id, null, rate.Id, "4-8", "English", null, [], null, null,
            [new VariantInput(null, "One", "SKU-" + code, null, price, null, 40, digital ? 0 : 200, 20, 15, 1, digital, true, 2, null, parts)], [new ImageInput("shop/x.webp", "x")]), "test");
        var variant = product.Variants[0].Id;
        if (digital)
        {
            await sp.GetRequiredService<CatalogService>().SetFileAsync(variant, [.. "%PDF-"u8, .. new byte[200]], "test");
        }

        await sp.GetRequiredService<CatalogService>().SetStatusAsync(product.Id, ProductStatus.Active, "test");
        if (!digital && parts is null && stock > 0)
        {
            await sp.GetRequiredService<StockService>().ChangeAsync(variant, await WarehouseAsync(db), StockMoveType.Opening, stock, null, "test", null);
        }

        return variant;
    });

    public static Task<Guid> WarehouseAsync(ShopDbContext db) => db.Warehouses.Where(w => w.IsDefault).Select(w => w.Id).FirstAsync();

    public static PostalAddress Home(string state = "33") => new() { Name = "Asha", Phone = "9876543210", Line1 = "12 Long Street", City = "Town", StateCode = state, Pin = "600042" };

    public static CheckoutRequest Request(string email, params CartLine[] items) => new([.. items], Email: email, Address: Home(), RequestKey: Guid.NewGuid().ToString("N"));

    public static string NewEmail() => $"{Guid.NewGuid():N}@mail.test"[^30..];

    public Task<Order> OrderAsync(Guid variant, int quantity = 1, string? email = null) =>
        RunAsync(sp => sp.GetRequiredService<CheckoutService>().PlaceAsync(Request(email ?? NewEmail(), new CartLine(variant, quantity)), null));

    /// <summary>Orders and pays, as a customer in the browser does.</summary>
    public async Task<Order> PaidOrderAsync(Guid variant, int quantity = 1)
    {
        var order = await OrderAsync(variant, quantity);
        await PayAsync(order);
        return await ReadAsync(order.Id);
    }

    public Task<string> PayAsync(Order order) => RunAsync(async sp =>
    {
        var payments = sp.GetRequiredService<PaymentService>();
        var start = await payments.StartAsync(order.Id);
        var id = Gateway.Pay(start.ProviderOrderId!, order.Total);
        await payments.VerifyAsync(order.Id, start.ProviderOrderId!, id, Sign($"{start.ProviderOrderId}|{id}", KeySecret));
        return id;
    });

    public Task<Order> ReadAsync(Guid id) => DbAsync(db => db.Orders.AsNoTracking().Include(o => o.Items).Include(o => o.Events).FirstAsync(o => o.Id == id));

    public Task<StockLevel> StockAsync(Guid variant) => DbAsync(db => db.Stock.AsNoTracking().FirstAsync(s => s.VariantId == variant));

    public static string Sign(string text, string secret) => Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(text)));

    public Task<bool> WebhookAsync(string type, GatewayPayment payment, string? eventId = null, string? signature = null) => RunAsync(sp =>
    {
        var body = JsonSerializer.Serialize(new { @event = type, payload = new { payment = new { entity = new { id = payment.Id, order_id = payment.OrderId } } } });
        return sp.GetRequiredService<PaymentService>().WebhookAsync(Encoding.UTF8.GetBytes(body), signature ?? Sign(body, WebhookSecret), eventId ?? Guid.NewGuid().ToString("N"));
    });
}

/// <summary>Behaves like Razorpay as far as the shop can see.</summary>
public sealed class FakeGateway : IPaymentGateway
{
    private readonly Lock key = new();
    private readonly Dictionary<string, GatewayPayment> payments = [];
    private readonly Dictionary<string, GatewayRefund> refunds = [];
    private int next;

    /// <summary>What a refund answers: processed, pending or failed. Null: no answer at all, though the refund was made.</summary>
    public string? RefundAnswer { get; set; } = "processed";
    public int RefundsMade => refunds.Count;

    public string Pay(string orderId, decimal amount, string status = "captured", string currency = "INR")
    {
        lock (key)
        {
            var id = $"pay_{++next}";
            payments[id] = new GatewayPayment(id, orderId, status, amount, currency, "upi", status == "failed" ? "The bank said no" : null);
            return id;
        }
    }

    public GatewayPayment Payment(string id) => payments[id];

    public void Finish(string refundId, string status) => refunds[refundId] = refunds[refundId] with { Status = status };

    public Task<string> CreateOrderAsync(string receipt, decimal amount, CancellationToken cancellationToken = default) { lock (key) return Task.FromResult($"order_{++next}"); }

    public Task<GatewayPayment> GetPaymentAsync(string paymentId, CancellationToken cancellationToken = default) => Task.FromResult(payments[paymentId]);

    public Task<IReadOnlyList<GatewayPayment>> GetOrderPaymentsAsync(string providerOrderId, CancellationToken cancellationToken = default) { lock (key) return Task.FromResult<IReadOnlyList<GatewayPayment>>([.. payments.Values.Where(p => p.OrderId == providerOrderId)]); }

    public Task<GatewayPayment> CaptureAsync(string paymentId, decimal amount, CancellationToken cancellationToken = default) => Task.FromResult(payments[paymentId] = payments[paymentId] with { Status = "captured" });

    public Task<GatewayRefund> RefundAsync(string paymentId, decimal amount, string refundKey, CancellationToken cancellationToken = default)
    {
        lock (key)
        {
            var id = "rfnd_" + refundKey;
            refunds.TryAdd(id, new GatewayRefund(id, paymentId, RefundAnswer ?? "processed", amount));
            return RefundAnswer is null ? throw new IntegrationException("Razorpay took too long to answer.", passing: true) : Task.FromResult(refunds[id]);
        }
    }

    public Task<GatewayRefund> GetRefundAsync(string refundId, CancellationToken cancellationToken = default) => Task.FromResult(refunds[refundId]);
}

/// <summary>A courier company that says what the test wants.</summary>
public sealed class FakeCourier : IShippingProvider
{
    private int next;
    public string? Fail { get; set; }
    public List<TrackingNews> News { get; } = [];
    public string Key => IntegrationStore.Shiprocket;
    public string Name => "Pretend courier";
    public ShippingCan Can => ShippingCan.Rates | ShippingCan.Create | ShippingCan.ChooseCourier | ShippingCan.Label | ShippingCan.Pickup | ShippingCan.Cancel | ShippingCan.Track | ShippingCan.Return;
    public Task<IReadOnlyList<CourierRate>> RatesAsync(RateQuestion question, CancellationToken cancellationToken = default) => Fail is null ? Task.FromResult<IReadOnlyList<CourierRate>>([new("7", "Quick", 80.40m, 3), new("8", "Slow", 45, 6)]) : throw new IntegrationException(Fail, true);
    public Task<ParcelMade> CreateAsync(ParcelRequest request, CancellationToken cancellationToken = default) => Fail is null ? Task.FromResult(new ParcelMade("SO1", $"SH{Interlocked.Increment(ref next)}", null, null, null)) : throw new IntegrationException(Fail, true);
    public Task<ParcelMade> AwbAsync(Shipment shipment, CancellationToken cancellationToken = default) => Task.FromResult(new ParcelMade(null, null, $"AWB{Interlocked.Increment(ref next)}", "Quick", 80));
    public Task<string> LabelAsync(Shipment shipment, CancellationToken cancellationToken = default) => Task.FromResult("https://courier.test/label.pdf");
    public Task<DateTimeOffset?> PickupAsync(Shipment shipment, Warehouse from, DateTimeOffset wanted, CancellationToken cancellationToken = default) => Task.FromResult<DateTimeOffset?>(wanted);
    public Task<string> ManifestAsync(Shipment shipment, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task CancelAsync(Shipment shipment, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task<IReadOnlyList<TrackingNews>> TrackAsync(Shipment shipment, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<TrackingNews>>([.. News]);
    public Task TestAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
