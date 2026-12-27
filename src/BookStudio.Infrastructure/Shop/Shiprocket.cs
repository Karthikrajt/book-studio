using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BookStudio.Core.Shop;
using Microsoft.Extensions.Configuration;

namespace BookStudio.Infrastructure.Shop;

/// <summary>Shiprocket's API (https://apidocs.shiprocket.in). Written from its documents; every call still has to be
/// tried once with the owner's own account, see docs/ecommerce/ECOMMERCE_EXTERNAL_INTEGRATION_SETUP.md.</summary>
public sealed class ShiprocketProvider(HttpClient http, IntegrationStore integrations, IConfiguration configuration, TimeProvider clock) : IShippingProvider
{
    // A token works for ten days. It is kept in memory only.
    private static readonly ConcurrentDictionary<string, (string Token, DateTimeOffset Until)> Tokens = new();

    public string Key => IntegrationStore.Shiprocket;
    public string Name => "Shiprocket";
    public ShippingCan Can => ShippingCan.Rates | ShippingCan.Create | ShippingCan.ChooseCourier | ShippingCan.Label | ShippingCan.Pickup | ShippingCan.Manifest | ShippingCan.Cancel | ShippingCan.Track | ShippingCan.Return;

    private Uri Base => new(configuration["Shop:shiprocket:BaseUrl"] ?? "https://apiv2.shiprocket.in/v1/external/");

    public async Task<IReadOnlyList<CourierRate>> RatesAsync(RateQuestion q, CancellationToken cancellationToken = default)
    {
        var json = await SendAsync(HttpMethod.Get, FormattableString.Invariant($"courier/serviceability/?pickup_postcode={Uri.EscapeDataString(q.FromPin)}&delivery_postcode={Uri.EscapeDataString(q.ToPin)}&weight={q.WeightGrams / 1000m:0.###}&cod=0&length={q.LengthCm:0}&breadth={q.WidthCm:0}&height={q.HeightCm:0}&declared_value={q.Value:0}"), null, cancellationToken);
        return json.At("data", "available_courier_companies") is { ValueKind: JsonValueKind.Array } list
            ? [.. list.EnumerateArray().Where(c => c.At("rate").Number() is not null).Select(c => new CourierRate(c.At("courier_company_id").Text() ?? "", c.At("courier_name").Text() ?? "Courier", c.At("rate").Number()!.Value, (int?)c.At("estimated_delivery_days").Number()))]
            : [];
    }

    public async Task<ParcelMade> CreateAsync(ParcelRequest r, CancellationToken cancellationToken = default)
    {
        var (s, o, from) = (r.Shipment, r.Order, r.From);
        if (string.IsNullOrWhiteSpace(from.ShiprocketPickup))
        {
            throw new ShopRuleException("Type the warehouse's pickup name, exactly as in Shiprocket.");
        }

        var body = new Dictionary<string, object?>
        {
            ["order_id"] = s.Id.ToString("N")[^12..], ["order_date"] = Day(o.CreatedAt), ["payment_method"] = "Prepaid",
            ["sub_total"] = s.Items.Sum(i => i.Quantity * i.OrderItem!.UnitPrice), ["length"] = s.LengthCm, ["breadth"] = s.WidthCm, ["height"] = s.HeightCm, ["weight"] = s.WeightGrams / 1000m,
            ["order_items"] = s.Items.Select(i => new { name = i.OrderItem!.Name, sku = i.OrderItem.Sku, units = i.Quantity, selling_price = i.OrderItem.UnitPrice, hsn = i.OrderItem.HsnCode }).ToList(),
        };
        if (s.IsReturn)
        {
            Party(body, "pickup_", o.Address, o.Email);
            Party(body, "shipping_", new PostalAddress { Name = from.ContactName, Phone = from.Phone, Line1 = from.Address, City = from.City, StateCode = from.State, Pin = from.Pin }, r.Store.Email);
        }
        else
        {
            body["pickup_location"] = from.ShiprocketPickup;
            body["shipping_is_billing"] = true;
            Party(body, "billing_", o.Address, o.Email);
        }

        var json = await SendAsync(HttpMethod.Post, s.IsReturn ? "orders/create/return" : "orders/create/adhoc", body, cancellationToken);
        return new ParcelMade(Need(json.At("order_id").Text(), json), Need(json.At("shipment_id").Text(), json), null, null, null);
    }

