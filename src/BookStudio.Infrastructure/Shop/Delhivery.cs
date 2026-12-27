using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BookStudio.Core.Shop;
using Microsoft.Extensions.Configuration;

namespace BookStudio.Infrastructure.Shop;

/// <summary>Delhivery's own API (https://one.delhivery.com/developer-portal/documents). Written from its documents; every
/// call still has to be tried once with the owner's own account, see docs/ecommerce/ECOMMERCE_EXTERNAL_INTEGRATION_SETUP.md.</summary>
public sealed class DelhiveryProvider(HttpClient http, IntegrationStore integrations, IConfiguration configuration, TimeProvider clock) : IShippingProvider
{
    public string Key => IntegrationStore.Delhivery;
    public string Name => "Delhivery";
    public ShippingCan Can => ShippingCan.Rates | ShippingCan.Create | ShippingCan.Label | ShippingCan.Pickup | ShippingCan.Cancel | ShippingCan.Track | ShippingCan.Return;

    public async Task<IReadOnlyList<CourierRate>> RatesAsync(RateQuestion q, CancellationToken cancellationToken = default)
    {
        var pin = await SendAsync(HttpMethod.Get, $"c/api/pin-codes/json/?filter_codes={Uri.EscapeDataString(q.ToPin)}", null, cancellationToken);
        if (!string.Equals(pin.At("delivery_codes", "0", "postal_code", "pre_paid").Text(), "Y", StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        var grams = Math.Max(q.WeightGrams, (int)Math.Ceiling(q.LengthCm * q.WidthCm * q.HeightCm / 5)); // the bigger of weight and size (volume / 5000 kg)
        var json = await SendAsync(HttpMethod.Get, $"api/kinko/v1/invoice/charges/.json?md=S&ss=Delivered&pt=Pre-paid&d_pin={Uri.EscapeDataString(q.ToPin)}&o_pin={Uri.EscapeDataString(q.FromPin)}&cgm={grams}", null, cancellationToken);
        return (json.At("0", "total_amount").Number() ?? json.At("total_amount").Number()) is { } price ? [new CourierRate("S", "Delhivery", price, null)] : [];
    }

    public async Task<ParcelMade> CreateAsync(ParcelRequest r, CancellationToken cancellationToken = default)
    {
        var (s, o, from) = (r.Shipment, r.Order, r.From);
        if (string.IsNullOrWhiteSpace(from.DelhiveryPickup))
        {
            throw new ShopRuleException("Type the warehouse's pickup name, exactly as registered with Delhivery.");
        }

        var values = await integrations.GetAsync(Key, cancellationToken);
        var data = new
        {
            pickup_location = new { name = from.DelhiveryPickup },
            shipments = new[]
            {
                new Dictionary<string, object?>
                {
                    ["name"] = o.Address.Name, ["add"] = Clean($"{o.Address.Line1} {o.Address.Line2}"), ["pin"] = o.Address.Pin, ["city"] = o.Address.City, ["state"] = IndianStates.Name(o.Address.StateCode), ["country"] = "India", ["phone"] = o.Address.Phone,
                    ["order"] = s.Id.ToString("N")[^12..], ["payment_mode"] = s.IsReturn ? "Pickup" : "Prepaid", ["cod_amount"] = 0,
                    ["products_desc"] = Clean(ShopDb.Short(string.Join(", ", s.Items.Select(i => i.OrderItem!.Name)), 200)), ["hsn_code"] = s.Items[0].OrderItem!.HsnCode, ["quantity"] = s.Items.Sum(i => i.Quantity),
                    ["order_date"] = o.CreatedAt.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture), ["total_amount"] = s.Items.Sum(i => i.Quantity * i.OrderItem!.UnitPrice),
                    ["seller_name"] = Clean(r.Store.LegalName), ["seller_add"] = Clean(r.Store.Address), ["seller_gst_tin"] = r.Store.Gstin, ["client"] = values["ClientName"],
                    ["return_name"] = from.DelhiveryPickup, ["return_add"] = Clean(from.Address), ["return_city"] = from.City, ["return_state"] = from.State, ["return_pin"] = from.Pin, ["return_phone"] = from.Phone, ["return_country"] = "India",
                    ["weight"] = s.WeightGrams, ["shipment_length"] = s.LengthCm, ["shipment_width"] = s.WidthCm, ["shipment_height"] = s.HeightCm, ["shipping_mode"] = "Surface",
                },
            },
        };
        var json = await SendAsync(HttpMethod.Post, "api/cmu/create.json", new FormUrlEncodedContent(new Dictionary<string, string> { ["format"] = "json", ["data"] = JsonSerializer.Serialize(data) }), cancellationToken);
        var parcel = json.At("packages", "0");
        return parcel.At("waybill").Text() is { Length: > 0 } awb && parcel.At("status").Text() is not "Fail"
            ? new ParcelMade(json.At("upload_wbn").Text(), null, awb, "Delhivery", null)
            : throw new IntegrationException($"Delhivery said no: {ShopDb.Short(parcel.At("remarks", "0").Text() ?? json.At("rmk").Text() ?? "no reason given", 250)}", passing: false);
    }

    public Task<ParcelMade> AwbAsync(Shipment shipment, CancellationToken cancellationToken = default) => throw new ShopRuleException("Delhivery gives the parcel number at once.");

    public async Task<string> LabelAsync(Shipment s, CancellationToken cancellationToken = default)
    {
        var json = await SendAsync(HttpMethod.Get, $"api/p/packing_slip?wbns={Uri.EscapeDataString(s.Awb!)}&pdf=true", null, cancellationToken);
        return ShippingService.WebAddress(json.At("packages", "0", "pdf_download_link").Text()) ?? throw new IntegrationException("Delhivery gave no label. Try again in a minute.", passing: true);
    }

    public async Task<DateTimeOffset?> PickupAsync(Shipment s, Warehouse from, DateTimeOffset wanted, CancellationToken cancellationToken = default)
    {
        var at = wanted.ToOffset(TimeSpan.FromMinutes(330));
        await SendAsync(HttpMethod.Post, "fm/request/new/", JsonContent.Create(new
        {
            pickup_time = at.ToString("HH:mm:ss", CultureInfo.InvariantCulture), pickup_date = at.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), pickup_location = from.DelhiveryPickup, expected_package_count = 1,
        }), cancellationToken);
        return wanted;
    }

