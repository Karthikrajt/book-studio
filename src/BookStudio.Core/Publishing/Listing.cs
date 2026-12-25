namespace BookStudio.Core.Publishing;

/// <summary>The stores Book Studio sells through.</summary>
public enum Store
{
    Kdp,
    Etsy,
    GooglePlay,
    Draft2Digital,
    Gumroad,
}

/// <summary>The kind of product a listing sells.</summary>
public enum BookFormat
{
    Paperback,
    Ebook,
    PrintablePdf,
}

/// <summary>How the book's store page reads on one store, in one format.</summary>
public sealed class Listing
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid BookId { get; set; }
    public Store Store { get; set; }
    public BookFormat Format { get; set; }

    public string Title { get; set; } = "";
    public string? Subtitle { get; set; }
    public string Description { get; set; } = "";

    /// <summary>Exactly 7 for KDP; Etsy allows 13 tags.</summary>
    public List<string> Keywords { get; set; } = [];
    public List<string> Categories { get; set; } = [];

    public decimal Price { get; set; }
    public string Currency { get; set; } = "USD";

    /// <summary>AI-use answers for this book and format. Always shown in the listing and the KDP pack.</summary>
    public AiDisclosure AiDisclosure { get; set; } = new();

    /// <summary>The store's own id once published (ASIN, Etsy listing id).</summary>
    public string? StoreListingId { get; set; }

    /// <summary>The page buyers see, as the store gave it when the listing went live.</summary>
    public string? StoreUrl { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>How much AI was used. KDP asks about text, images and translation separately.</summary>
public enum AiUse
{
    None,

    /// <summary>AI made it and a person edited it (KDP: "AI-generated, with substantial edits").</summary>
    AiGeneratedWithEdits,

    /// <summary>AI made it with little or no editing.</summary>
    AiGenerated,
}

/// <summary>The AI-disclosure answers for one book and format.</summary>
public sealed class AiDisclosure
{
    public AiUse Text { get; set; } = AiUse.AiGeneratedWithEdits;
    public AiUse Images { get; set; } = AiUse.AiGenerated;
    public AiUse Translation { get; set; } = AiUse.None;

    /// <summary>The AI tools used, as stores ask for them, such as "OpenAI image model".</summary>
    public string Tools { get; set; } = "";

    /// <summary>A plain sentence for the listing description (Etsy, Apple and others ask for one).</summary>
    public string Statement { get; set; } = "";

    public static string Describe(AiUse use) => use switch
    {
        AiUse.None => "No AI used",
        AiUse.AiGeneratedWithEdits => "AI-generated, edited by a person",
        AiUse.AiGenerated => "AI-generated",
        _ => use.ToString(),
    };
}

public enum PublishJobStatus
{
    /// <summary>Waiting for its slot.</summary>
    Scheduled,

    /// <summary>The KDP pack is ready for the owner, or the store call is running.</summary>
    InProgress,

    /// <summary>Uploaded or pasted; the store is reviewing it.</summary>
    Submitted,
    Live,
    Failed,
    Cancelled,
}

/// <summary>One listing waiting for, or going through, publishing.</summary>
public sealed class PublishJob
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid ListingId { get; set; }
    public Listing? Listing { get; set; }
    public DateTimeOffset ScheduledFor { get; set; }
    public PublishJobStatus Status { get; set; } = PublishJobStatus.Scheduled;
    public int Attempts { get; set; }
    public string? StoreId { get; set; }
    public string? Error { get; set; }

    /// <summary>The owner's Gate 3 approval said this listing goes live by itself (Phase 26). False means a draft.</summary>
    public bool AutoRelease { get; set; }

    /// <summary>When the owner put the release on hold before its slot, or took the live listing off the store;
    /// null otherwise.</summary>
    public DateTimeOffset? HeldAt { get; set; }

    /// <summary>Finished steps, separated by commas: what the owner ticked on the KDP page, or which uploads to a
    /// store are done.</summary>
    public string? StepsDone { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>How many new titles were used against a store's weekly cap.</summary>
public sealed class PlatformQuota
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Store Store { get; set; }
    public BookFormat Format { get; set; }

    /// <summary>The start of the store's week, in UTC.</summary>
    public DateTimeOffset WeekStart { get; set; }
    public int Used { get; set; }
    public int Limit { get; set; }
}
