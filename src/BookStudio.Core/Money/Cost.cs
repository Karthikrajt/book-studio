namespace BookStudio.Core.Money;

/// <summary>What one paid AI call cost. Written before its result is used.</summary>
public sealed class Cost
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid? BookId { get; set; }

    /// <summary>"text", "image" or "vision".</summary>
    public string Service { get; set; } = "";
    public string Provider { get; set; } = "";
    public string Model { get; set; } = "";

    /// <summary>What the call was for, such as "line art page 4".</summary>
    public string Purpose { get; set; } = "";
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public int Images { get; set; }
    public decimal AmountUsd { get; set; }

    /// <summary>The estimate the spending guard reserved before the call (list price), to compare with the actual cost.</summary>
    public decimal? EstimateUsd { get; set; }
    public decimal AmountInr { get; set; }
    public DateTimeOffset At { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>Money a store paid for a book.</summary>
public sealed class Sale
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid? BookId { get; set; }
    public Publishing.Store Store { get; set; }

    /// <summary>The store's id for the item (ASIN, ISBN, Etsy listing id).</summary>
    public string StoreItemId { get; set; } = "";
    public DateOnly Date { get; set; }
    public int Units { get; set; }
    public decimal Revenue { get; set; }
    public string Currency { get; set; } = "USD";

    /// <summary>The same revenue in rupees, using the rate on the day it was imported.</summary>
    public decimal RevenueInr { get; set; }

    /// <summary>The store's id for this order line (Etsy transaction id) when the sale was imported, so an
    /// import run twice never counts it twice. Null for sales typed in by hand.</summary>
    public string? StoreLineId { get; set; }
}
