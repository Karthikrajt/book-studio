namespace BookStudio.Core.Shop;

public enum OrderStatus
{
    PendingPayment,
    Confirmed,
    Processing,
    Packed,
    Shipped,
    Delivered,
    Cancelled,
    ReturnRequested,
    Returned,
    PartiallyRefunded,
    Refunded,
}

/// <summary>The only moves an order may make between statuses. Everything that changes an order's status goes through here.</summary>
public static class OrderStatusRules
{
    private static readonly IReadOnlyDictionary<OrderStatus, OrderStatus[]> Allowed = new Dictionary<OrderStatus, OrderStatus[]>
    {
        [OrderStatus.PendingPayment] = [OrderStatus.Confirmed, OrderStatus.Cancelled],

        // Delivered straight away only for orders of files.
        [OrderStatus.Confirmed] = [OrderStatus.Processing, OrderStatus.Packed, OrderStatus.Delivered, OrderStatus.Cancelled],
        [OrderStatus.Processing] = [OrderStatus.Packed, OrderStatus.Cancelled],
        [OrderStatus.Packed] = [OrderStatus.Shipped, OrderStatus.Cancelled],

        // Returned without a request: the courier brought it back undelivered.
        [OrderStatus.Shipped] = [OrderStatus.Delivered, OrderStatus.Returned],
        [OrderStatus.Delivered] = [OrderStatus.ReturnRequested, OrderStatus.PartiallyRefunded, OrderStatus.Refunded],

        // Delivered again: the request was turned down or taken back.
        [OrderStatus.ReturnRequested] = [OrderStatus.Returned, OrderStatus.Delivered],
        [OrderStatus.Returned] = [OrderStatus.PartiallyRefunded, OrderStatus.Refunded],

        // Confirmed after Cancelled: the money arrived after the time to pay had run out, and the things were still there.
        [OrderStatus.Cancelled] = [OrderStatus.Confirmed, OrderStatus.PartiallyRefunded, OrderStatus.Refunded],
        [OrderStatus.PartiallyRefunded] = [OrderStatus.Refunded, OrderStatus.ReturnRequested],
        [OrderStatus.Refunded] = [],
    };

    public static bool CanMove(OrderStatus from, OrderStatus to) => Allowed[from].Contains(to);

    public static IReadOnlyList<OrderStatus> NextStatuses(OrderStatus from) => Allowed[from];

    /// <summary>The customer may cancel until the parcel is packed.</summary>
    public static bool CustomerMayCancel(OrderStatus status) =>
        status is OrderStatus.PendingPayment or OrderStatus.Confirmed or OrderStatus.Processing;
}

/// <summary>An address as it was when the order was made.</summary>
public sealed class PostalAddress
{
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Line1 { get; set; } = "";
    public string Line2 { get; set; } = "";
    public string City { get; set; } = "";

    /// <summary>The two-digit GST state code (<see cref="IndianStates"/>). It decides CGST + SGST or IGST.</summary>
    public string StateCode { get; set; } = "";
    public string Pin { get; set; } = "";
}

