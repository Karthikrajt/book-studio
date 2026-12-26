namespace BookStudio.Core.Ai;

public enum PictureOrderState
{
    /// <summary>Ordered, not drawn yet.</summary>
    Waiting,

    /// <summary>Drawn: it can be collected.</summary>
    Ready,

    /// <summary>The service didn't draw it and charged nothing. The page is drawn at the normal price instead.</summary>
    Refused,
}

/// <summary>One picture ordered at half price, which the drawing service may take up to a day to draw. It is kept so a
/// restart never orders (and pays for) the same picture twice.</summary>
public sealed class PictureOrder
{
    public const int MaxPurposeLength = 200;
    public const int MaxProblemLength = 500;

    /// <summary>In the book's note while it waits for its orders.</summary>
    public const string WaitingWords = " at half price.";

    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid BookId { get; set; }

    /// <summary>What the picture is for, such as "story picture page 4": a book has one open order for each.</summary>
    public string Purpose { get; set; } = "";

    /// <summary>The service's id. Null when the app stopped before the service answered.</summary>
    public string? RemoteId { get; set; }

    public PictureOrderState State { get; set; }
    public string? Problem { get; set; }

    /// <summary>The Cost row that holds the estimate until the real cost is known.</summary>
    public Guid CostId { get; set; }

    public DateTimeOffset OrderedAt { get; set; }

    /// <summary>When the book's work was started again for this order.</summary>
    public DateTimeOffset? ResumedAt { get; set; }

    /// <summary>When the order was finished with: its picture is on a page, or the page was drawn another way.</summary>
    public DateTimeOffset? UsedAt { get; set; }
}

/// <summary>A picture was ordered at half price and is not ready yet. Not an error: the book goes on when it is.</summary>
public sealed class PictureWaitingException() : Exception("The picture was ordered at half price and is not ready yet.");
