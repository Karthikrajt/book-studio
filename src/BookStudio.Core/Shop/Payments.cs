namespace BookStudio.Core.Shop;

public enum PaymentStatus
{
    /// <summary>The payment company knows the order; the customer hasn't paid yet.</summary>
    Created,
    Captured,
    Failed,
    PartiallyRefunded,
    Refunded,
}

/// <summary>One try to pay an order. Card and UPI details are never stored: only the payment company's own ids.</summary>
public sealed class Payment
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid OrderId { get; set; }
    public Order? Order { get; set; }
    public string Provider { get; set; } = "Razorpay";
    public string ProviderOrderId { get; set; } = "";
    public string? ProviderPaymentId { get; set; }
    public string? Method { get; set; }
    public decimal Amount { get; set; }
    public decimal Refunded { get; set; }
    public PaymentStatus Status { get; set; }
    public string? Error { get; set; }
    public bool Live { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CapturedAt { get; set; }
    public List<Refund> Refunds { get; set; } = [];
}

public enum RefundStatus
{
    /// <summary>Saved, not sent to the payment company yet, or sent without a clear answer. It is sent again with the same key.</summary>
    Waiting,
    Pending,
    Processed,
    Failed,
}

public sealed class Refund
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid PaymentId { get; set; }
    public Payment? Payment { get; set; }
    public Guid OrderId { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = "";
    public string? ProviderRefundId { get; set; }
    public RefundStatus Status { get; set; }
    public string? Error { get; set; }
    public string By { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ProcessedAt { get; set; }
}

public enum WebhookStatus
{
    Received,
    Processed,

    /// <summary>Nothing in the shop belongs to it.</summary>
    Ignored,
    Failed,
}

/// <summary>A message from a payment or courier company. Its id is unique per company, so the same message counts once.</summary>
public sealed class WebhookEvent
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Source { get; set; } = "";
    public string EventId { get; set; } = "";
    public string Type { get; set; } = "";

    /// <summary>The message, encrypted: it holds customers' contact details.</summary>
    public string ProtectedPayload { get; set; } = "";
    public WebhookStatus Status { get; set; }
    public int Attempts { get; set; }
    public string? Error { get; set; }
    public DateTimeOffset ReceivedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ProcessedAt { get; set; }
}

/// <summary>What the payment company says about a payment.</summary>
public sealed record GatewayPayment(string Id, string? OrderId, string Status, decimal Amount, string Currency, string? Method, string? Error);

public sealed record GatewayRefund(string Id, string PaymentId, string Status, decimal Amount);

/// <summary>The payment company. The real one is Razorpay; tests use a fake.</summary>
public interface IPaymentGateway
{
    Task<string> CreateOrderAsync(string receipt, decimal amount, CancellationToken cancellationToken = default);
    Task<GatewayPayment> GetPaymentAsync(string paymentId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<GatewayPayment>> GetOrderPaymentsAsync(string providerOrderId, CancellationToken cancellationToken = default);
    Task<GatewayPayment> CaptureAsync(string paymentId, decimal amount, CancellationToken cancellationToken = default);

    /// <summary>The same <paramref name="key"/> twice gives one refund.</summary>
    Task<GatewayRefund> RefundAsync(string paymentId, decimal amount, string key, CancellationToken cancellationToken = default);
    Task<GatewayRefund> GetRefundAsync(string refundId, CancellationToken cancellationToken = default);
}