    public Task<string> ManifestAsync(Shipment shipment, CancellationToken cancellationToken = default) => throw new ShopRuleException("Delhivery has no manifest to print. The label is enough.");

    public async Task CancelAsync(Shipment s, CancellationToken cancellationToken = default)
    {
        var json = await SendAsync(HttpMethod.Post, "api/p/edit", JsonContent.Create(new { waybill = s.Awb, cancellation = "true" }), cancellationToken);
        if (json.At("status").ValueKind == JsonValueKind.False || string.Equals(json.At("status").Text(), "Failure", StringComparison.OrdinalIgnoreCase))
        {
            throw new IntegrationException($"Delhivery didn't cancel: {ShopDb.Short(json.At("remark").Text() ?? json.At("error").Text(), 200)}", passing: false);
        }
    }

    public async Task<IReadOnlyList<TrackingNews>> TrackAsync(Shipment s, CancellationToken cancellationToken = default)
    {
        var json = await SendAsync(HttpMethod.Get, $"api/v1/packages/json/?waybill={Uri.EscapeDataString(s.Awb!)}", null, cancellationToken);
        var parcel = json.At("ShipmentData", "0", "Shipment");
        var news = parcel.At("Scans") is { ValueKind: JsonValueKind.Array } scans
            ? scans.EnumerateArray().Select(x => x.At("ScanDetail")).Select(x => new TrackingNews(null, x.At("Instructions").Text() ?? x.At("Scan").Text() ?? "", x.At("ScannedLocation").Text(), ShippingService.IndianTime(x.At("ScanDateTime").Text()) ?? clock.GetUtcNow())).ToList()
            : [];
        if (Read(parcel.At("Status"), s.IsReturn, clock.GetUtcNow()) is { } now)
        {
            news.Add(now);
        }

        return news;
    }

    public Task TestAsync(CancellationToken cancellationToken = default) => SendAsync(HttpMethod.Get, "c/api/pin-codes/json/?filter_codes=600001", null, cancellationToken);