public sealed class Order
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>What customers see, such as DR-7KQ2M9XA. Random, so nobody can guess another order's number.</summary>
    public string Number { get; set; } = "";

    /// <summary>Null for a guest.</summary>
    public string? UserId { get; set; }
    public string Email { get; set; } = "";
    public PostalAddress Address { get; set; } = new();
    public string? BuyerGstin { get; set; }
    public OrderStatus Status { get; private set; } = OrderStatus.PendingPayment;
    public string? CancelReason { get; set; }

    // All money is in rupees, with tax inside the prices.
    public decimal Subtotal { get; set; }
    public decimal Discount { get; set; }
    public decimal Shipping { get; set; }
    public decimal ShippingTax { get; set; }
    public decimal Tax { get; set; }
    public decimal Total { get; set; }
    public decimal Paid { get; set; }
    public decimal Refunded { get; set; }
    public Guid? CouponId { get; set; }
    public string? CouponCode { get; set; }
    public string? ShippingOption { get; set; }

    /// <summary>The same key sent twice makes one order, so a double tap can't buy twice.</summary>
    public string? RequestKey { get; set; }
    public string? CustomerNote { get; set; }

    /// <summary>The gift pack enquiry this order was made from.</summary>
    public Guid? EnquiryId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ConfirmedAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }

    /// <summary>When the kept stock goes back if the order is not paid.</summary>
    public DateTimeOffset ExpiresAt { get; set; }
    public List<OrderItem> Items { get; set; } = [];
    public List<OrderEvent> Events { get; set; } = [];

    public bool NeedsDelivery => Items.Exists(i => !i.IsDigital);

    /// <summary>Moves the order on and writes it in its history. Throws when the move isn't allowed.</summary>
    public void MoveTo(OrderStatus next, string by, string? note, DateTimeOffset now)
    {
        if (!OrderStatusRules.CanMove(Status, next))
        {
            throw new ShopRuleException($"An order can't go from {Status} to {next}.");
        }

        if (next == OrderStatus.Delivered && Status == OrderStatus.Confirmed && NeedsDelivery)
        {
            throw new ShopRuleException("Only an order of files can go straight to Delivered.");
        }

        Events.Add(new OrderEvent { OrderId = Id, From = Status, To = next, By = by, Note = note, At = now });
        Status = next;
        if (next == OrderStatus.Confirmed) ConfirmedAt = now;
        if (next == OrderStatus.Delivered) DeliveredAt ??= now;
    }
}

/// <summary>One line of an order, with everything copied, so later changes to the product don't change old orders.</summary>
public sealed class OrderItem
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid OrderId { get; set; }
    public Guid? ProductId { get; set; }
    public Guid? VariantId { get; set; }
    public Guid? BookId { get; set; }
    public string Name { get; set; } = "";
    public string VariantName { get; set; } = "";
    public string Sku { get; set; } = "";
    public string? Isbn { get; set; }
    public string CategoryName { get; set; } = "";
    public string? ImageUrl { get; set; }
    public bool IsDigital { get; set; }
    public string? DigitalFile { get; set; }
    public int WeightGrams { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal? UnitCost { get; set; }
    public decimal Discount { get; set; }
    public string HsnCode { get; set; } = "";
    public decimal TaxRate { get; set; }
    public decimal Taxable { get; set; }
    public decimal Cgst { get; set; }
    public decimal Sgst { get; set; }
    public decimal Igst { get; set; }

    /// <summary>What the customer pays for this line, after the discount and with tax.</summary>
    public decimal Total { get; set; }
}

public sealed class OrderEvent
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid OrderId { get; set; }
    public OrderStatus? From { get; set; }
    public OrderStatus To { get; set; }
    public string By { get; set; } = "";
    public string? Note { get; set; }
    public DateTimeOffset At { get; set; } = DateTimeOffset.UtcNow;
}

public enum ReturnStatus
{
    Requested,
    Approved,
    Rejected,
    Received,
}

public sealed class ReturnRequest
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid OrderId { get; set; }
    public Order? Order { get; set; }
    public string Reason { get; set; } = "";
    public ReturnStatus Status { get; set; }
    public string? Answer { get; set; }
    public string? DecidedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? DecidedAt { get; set; }
}

public sealed class CartItem
{
    public string UserId { get; set; } = "";
    public Guid VariantId { get; set; }
    public ProductVariant? Variant { get; set; }
    public int Quantity { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class WishlistItem
{
    public string UserId { get; set; } = "";
    public Guid ProductId { get; set; }
    public Product? Product { get; set; }
    public DateTimeOffset AddedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>An address a signed-in customer saved.</summary>
public sealed class CustomerAddress
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string UserId { get; set; } = "";
    public string Label { get; set; } = "";
    public PostalAddress Address { get; set; } = new();
    public bool IsDefault { get; set; }
}

/// <summary>A rule of the shop stopped something. The message is safe to show.</summary>
public sealed class ShopRuleException(string message, string? field = null) : Exception(message)
{
    /// <summary>The form field the message is about, if there is one.</summary>
    public string? Field { get; } = field;
}
