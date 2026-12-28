namespace BookStudio.Core.Shop;

public sealed class Warehouse
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
    public string ContactName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Address { get; set; } = "";
    public string City { get; set; } = "";
    public string State { get; set; } = "";
    public string Pin { get; set; } = "";

    /// <summary>The name each courier company knows this pickup place by. They must match exactly, capital letters too.</summary>
    public string? ShiprocketPickup { get; set; }
    public string? DelhiveryPickup { get; set; }
    public bool Active { get; set; } = true;
    public bool IsDefault { get; set; }
    public List<WarehouseLocation> Locations { get; set; } = [];
}

/// <summary>A town or city the owner's address lists offer. Addresses keep the name as text, so a change here never touches an order.</summary>
public sealed class Town
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>The GST code of its state (<see cref="IndianStates"/>).</summary>
    public string StateCode { get; set; } = "";
    public string Name { get; set; } = "";
    public List<TownArea> Areas { get; set; } = [];
}

/// <summary>A part of a town with its PIN code, such as "T Nagar, 600017".</summary>
public sealed class TownArea
{
    public string Name { get; set; } = "";
    public string Pin { get; set; } = "";
}

/// <summary>A place inside a warehouse, such as "Shelf A2".</summary>
public sealed class WarehouseLocation
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid WarehouseId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
}

/// <summary>How many pieces of one variant are in one warehouse. Changed only by the stock service, which writes a
/// <see cref="StockMove"/> for every change.</summary>
public sealed class StockLevel
{
    public Guid VariantId { get; set; }
    public ProductVariant? Variant { get; set; }
    public Guid WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }
    public Guid? LocationId { get; set; }
    public int OnHand { get; set; }

    /// <summary>Kept aside for orders that are being paid.</summary>
    public int Reserved { get; set; }
    public int Damaged { get; set; }
    public int Available => OnHand - Reserved;
}

public enum StockMoveType
{
    Opening,
    Received,
    Adjustment,
    Reserved,
    Released,
    Sold,
    CancelledSale,
    Damaged,
    Returned,
    TransferOut,
    TransferIn,
    Reconciled,
}

/// <summary>One line of the stock history. Never changed or deleted.</summary>
public sealed class StockMove
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid VariantId { get; set; }
    public ProductVariant? Variant { get; set; }
    public Guid WarehouseId { get; set; }
    public StockMoveType Type { get; set; }

    /// <summary>For Reserved and Released these count the free pieces; for all others the pieces on the shelf.</summary>
    public int Before { get; set; }
    public int Change { get; set; }
    public int After { get; set; }

    /// <summary>The order, purchase order or transfer behind the change.</summary>
    public string? Reference { get; set; }
    public string By { get; set; } = "";
    public string? Remarks { get; set; }
    public DateTimeOffset At { get; set; } = DateTimeOffset.UtcNow;
}

public enum ReservationStatus
{
    Held,

    /// <summary>Paid: the pieces have left the stock.</summary>
    Committed,
    Released,
}

public sealed class StockReservation
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid OrderId { get; set; }
    public Guid VariantId { get; set; }
    public Guid WarehouseId { get; set; }
    public int Quantity { get; set; }
    public ReservationStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class Supplier
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Name { get; set; } = "";
    public string ContactName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string Address { get; set; } = "";
    public string? Gstin { get; set; }
    public string? Notes { get; set; }
    public bool Active { get; set; } = true;
}

public enum PurchaseOrderStatus
{
    Draft,
    Ordered,
    PartlyReceived,
    Received,
    Cancelled,
}

public sealed class PurchaseOrder
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Number { get; set; } = "";
    public Guid SupplierId { get; set; }
    public Supplier? Supplier { get; set; }
    public Guid WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }
    public PurchaseOrderStatus Status { get; set; }
    public DateOnly? ExpectedOn { get; set; }
    public string? Notes { get; set; }
    public string CreatedBy { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public List<PurchaseOrderItem> Items { get; set; } = [];
    public List<GoodsReceipt> Receipts { get; set; } = [];
    public List<SupplierPayment> Payments { get; set; } = [];
    public decimal Total => Items.Sum(i => i.Quantity * i.UnitCost);
}

public sealed class PurchaseOrderItem
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid PurchaseOrderId { get; set; }
    public Guid VariantId { get; set; }
    public ProductVariant? Variant { get; set; }
    public int Quantity { get; set; }
    public int Received { get; set; }
    public decimal UnitCost { get; set; }
}

/// <summary>A goods received note: what arrived for a purchase order, and when.</summary>
public sealed class GoodsReceipt
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Number { get; set; } = "";
    public Guid PurchaseOrderId { get; set; }
    public string By { get; set; } = "";
    public string? Notes { get; set; }
    public DateTimeOffset At { get; set; } = DateTimeOffset.UtcNow;
    public List<GoodsReceiptItem> Items { get; set; } = [];
}

public sealed class GoodsReceiptItem
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid GoodsReceiptId { get; set; }
    public Guid VariantId { get; set; }
    public int Good { get; set; }
    public int Damaged { get; set; }
}

public sealed class SupplierPayment
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid PurchaseOrderId { get; set; }
    public decimal Amount { get; set; }
    public DateOnly PaidOn { get; set; }
    public string Reference { get; set; } = "";
    public string By { get; set; } = "";
}
