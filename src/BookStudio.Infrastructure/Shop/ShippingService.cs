using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BookStudio.Core.Shop;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace BookStudio.Infrastructure.Shop;

public sealed record ParcelItem(Guid OrderItemId, int Quantity);

public sealed record ParcelInput(string Provider, Guid WarehouseId, List<ParcelItem>? Items, int WeightGrams, decimal LengthCm, decimal WidthCm, decimal HeightCm, string? CourierId, string? CourierName, string? Awb, string? TrackingUrl, decimal? Cost, bool IsReturn);

/// <summary>Makes parcels and follows them. It knows no courier company by name: those are behind
/// <see cref="IShippingProvider"/>.</summary>
public sealed class ShippingService(
    ShopDbContext db, IEnumerable<IShippingProvider> providers, IntegrationStore integrations, ShopSettingsStore settings, OrderService orders, Mailer mailer, ShopLog log,
    IDataProtectionProvider protection, TimeProvider clock, ILogger<ShippingService> logger)
{
    private IDataProtector Protector => protection.CreateProtector("BookStudio.Shop.Webhooks.v1");

    public IReadOnlyList<IShippingProvider> Providers => [.. providers];

    public IShippingProvider Provider(string key) => providers.FirstOrDefault(p => p.Key == key) ?? throw new ShopRuleException("There is no such courier company.", "provider");

    /// <summary>What each courier would charge for this parcel, for the admin to choose.</summary>
    public async Task<IReadOnlyList<CourierRate>> RatesAsync(Guid orderId, ParcelInput input, CancellationToken cancellationToken = default)
    {
        var order = await db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken) ?? throw new ShopRuleException("There is no such order.");
        var from = await WarehouseAsync(input.WarehouseId, cancellationToken);
        var provider = Provider(input.Provider);
        Must(provider, ShippingCan.Rates);
        var (start, end) = input.IsReturn ? (order.Address.Pin, from.Pin) : (from.Pin, order.Address.Pin);
        return await CallAsync(provider, () => provider.RatesAsync(new RateQuestion(start, end, input.WeightGrams, input.LengthCm, input.WidthCm, input.HeightCm, order.Subtotal), cancellationToken), cancellationToken);
    }

    /// <summary>Saves the parcel, then tells the courier company. If that fails the parcel stays with the reason on it and
    /// can be tried again; it has the same number there, so it is never made twice.</summary>
    public async Task<Guid> CreateAsync(Guid orderId, ParcelInput input, string by, CancellationToken cancellationToken = default)
    {
        var provider = Provider(input.Provider);
        Must(provider, input.IsReturn ? ShippingCan.Return : ShippingCan.Create);
        if (provider.Key != ManualProvider.Manual)
        {
            (await integrations.GetAsync(provider.Key, cancellationToken)).EnsureReady();
        }

        var id = await db.InTransactionAsync(async () =>
        {
            var order = await db.LockOrderAsync(orderId, cancellationToken);
            var fits = input.IsReturn ? order.Status == OrderStatus.ReturnRequested : order.Status is OrderStatus.Confirmed or OrderStatus.Processing or OrderStatus.Packed;
            if (!fits)
            {
                throw new ShopRuleException(input.IsReturn ? "A return parcel needs an open return request." : "A parcel can only be made for a paid order that hasn't left yet.");
            }

            if (input.IsReturn && !await db.Returns.AnyAsync(r => r.OrderId == orderId && r.Status == ReturnStatus.Approved, cancellationToken))
            {
                throw new ShopRuleException("Approve the return first.");
            }

            if (input.WeightGrams is <= 0 or > 100_000 || input.LengthCm is <= 0 or > 300 || input.WidthCm is <= 0 or > 300 || input.HeightCm is <= 0 or > 300)
            {
                throw new ShopRuleException("Type the weight and size of the packed parcel.", "weightGrams");
            }

            var from = await WarehouseAsync(input.WarehouseId, cancellationToken);
            var packed = await PackedAsync(orderId, input.IsReturn, cancellationToken);
            var left = order.Items.Where(i => !i.IsDigital).ToDictionary(i => i.Id, i => i.Quantity - packed.GetValueOrDefault(i.Id));
            var items = input.Items is { Count: > 0 } chosen ? chosen : [.. left.Where(l => l.Value > 0).Select(l => new ParcelItem(l.Key, l.Value))];
            if (items.Count == 0 || items.DistinctBy(i => i.OrderItemId).Count() != items.Count || items.Any(i => i.Quantity <= 0 || i.Quantity > left.GetValueOrDefault(i.OrderItemId)))
            {
                throw new ShopRuleException("Everything of this order is in a parcel already, or a number is too high.", "items");
            }

            var shipment = new Shipment
            {
                OrderId = orderId, Provider = provider.Key, WarehouseId = from.Id, IsReturn = input.IsReturn, WeightGrams = input.WeightGrams, LengthCm = input.LengthCm, WidthCm = input.WidthCm, HeightCm = input.HeightCm,
                CourierId = Trim(input.CourierId, 50), CourierName = Trim(input.CourierName, 100), Awb = provider.Key == ManualProvider.Manual ? Trim(input.Awb, 100) : null, TrackingUrl = WebAddress(input.TrackingUrl), Cost = input.Cost, CreatedAt = clock.GetUtcNow(),
                Items = [.. items.Select(i => new ShipmentItem { OrderItemId = i.OrderItemId, Quantity = i.Quantity })],
            };
            db.Shipments.Add(shipment);
            if (order.Status == OrderStatus.Confirmed)
            {
                order.MoveTo(OrderStatus.Processing, by, "Parcel being made", clock.GetUtcNow());
            }

            log.Audit(by, input.IsReturn ? "Return parcel made" : "Parcel made", order.Number, provider.Name);
            await db.SaveChangesAsync(cancellationToken);
            return shipment.Id;
        }, cancellationToken);
        await SendAsync(id, cancellationToken);
        return id;
    }

    /// <summary>Tells the courier company about a saved parcel (again).</summary>
    public async Task SendAsync(Guid shipmentId, CancellationToken cancellationToken = default)
    {
        var s = await ReadAsync(shipmentId, cancellationToken);
        if (s.Status != ShipmentStatus.Pending)
        {
            throw new ShopRuleException("The courier company already knows this parcel.");
        }

        var provider = Provider(s.Provider);
        await StepAsync(s, provider, async () =>
        {
            var made = await provider.CreateAsync(new ParcelRequest(s, s.Order!, s.Warehouse!, await settings.GetAsync(cancellationToken)), cancellationToken);
            await UpdateAsync(shipmentId, async (row, order) =>
            {
                (row.ProviderOrderId, row.ProviderShipmentId, row.Awb, row.CourierName, row.Cost) = (made.ProviderOrderId, made.ProviderShipmentId, made.Awb, made.CourierName ?? row.CourierName, made.Cost ?? row.Cost);
                row.Status = made.Awb is null ? ShipmentStatus.ShipmentCreated : ShipmentStatus.AwbGenerated;
                if (!row.IsReturn)
                {
                    await mailer.OrderAsync(made.Awb is null ? "shipment-created" : "awb-generated", order, Words(row), cancellationToken);
                }
            }, cancellationToken);
        }, cancellationToken);
    }

    public Task AwbAsync(Guid shipmentId, string? courierId, CancellationToken cancellationToken = default) => ActAsync(shipmentId, ShippingCan.ChooseCourier, s => s.Status == ShipmentStatus.ShipmentCreated, async (s, provider) =>
    {
        s.CourierId = Trim(courierId, 50) ?? s.CourierId;
        var made = await provider.AwbAsync(s, cancellationToken);
        await UpdateAsync(shipmentId, async (row, order) =>
        {
            (row.CourierId, row.Awb, row.CourierName, row.Cost, row.Status) = (s.CourierId, made.Awb, made.CourierName ?? row.CourierName, made.Cost ?? row.Cost, ShipmentStatus.AwbGenerated);
            if (!row.IsReturn)
            {
                await mailer.OrderAsync("awb-generated", order, Words(row), cancellationToken);
            }
        }, cancellationToken);
    }, cancellationToken);

    public Task LabelAsync(Guid shipmentId, CancellationToken cancellationToken = default) => ActAsync(shipmentId, ShippingCan.Label, s => s.Awb is not null, async (s, provider) =>
    {
        var url = await provider.LabelAsync(s, cancellationToken);
        await UpdateAsync(shipmentId, (row, _) => { row.LabelUrl = url; return Task.CompletedTask; }, cancellationToken);
    }, cancellationToken);

    public Task PickupAsync(Guid shipmentId, DateTimeOffset wanted, CancellationToken cancellationToken = default) => ActAsync(shipmentId, ShippingCan.Pickup, s => s.Status == ShipmentStatus.AwbGenerated, async (s, provider) =>
    {
        if (wanted < clock.GetUtcNow())
        {
            throw new ShopRuleException("Choose a time that isn't over yet.", "pickupAt");
        }

        var at = await provider.PickupAsync(s, s.Warehouse!, wanted, cancellationToken);
        await UpdateAsync(shipmentId, (row, _) => { (row.PickupAt, row.Status) = (at?.ToUniversalTime(), ShipmentStatus.PickupScheduled); return Task.CompletedTask; }, cancellationToken);
    }, cancellationToken);

    public Task ManifestAsync(Guid shipmentId, CancellationToken cancellationToken = default) => ActAsync(shipmentId, ShippingCan.Manifest, s => s.Status == ShipmentStatus.PickupScheduled, async (s, provider) =>
    {
        var url = await provider.ManifestAsync(s, cancellationToken);
        await UpdateAsync(shipmentId, (row, _) => { row.ManifestUrl = url; return Task.CompletedTask; }, cancellationToken);
    }, cancellationToken);

    public async Task CancelAsync(Guid shipmentId, string by, CancellationToken cancellationToken = default)
    {
        var s = await ReadAsync(shipmentId, cancellationToken);
        if (ShipmentRules.HasLeft(s.Status) || ShipmentRules.IsOver(s.Status))
        {
            throw new ShopRuleException("This parcel has left already, so it can't be cancelled.");
        }

        async Task Mark() => await UpdateAsync(shipmentId, (row, order) =>
        {
            row.Status = ShipmentStatus.Cancelled;
            log.Audit(by, "Parcel cancelled", order.Number, row.Awb);
            return Task.CompletedTask;
        }, cancellationToken);

        // The courier company never heard of a parcel that is still pending without an answer.
        if (s.Status == ShipmentStatus.Pending)
        {
            await Mark();
            return;
        }

        var provider = Provider(s.Provider);
        await StepAsync(s, provider, async () => { await provider.CancelAsync(s, cancellationToken); await Mark(); }, cancellationToken);
    }

    public Task TrackAsync(Guid shipmentId, CancellationToken cancellationToken = default) => ActAsync(shipmentId, ShippingCan.Track, s => s.Awb is not null, async (s, provider) =>
        await ApplyAsync(shipmentId, await provider.TrackAsync(s, cancellationToken), cancellationToken), cancellationToken);

    /// <summary>The owner says where a parcel is that was sent by hand.</summary>
    public async Task SayAsync(Guid shipmentId, ShipmentStatus status, CancellationToken cancellationToken = default)
    {
        var s = await ReadAsync(shipmentId, cancellationToken);
        if (s.Provider != ManualProvider.Manual)
        {
            throw new ShopRuleException("The courier company tells the shop about this parcel by itself.");
        }

        if (!ShipmentRules.Accepts(s.Status, status))
        {
            throw new ShopRuleException($"A parcel that is {s.Status} can't become {status}.");
        }

        await ApplyAsync(shipmentId, [new TrackingNews(status, "Entered by hand", null, clock.GetUtcNow())], cancellationToken);
    }

    /// <summary>Saves news about a parcel and lets the order follow. The same news twice changes nothing.</summary>
    public Task ApplyAsync(Guid shipmentId, IReadOnlyList<TrackingNews> news, CancellationToken cancellationToken = default) => UpdateAsync(shipmentId, async (s, order) =>
    {
        s.TrackedAt = clock.GetUtcNow();
        var known = s.Events.Select(e => e.Key).ToHashSet();
        foreach (var n in news)
        {
            var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{n.At.UtcDateTime:O}|{n.Status}|{n.Words}|{n.Place}")))[..32];
            if (!known.Add(key))
            {
                continue;
            }

            var fresh = n.Status is { } next && ShipmentRules.Accepts(s.Status, next);
            if (fresh)
            {
                s.Status = n.Status!.Value;
            }

            s.Events.Add(new ShipmentEvent { ShipmentId = s.Id, Key = key, Status = n.Status ?? s.Status, Words = ShopDb.Short(n.Words, 280), Place = Trim(n.Place, 200), At = n.At.ToUniversalTime() });
            db.Entry(s.Events[^1]).State = EntityState.Added;
            if (fresh)
            {
                await FollowAsync(s, order, cancellationToken);
            }
        }
    }, cancellationToken);

    private async Task FollowAsync(Shipment s, Order order, CancellationToken cancellationToken)
    {
        if (s.IsReturn)
        {
            if (s.Status == ShipmentStatus.Returned)
            {
                log.Notice("Return arrived", $"The return of {order.Number} has arrived. Look at the goods and book them in.", $"#/orders/{order.Id}");
            }

            return;
        }

        var others = await db.Shipments.AsNoTracking().Where(x => x.OrderId == order.Id && x.Id != s.Id && !x.IsReturn && x.Status != ShipmentStatus.Cancelled).Select(x => x.Status).ToListAsync(cancellationToken);
        var packed = await PackedAsync(order.Id, returning: false, cancellationToken);
        var all = order.Items.Where(i => !i.IsDigital).All(i => packed.GetValueOrDefault(i.Id) >= i.Quantity);
        switch (s.Status)
        {
            case ShipmentStatus.Shipped or ShipmentStatus.InTransit or ShipmentStatus.OutForDelivery or ShipmentStatus.DeliveryFailed or ShipmentStatus.Delivered:
                if (all && others.TrueForAll(ShipmentRules.HasLeft))
                {
                    orders.Follow(order, OrderStatus.Shipped, s.CourierName ?? "courier", "The parcel left");
                }

                if (!s.Events.Exists(e => e.Status is ShipmentStatus.Shipped or ShipmentStatus.InTransit && e != s.Events[^1]) && s.Status is ShipmentStatus.Shipped or ShipmentStatus.InTransit)
                {
                    await mailer.OrderAsync("shipped", order, Words(s), cancellationToken);
                }

                if (s.Status == ShipmentStatus.OutForDelivery)
                {
                    await mailer.OrderAsync("out-for-delivery", order, Words(s), cancellationToken);
                }

                if (s.Status == ShipmentStatus.DeliveryFailed)
                {
                    log.Notice("Delivery failed", $"{order.Number}: the courier couldn’t deliver {s.Awb}.", $"#/orders/{order.Id}");
                }

                if (s.Status == ShipmentStatus.Delivered)
                {
                    s.DeliveredAt = clock.GetUtcNow();
                    if (all && others.TrueForAll(o => o == ShipmentStatus.Delivered))
                    {
                        orders.Follow(order, OrderStatus.Delivered, s.CourierName ?? "courier", "The parcel arrived");
                        await mailer.OrderAsync("delivered", order, Words(s), cancellationToken);
                    }
                }

                break;
            case ShipmentStatus.RtoInitiated:
                log.Notice("Parcel coming back", $"{order.Number}: {s.Awb} couldn’t be delivered and comes back.", $"#/orders/{order.Id}");
                break;
            case ShipmentStatus.RtoDelivered when others.Count == 0:
                orders.Follow(order, OrderStatus.Shipped, "courier", "The parcel left");
                await orders.CameBackAsync(order, "courier", cancellationToken);
                break;
            case ShipmentStatus.RtoDelivered:
                log.Notice("Parcel came back", $"{order.Number}: one of several parcels came back. Book its goods in by hand.", $"#/orders/{order.Id}");
                break;
        }
    }

    /// <summary>Takes a courier company's message in. Returns false when its token is wrong.</summary>
    public async Task<bool> WebhookAsync(string key, byte[] body, string? token, CancellationToken cancellationToken = default)
    {
        var values = await integrations.GetAsync(key, cancellationToken);
        var expected = values["WebhookToken"];
        if (!values.Ready || expected.Length < 8 || !CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(expected)), SHA256.HashData(Encoding.UTF8.GetBytes(token ?? ""))))
        {
            return false;
        }

        var saved = new WebhookEvent { Source = key, EventId = Convert.ToHexStringLower(SHA256.HashData(body)), Type = "tracking", ProtectedPayload = Protector.Protect(Encoding.UTF8.GetString(body)), ReceivedAt = clock.GetUtcNow() };
        db.WebhookEvents.Add(saved);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            return true;
        }

        await integrations.NoteWebhookAsync(key, cancellationToken);
        await WorkOnAsync(saved.Id, cancellationToken);
        return true;
    }

    public async Task WorkOnAsync(Guid webhookId, CancellationToken cancellationToken = default)
    {
        db.ChangeTracker.Clear();
        var row = await db.WebhookEvents.AsNoTracking().FirstAsync(w => w.Id == webhookId, cancellationToken);
        var (status, error) = (WebhookStatus.Ignored, (string?)null);
        try
        {
            using var json = JsonDocument.Parse(Protector.Unprotect(row.ProtectedPayload));
            var awb = row.Source == IntegrationStore.Shiprocket ? json.RootElement.At("awb").Text() : json.RootElement.At("Shipment", "AWB").Text();
            var parcel = awb is null ? null : await db.Shipments.AsNoTracking().FirstOrDefaultAsync(s => s.Provider == row.Source && s.Awb == awb, cancellationToken);
            if (parcel is not null)
            {
                await ApplyAsync(parcel.Id, News(row.Source, json.RootElement, parcel.IsReturn), cancellationToken);
                status = WebhookStatus.Processed;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Courier message {Id} failed", row.Id);
            (status, error) = (WebhookStatus.Failed, ShopDb.Short(ex is ShopRuleException ? ex.Message : ex.GetType().Name));
        }

        db.ChangeTracker.Clear();
        await db.WebhookEvents.Where(w => w.Id == webhookId).ExecuteUpdateAsync(s => s
            .SetProperty(w => w.Status, status).SetProperty(w => w.Error, error).SetProperty(w => w.Attempts, w => w.Attempts + 1).SetProperty(w => w.ProcessedAt, clock.GetUtcNow()), cancellationToken);
    }

    private List<TrackingNews> News(string source, JsonElement json, bool isReturn)
    {
        var now = clock.GetUtcNow();
        if (source == IntegrationStore.Delhivery)
        {
            return DelhiveryProvider.Read(json.At("Shipment", "Status"), isReturn, now) is { } one ? [one] : [];
        }

        var words = json.At("current_status").Text() ?? json.At("shipment_status").Text() ?? "";
        var place = json.At("scans") is { ValueKind: JsonValueKind.Array } scans && scans.GetArrayLength() > 0 ? scans[scans.GetArrayLength() - 1].At("location").Text() : null;
        return [new TrackingNews(ShiprocketProvider.Status(words, isReturn), words, place, IndianTime(json.At("current_timestamp").Text()) ?? now)];
    }

    /// <summary>Asks about every parcel on its way that wasn't asked about in the last three hours.</summary>
    public async Task TrackAllAsync(CancellationToken cancellationToken = default)
    {
        var since = clock.GetUtcNow().AddHours(-3);
        ShipmentStatus[] open = [ShipmentStatus.AwbGenerated, ShipmentStatus.PickupScheduled, ShipmentStatus.Shipped, ShipmentStatus.InTransit, ShipmentStatus.OutForDelivery, ShipmentStatus.DeliveryFailed, ShipmentStatus.ReturnInTransit, ShipmentStatus.RtoInitiated];
        var due = await db.Shipments.AsNoTracking().Where(s => s.Provider != ManualProvider.Manual && open.Contains(s.Status) && (s.TrackedAt == null || s.TrackedAt < since)).OrderBy(s => s.TrackedAt).Select(s => s.Id).Take(100).ToListAsync(cancellationToken);
        foreach (var id in due)
        {
            try
            {
                await TrackAsync(id, cancellationToken);
            }
            catch (Exception ex) when (ex is IntegrationException or ShopRuleException or DbUpdateException)
            {
                logger.LogWarning("Parcel {Id} couldn't be followed: {Reason}", id, ex.Message);
            }

            db.ChangeTracker.Clear();
        }
    }

    /// <summary>An address a browser may open: only https, never a script.</summary>
    public static string? WebAddress(string? url) => Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps && u.OriginalString.Length < 2000 ? u.AbsoluteUri : null;

    /// <summary>Couriers write times without a zone; they mean India.</summary>
    public static DateTimeOffset? IndianTime(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        string[] shapes = ["dd MM yyyy HH:mm:ss", "yyyy-MM-dd HH:mm:ss", "dd-MM-yyyy HH:mm:ss"];
        if (DateTime.TryParseExact(text, shapes, CultureInfo.InvariantCulture, DateTimeStyles.None, out var plain) || (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out plain) && plain.Kind == DateTimeKind.Unspecified))
        {
            return new DateTimeOffset(plain, TimeSpan.FromMinutes(330)).ToUniversalTime();
        }

        return DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var exact) ? exact.ToUniversalTime() : null;
    }

    private static Dictionary<string, string> Words(Shipment s) => new() { ["courier"] = s.CourierName ?? "our courier", ["awb"] = s.Awb ?? "" };

    private static string? Trim(string? text, int most) => string.IsNullOrWhiteSpace(text) ? null : ShopDb.Short(text, most);

    private static void Must(IShippingProvider provider, ShippingCan can)
    {
        if (!provider.Can.HasFlag(can))
        {
            throw new ShopRuleException($"{provider.Name} can't do this.");
        }
    }

    private async Task<Warehouse> WarehouseAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Warehouses.AsNoTracking().FirstOrDefaultAsync(w => w.Id == id && w.Active, cancellationToken) ?? throw new ShopRuleException("Choose a warehouse.", "warehouseId");

    private async Task<Dictionary<Guid, int>> PackedAsync(Guid orderId, bool returning, CancellationToken cancellationToken) =>
        await db.Set<ShipmentItem>().Where(i => db.Shipments.Any(s => s.Id == i.ShipmentId && s.OrderId == orderId && s.IsReturn == returning && s.Status != ShipmentStatus.Cancelled))
            .GroupBy(i => i.OrderItemId).Select(g => new { g.Key, Sum = g.Sum(i => i.Quantity) }).ToDictionaryAsync(x => x.Key, x => x.Sum, cancellationToken);

    private async Task<Shipment> ReadAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Shipments.AsNoTracking().Include(s => s.Order).Include(s => s.Warehouse).Include(s => s.Items).ThenInclude(i => i.OrderItem).FirstOrDefaultAsync(s => s.Id == id, cancellationToken) ?? throw new ShopRuleException("There is no such parcel.");

    private async Task ActAsync(Guid id, ShippingCan can, Func<Shipment, bool> may, Func<Shipment, IShippingProvider, Task> act, CancellationToken cancellationToken)
    {
        var s = await ReadAsync(id, cancellationToken);
        var provider = Provider(s.Provider);
        Must(provider, can);
        if (!may(s))
        {
            throw new ShopRuleException($"This isn't possible while the parcel is {s.Status}.");
        }

        await StepAsync(s, provider, () => act(s, provider), cancellationToken);
    }

    private async Task StepAsync(Shipment s, IShippingProvider provider, Func<Task> work, CancellationToken cancellationToken)
    {
        try
        {
            await CallAsync(provider, async () => { await work(); return true; }, cancellationToken);
            await db.Shipments.Where(x => x.Id == s.Id && x.LastError != null).ExecuteUpdateAsync(x => x.SetProperty(y => y.LastError, (string?)null), cancellationToken);
        }
        catch (Exception ex) when (ex is IntegrationException or ShopRuleException)
        {
            db.ChangeTracker.Clear();
            await db.Shipments.Where(x => x.Id == s.Id).ExecuteUpdateAsync(x => x.SetProperty(y => y.LastError, ShopDb.Short(ex.Message)), cancellationToken);
            throw;
        }
    }

    private async Task<T> CallAsync<T>(IShippingProvider provider, Func<Task<T>> call, CancellationToken cancellationToken)
    {
        if (provider.Key == ManualProvider.Manual)
        {
            return await call();
        }

        try
        {
            var result = await call();
            await integrations.NoteAsync(provider.Key, null, cancellationToken);
            return result;
        }
        catch (IntegrationException ex)
        {
            await integrations.NoteAsync(provider.Key, ex.Message, cancellationToken);
            throw;
        }
    }

    // Locks the order first, like everything else that changes an order.
    private Task UpdateAsync(Guid shipmentId, Func<Shipment, Order, Task> change, CancellationToken cancellationToken) => db.InTransactionAsync(async () =>
    {
        var orderId = await db.Shipments.Where(s => s.Id == shipmentId).Select(s => s.OrderId).FirstAsync(cancellationToken);
        var order = await db.LockOrderAsync(orderId, cancellationToken);
        var s = await db.Shipments.Include(x => x.Events).FirstAsync(x => x.Id == shipmentId, cancellationToken);
        await db.Entry(s).ReloadAsync(cancellationToken);
        await change(s, order);
        await db.SaveChangesAsync(cancellationToken);
    }, cancellationToken);
}