    /// <summary>Reads Delhivery's status object, which looks the same in tracking and in its webhook.</summary>
    public static TrackingNews? Read(JsonElement status, bool isReturn, DateTimeOffset now) =>
        status.At("Status").Text() is { Length: > 0 } words
            ? new TrackingNews(Status(words, status.At("StatusType").Text(), isReturn), status.At("Instructions").Text() is { Length: > 0 } more ? $"{words}: {more}" : words, status.At("StatusLocation").Text(), ShippingService.IndianTime(status.At("StatusDateTime").Text()) ?? now)
            : null;

    /// <summary>Delhivery's status and its type (UD on the way out, RT on the way back, DL ended, PP and PU a pickup from a customer).</summary>
    public static ShipmentStatus? Status(string words, string? type, bool isReturn) => (words.Trim().ToUpperInvariant(), type?.Trim().ToUpperInvariant()) switch
    {
        ("DELIVERED", _) => isReturn ? ShipmentStatus.Returned : ShipmentStatus.Delivered,
        ("DTO", _) => ShipmentStatus.Returned,
        ("RTO", _) => ShipmentStatus.RtoDelivered,
        ("CANCELED" or "CANCELLED" or "CLOSED", _) => ShipmentStatus.Cancelled,
        (_, "RT") => ShipmentStatus.RtoInitiated,
        ("OUT FOR DELIVERY" or "DISPATCHED", _) => isReturn ? ShipmentStatus.ReturnInTransit : ShipmentStatus.OutForDelivery,
        ("IN TRANSIT" or "PENDING", _) => isReturn ? ShipmentStatus.ReturnInTransit : ShipmentStatus.InTransit,
        ("PICKED UP", _) => isReturn ? ShipmentStatus.ReturnInTransit : ShipmentStatus.Shipped,
        ("SCHEDULED" or "OPEN" or "NOT PICKED", _) => ShipmentStatus.PickupScheduled,
        _ => null,
    };

    // Delhivery refuses these signs inside the data.
    private static string Clean(string text) => text.Replace('&', ' ').Replace('#', ' ').Replace('%', ' ').Replace(';', ' ').Replace('\\', ' ').Trim();

    private async Task<JsonElement> SendAsync(HttpMethod method, string path, HttpContent? body, CancellationToken cancellationToken)
    {
        var values = await integrations.GetAsync(Key, cancellationToken);
        values.EnsureReady();
        var host = configuration["Shop:delhivery:BaseUrl"] ?? (values.Live ? "https://track.delhivery.com/" : "https://staging-express.delhivery.com/");
        var request = new HttpRequestMessage(method, new Uri(new Uri(host), path)) { Content = body };
        request.Headers.Authorization = new AuthenticationHeaderValue("Token", values["Token"]);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return await http.JsonAsync(request, Name, cancellationToken);
    }
}

/// <summary>A parcel the owner takes to a courier or post office. The shop only keeps what the owner types.</summary>
public sealed class ManualProvider : IShippingProvider
{
    public const string Manual = "manual";
    public string Key => Manual;
    public string Name => "By hand (your own courier)";
    public ShippingCan Can => ShippingCan.Create | ShippingCan.Cancel | ShippingCan.Return;

    public Task<ParcelMade> CreateAsync(ParcelRequest request, CancellationToken cancellationToken = default) =>
        request.Shipment is { CourierName.Length: > 0, Awb.Length: > 0 } s ? Task.FromResult(new ParcelMade(null, null, s.Awb, s.CourierName, s.Cost)) : throw new ShopRuleException("Type the courier's name and the parcel number from the receipt.", "awb");

    public Task<IReadOnlyList<CourierRate>> RatesAsync(RateQuestion question, CancellationToken cancellationToken = default) => throw No();
    public Task<ParcelMade> AwbAsync(Shipment shipment, CancellationToken cancellationToken = default) => throw No();
    public Task<string> LabelAsync(Shipment shipment, CancellationToken cancellationToken = default) => throw No();
    public Task<DateTimeOffset?> PickupAsync(Shipment shipment, Warehouse from, DateTimeOffset wanted, CancellationToken cancellationToken = default) => throw No();
    public Task<string> ManifestAsync(Shipment shipment, CancellationToken cancellationToken = default) => throw No();
    public Task CancelAsync(Shipment shipment, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task<IReadOnlyList<TrackingNews>> TrackAsync(Shipment shipment, CancellationToken cancellationToken = default) => throw No();
    public Task TestAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    private static ShopRuleException No() => new("This isn't possible for a parcel sent by hand.");
}