    public async Task<ParcelMade> AwbAsync(Shipment s, CancellationToken cancellationToken = default)
    {
        var body = new Dictionary<string, object?> { ["shipment_id"] = s.ProviderShipmentId };
        if (s.CourierId is { Length: > 0 }) body["courier_id"] = s.CourierId;
        if (s.IsReturn) body["is_return"] = 1;
        var json = await SendAsync(HttpMethod.Post, "courier/assign/awb", body, cancellationToken);
        var data = json.At("response", "data");
        return new ParcelMade(s.ProviderOrderId, s.ProviderShipmentId, Need(data.At("awb_code").Text(), json), data.At("courier_name").Text(), data.At("freight_charges").Number());
    }

    public async Task<string> LabelAsync(Shipment s, CancellationToken cancellationToken = default)
    {
        var json = await SendAsync(HttpMethod.Post, "courier/generate/label", new { shipment_id = new[] { s.ProviderShipmentId } }, cancellationToken);
        return ShippingService.WebAddress(json.At("label_url").Text()) ?? throw Refused(json);
    }

    public async Task<DateTimeOffset?> PickupAsync(Shipment s, Warehouse from, DateTimeOffset wanted, CancellationToken cancellationToken = default)
    {
        var json = await SendAsync(HttpMethod.Post, "courier/generate/pickup", new { shipment_id = new[] { s.ProviderShipmentId } }, cancellationToken);
        return ShippingService.IndianTime(json.At("response", "pickup_scheduled_date").Text()) ?? wanted;
    }

    public async Task<string> ManifestAsync(Shipment s, CancellationToken cancellationToken = default)
    {
        var json = await SendAsync(HttpMethod.Post, "manifests/generate", new { shipment_id = new[] { s.ProviderShipmentId } }, cancellationToken);
        return ShippingService.WebAddress(json.At("manifest_url").Text()) ?? throw Refused(json);
    }

    public Task CancelAsync(Shipment s, CancellationToken cancellationToken = default) =>
        SendAsync(HttpMethod.Post, "orders/cancel", new { ids = new[] { s.ProviderOrderId } }, cancellationToken);

    public async Task<IReadOnlyList<TrackingNews>> TrackAsync(Shipment s, CancellationToken cancellationToken = default)
    {
        var json = await SendAsync(HttpMethod.Get, $"courier/track/awb/{Uri.EscapeDataString(s.Awb!)}", null, cancellationToken);
        var data = json.At("tracking_data");
        var news = data.At("shipment_track_activities") is { ValueKind: JsonValueKind.Array } list
            ? list.EnumerateArray().Select(a => new TrackingNews(Status(a.At("sr-status-label").Text() ?? a.At("activity").Text(), s.IsReturn), a.At("activity").Text() ?? "", a.At("location").Text(), ShippingService.IndianTime(a.At("date").Text()) ?? clock.GetUtcNow())).OrderBy(n => n.At).ToList()
            : [];
        var now = data.At("shipment_track", "0", "current_status").Text();
        if (Status(now, s.IsReturn) is { } status && !news.Exists(n => n.Status == status))
        {
            news.Add(new TrackingNews(status, now!, null, news.Count > 0 ? news[^1].At : clock.GetUtcNow()));
        }

        return news;
    }

    public async Task TestAsync(CancellationToken cancellationToken = default)
    {
        Tokens.Clear();
        await SendAsync(HttpMethod.Get, "settings/company/pickup", null, cancellationToken);
    }

