namespace BookStudio.Core.Shop;

public enum ShipmentStatus
{
    Pending,
    ReadyToPack,
    Packed,
    ShipmentCreated,
    AwbGenerated,
    PickupScheduled,
    Shipped,
    InTransit,
    OutForDelivery,
    Delivered,
    DeliveryFailed,
    ReturnRequested,
    ReturnInTransit,
    Returned,
    RtoInitiated,
    RtoDelivered,
    Cancelled,
}

public static class ShipmentRules
{
    private static readonly ShipmentStatus[] Ended =
        [ShipmentStatus.Delivered, ShipmentStatus.Returned, ShipmentStatus.RtoDelivered, ShipmentStatus.Cancelled];

    /// <summary>Whether news from a courier may change the status. Late and repeated news never takes a parcel back: a
    /// parcel that has arrived stays arrived, and one that is on its way doesn't become "packed" again.</summary>
    public static bool Accepts(ShipmentStatus now, ShipmentStatus news) =>
        now != news && !Ended.Contains(now) && (Step(news) >= Step(now) || Ended.Contains(news));

    /// <summary>The courier has the parcel, so it can't be cancelled any more.</summary>
    public static bool HasLeft(ShipmentStatus status) => Step(status) >= Step(ShipmentStatus.Shipped);

    public static bool IsOver(ShipmentStatus status) => Ended.Contains(status);

    // Out for delivery, failed and on the way can follow each other in any order.
    private static int Step(ShipmentStatus status) => status switch
    {
        ShipmentStatus.Pending => 0,
        ShipmentStatus.ReadyToPack => 1,
        ShipmentStatus.Packed => 2,
        ShipmentStatus.ShipmentCreated or ShipmentStatus.ReturnRequested => 3,
        ShipmentStatus.AwbGenerated => 4,
        ShipmentStatus.PickupScheduled => 5,
        ShipmentStatus.Shipped => 6,
        ShipmentStatus.InTransit or ShipmentStatus.OutForDelivery or ShipmentStatus.DeliveryFailed or ShipmentStatus.ReturnInTransit => 7,
        ShipmentStatus.RtoInitiated => 8,
        _ => 9,
    };
}

/// <summary>One parcel, to the customer or back from them.</summary>
public sealed class Shipment
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid OrderId { get; set; }
    public Order? Order { get; set; }

    /// <summary>The provider's key: "shiprocket", "delhivery" or "manual".</summary>
    public string Provider { get; set; } = "";
    public Guid WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }
    public bool IsReturn { get; set; }
    public ShipmentStatus Status { get; set; }
    public string? ProviderOrderId { get; set; }
    public string? ProviderShipmentId { get; set; }
    public string? Awb { get; set; }
    public string? CourierId { get; set; }
    public string? CourierName { get; set; }
    public string? TrackingUrl { get; set; }

    /// <summary>The label, saved in the file store or at the provider.</summary>
    public string? LabelUrl { get; set; }
    public string? ManifestUrl { get; set; }
    public DateTimeOffset? PickupAt { get; set; }
    public int WeightGrams { get; set; }
    public decimal LengthCm { get; set; }
    public decimal WidthCm { get; set; }
    public decimal HeightCm { get; set; }

    /// <summary>What the courier charges us.</summary>
    public decimal? Cost { get; set; }
    public string? LastError { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? DeliveredAt { get; set; }
    public DateTimeOffset? TrackedAt { get; set; }
    public List<ShipmentItem> Items { get; set; } = [];
    public List<ShipmentEvent> Events { get; set; } = [];
}

public sealed class ShipmentItem
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid ShipmentId { get; set; }
    public Guid OrderItemId { get; set; }
    public OrderItem? OrderItem { get; set; }
    public int Quantity { get; set; }
}

public sealed class ShipmentEvent
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid ShipmentId { get; set; }

    /// <summary>Made from the courier's own time, words and place, so the same news twice is saved once.</summary>
    public string Key { get; set; } = "";
    public ShipmentStatus Status { get; set; }
    public string Words { get; set; } = "";
    public string? Place { get; set; }
    public DateTimeOffset At { get; set; }
}

/// <summary>What a courier company's API can do. The shop only offers what is true here.</summary>
[Flags]
public enum ShippingCan
{
    Nothing = 0,
    Rates = 1,
    Create = 2,
    Label = 4,
    Pickup = 8,
    Manifest = 16,
    Cancel = 32,
    Track = 64,
    Return = 128,

    /// <summary>The parcel number (AWB) comes in a second step, when a courier is chosen.</summary>
    ChooseCourier = 256,
}

public sealed record RateQuestion(string FromPin, string ToPin, int WeightGrams, decimal LengthCm, decimal WidthCm, decimal HeightCm, decimal Value);

public sealed record CourierRate(string CourierId, string CourierName, decimal Price, int? Days);

/// <summary>Everything a courier needs to make a parcel.</summary>
public sealed record ParcelRequest(Shipment Shipment, Order Order, Warehouse From, StoreSettings Store);

public sealed record ParcelMade(string? ProviderOrderId, string? ProviderShipmentId, string? Awb, string? CourierName, decimal? Cost);

public sealed record TrackingNews(ShipmentStatus? Status, string Words, string? Place, DateTimeOffset At);

/// <summary>One courier company. A new one is a new class behind this interface; orders don't change.</summary>
public interface IShippingProvider
{
    string Key { get; }
    string Name { get; }
    ShippingCan Can { get; }
    Task<IReadOnlyList<CourierRate>> RatesAsync(RateQuestion question, CancellationToken cancellationToken = default);

    /// <summary>Tells the courier company about the parcel.</summary>
    Task<ParcelMade> CreateAsync(ParcelRequest request, CancellationToken cancellationToken = default);

    /// <summary>Gets the parcel's number (AWB) from the chosen courier, where that is a step of its own.</summary>
    Task<ParcelMade> AwbAsync(Shipment shipment, CancellationToken cancellationToken = default);
    Task<string> LabelAsync(Shipment shipment, CancellationToken cancellationToken = default);
    Task<DateTimeOffset?> PickupAsync(Shipment shipment, Warehouse from, DateTimeOffset wanted, CancellationToken cancellationToken = default);
    Task<string> ManifestAsync(Shipment shipment, CancellationToken cancellationToken = default);
    Task CancelAsync(Shipment shipment, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TrackingNews>> TrackAsync(Shipment shipment, CancellationToken cancellationToken = default);

    /// <summary>A real call that proves the account works. Throws when it doesn't.</summary>
    Task TestAsync(CancellationToken cancellationToken = default);
}