    /// <summary>Shiprocket's words for a status, in ours. Unknown words change nothing.</summary>
    public static ShipmentStatus? Status(string? words, bool isReturn)
    {
        var w = (words ?? "").Trim().ToUpperInvariant().Replace('_', ' ').Replace('-', ' ');
        return w switch
        {
            "" or "NA" => null,
            "PICKUP SCHEDULED" or "PICKUP GENERATED" or "OUT FOR PICKUP" or "PICKUP QUEUED" => ShipmentStatus.PickupScheduled,
            "PICKED UP" or "SHIPPED" => isReturn ? ShipmentStatus.ReturnInTransit : ShipmentStatus.Shipped,
            "IN TRANSIT" or "REACHED AT DESTINATION HUB" or "REACHED DESTINATION HUB" or "DELAYED" => isReturn ? ShipmentStatus.ReturnInTransit : ShipmentStatus.InTransit,
            "OUT FOR DELIVERY" => isReturn ? ShipmentStatus.ReturnInTransit : ShipmentStatus.OutForDelivery,
            "DELIVERED" or "RETURN DELIVERED" => isReturn ? ShipmentStatus.Returned : ShipmentStatus.Delivered,
            "UNDELIVERED" => ShipmentStatus.DeliveryFailed,
            "CANCELED" or "CANCELLED" => ShipmentStatus.Cancelled,
            "RTO DELIVERED" => ShipmentStatus.RtoDelivered,
            _ when w.StartsWith("RTO", StringComparison.Ordinal) => ShipmentStatus.RtoInitiated,
            _ => null,
        };
    }

    private static void Party(Dictionary<string, object?> body, string prefix, PostalAddress a, string email)
    {
        body[prefix + "customer_name"] = a.Name;
        body[prefix + "last_name"] = "";
        body[prefix + "address"] = a.Line1;
        body[prefix + "address_2"] = a.Line2;
        body[prefix + "city"] = a.City;
        body[prefix + "state"] = IndianStates.Name(a.StateCode);
        body[prefix + "country"] = "India";
        body[prefix + "pincode"] = a.Pin;
        body[prefix + "email"] = email;
        body[prefix + "phone"] = a.Phone;
    }

    private static string Day(DateTimeOffset at) => at.ToOffset(TimeSpan.FromMinutes(330)).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    private static string Need(string? value, JsonElement json) => value is { Length: > 0 } ? value : throw Refused(json);

    // Shiprocket sometimes says no with a normal answer.
    private static IntegrationException Refused(JsonElement json) =>
        new($"Shiprocket said no: {ShopDb.Short(json.At("message").Text() ?? json.At("response", "data", "awb_assign_error").Text() ?? "no reason given", 250)}", passing: false);

    private async Task<JsonElement> SendAsync(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        var values = await integrations.GetAsync(Key, cancellationToken);
        values.EnsureReady();
        var account = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{values["Email"]}\n{values["Password"]}")));
        if (!Tokens.TryGetValue(account, out var known) || known.Until < clock.GetUtcNow())
        {
            var login = await http.JsonAsync(new HttpRequestMessage(HttpMethod.Post, new Uri(Base, "auth/login")) { Content = JsonContent.Create(new { email = values["Email"], password = values["Password"] }) }, Name, cancellationToken);
            known = (login.At("token").Text() ?? throw new IntegrationException("Shiprocket didn't let the shop in. Check the API user.", passing: false), clock.GetUtcNow().AddDays(8));
            Tokens[account] = known;
        }

        var request = new HttpRequestMessage(method, new Uri(Base, path)) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", known.Token);
        try
        {
            return await http.JsonAsync(request, Name, cancellationToken);
        }
        catch (IntegrationException ex) when (ex.Message.Contains("answered 401", StringComparison.Ordinal))
        {
            Tokens.TryRemove(account, out _); // The next try signs in again.
            throw new IntegrationException(ex.Message, passing: true, ex);
        }
    }
}
