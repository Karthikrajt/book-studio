namespace BookStudio.Core.Shop;

/// <summary>What kind of thing the gift shop sells.</summary>
public enum ProductType
{
    PhysicalBook,
    DigitalBook,
    ActivityBook,
    StoryBook,
    GiftItem,
    Toy,
    Stationery,
    ActivityKit,
    Bundle,
    Custom,
}

public enum ProductStatus
{
    /// <summary>Being prepared. Customers can't see it.</summary>
    Draft,

    /// <summary>On sale.</summary>
    Active,

    /// <summary>Taken off sale for now.</summary>
    Inactive,

    /// <summary>Gone for good. Old orders keep their own copy of its name and price.</summary>
    Archived,
}

/// <summary>A shelf of the shop. The three the landing page knows (books, toys, gifts) are the top ones.</summary>
public sealed class Category
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";
    public string? Description { get; set; }
    public Guid? ParentId { get; set; }
    public int Sort { get; set; }
    public bool Active { get; set; } = true;
}

/// <summary>A tax category: a rate the owner entered, with its HSN or SAC code. No rate is built into the code.</summary>
public sealed class TaxCategory
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Name { get; set; } = "";
    public string HsnCode { get; set; } = "";

    /// <summary>The full GST rate in percent. Within one state it is split into CGST and SGST.</summary>
    public decimal RatePercent { get; set; }
    public bool Active { get; set; } = true;
}

/// <summary>Something customers see on one page. What they buy is one of its <see cref="Variants"/>.</summary>
public sealed class Product
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public ProductType Type { get; set; }
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";
    public string ShortDescription { get; set; } = "";
    public string Description { get; set; } = "";
    public Guid CategoryId { get; set; }
    public Category? Category { get; set; }
    public string? Brand { get; set; }
    public Guid? TaxCategoryId { get; set; }
    public TaxCategory? TaxCategory { get; set; }

    /// <summary>The Book Studio book this product sells. Null for everything else.</summary>
    public Guid? BookId { get; set; }
    public ProductStatus Status { get; set; }

    public string? AgeRange { get; set; }
    public string? Language { get; set; }
    public string? Theme { get; set; }

    /// <summary>What the parcel or file holds, one line each.</summary>
    public List<string> Contents { get; set; } = [];

    /// <summary>For books: how AI was used, copied from the book's approved listing and always shown.</summary>
    public string? AiDisclosure { get; set; }
    public string? SeoTitle { get; set; }
    public string? SeoDescription { get; set; }

    public List<ProductVariant> Variants { get; set; } = [];
    public List<ProductImage> Images { get; set; } = [];
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? DeletedAt { get; set; }

    /// <summary>What still stops this product from going on sale, in words for the owner. Empty means it can.</summary>
    public IReadOnlyList<string> Missing(bool gstRegistered)
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(Name)) missing.Add("A name");
        if (string.IsNullOrWhiteSpace(Description)) missing.Add("A description");
        if (Images.Count == 0) missing.Add("A picture");
        var live = Variants.Where(v => v.Active).ToList();
        if (live.Count == 0) missing.Add("Something to buy (a variant with a price)");
        if (live.Exists(v => v.Price <= 0)) missing.Add("A price above zero");
        if (live.Exists(v => v.IsDigital && string.IsNullOrEmpty(v.DigitalFile))) missing.Add("The file of the digital version");
        if (live.Exists(v => !v.IsDigital && v.WeightGrams <= 0)) missing.Add("The packed weight, for the delivery charge");
        if (gstRegistered && TaxCategoryId is null) missing.Add("A tax category");
        if (BookId is not null && string.IsNullOrWhiteSpace(AiDisclosure)) missing.Add("The AI disclosure of the book");
        return missing;
    }
}

/// <summary>One thing with its own price and stock: a paperback, a PDF, a colour, a size. Every product has at least one.</summary>
public sealed class ProductVariant
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid ProductId { get; set; }
    public Product? Product { get; set; }

    /// <summary>Such as "Paperback" or "PDF to print".</summary>
    public string Name { get; set; } = "";
    public string Sku { get; set; } = "";
    public string? Isbn { get; set; }

    /// <summary>The normal price in rupees, with tax inside, as Indian price labels show it.</summary>
    public decimal Price { get; set; }
    public decimal? SalePrice { get; set; }

    /// <summary>What it costs us. Never sent to customers.</summary>
    public decimal? CostPrice { get; set; }

    /// <summary>The costs, other shops' prices and target profit typed on the Smart pricing page, as JSON.</summary>
    public string? PricingJson { get; set; }
    public int WeightGrams { get; set; }
    public decimal LengthCm { get; set; }
    public decimal WidthCm { get; set; }
    public decimal HeightCm { get; set; }

    /// <summary>A file to download. It is never posted, never has stock and never adds a delivery charge.</summary>
    public bool IsDigital { get; set; }

    /// <summary>The path of the file in the file store.</summary>
    public string? DigitalFile { get; set; }
    public bool Active { get; set; } = true;
    public int LowStockAt { get; set; } = 5;
    public int Sort { get; set; }

    /// <summary>For a bundle: what it is made of. Selling one takes these from the stock.</summary>
    public List<BundlePart> Parts { get; set; } = [];

    public decimal CurrentPrice => SalePrice is { } sale && sale > 0 && sale < Price ? sale : Price;
}

public sealed class BundlePart
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid BundleVariantId { get; set; }
    public Guid PartVariantId { get; set; }
    public ProductVariant? Part { get; set; }
    public int Quantity { get; set; } = 1;
}

public sealed class ProductImage
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid ProductId { get; set; }

    /// <summary>A file name under /api/v1/images, or the path of a picture that comes with the shop page.</summary>
    public string Url { get; set; } = "";
    public string Alt { get; set; } = "";
    public int Sort { get; set; }
}

public enum BookDecision
{
    Waiting,
    Approved,
    Rejected,
}

/// <summary>A finished Book Studio book as the shop's admin sees it: waiting, approved or turned down for sale. There is
/// one per book, so a book can never become two products.</summary>
public sealed class BookOffer
{
    /// <summary>The Book Studio book's own id.</summary>
    public Guid BookId { get; set; }
    public string Title { get; set; } = "";
    public string? Subtitle { get; set; }
    public string BookType { get; set; } = "";
    public string BookStatus { get; set; } = "";
    public string Language { get; set; } = "";
    public string AgeRange { get; set; } = "";
    public int VersionNumber { get; set; }
    public BookDecision Decision { get; set; }
    public string? DecisionNote { get; set; }
    public string? DecidedBy { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public Guid? ProductId { get; set; }

    /// <summary>The book's version when it was approved for the shop. A newer one in Book Studio shows as "changed".</summary>
    public int? ApprovedVersion { get; set; }

    /// <summary>False when the book left Book Studio's finished list (rejected or retired).</summary>
    public bool Published { get; set; } = true;
    public string? SyncError { get; set; }
    public DateTimeOffset FirstSeenAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset SyncedAt { get; set; } = DateTimeOffset.UtcNow;
}

public enum ReviewStatus
{
    Waiting,
    Shown,
    Hidden,
}

/// <summary>A review by someone who bought the product. Nobody else can write one.</summary>
public sealed class ProductReview
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid ProductId { get; set; }
    public Product? Product { get; set; }
    public string UserId { get; set; } = "";
    public Guid OrderId { get; set; }
    public string AuthorName { get; set; } = "";
    public int Stars { get; set; }
    public string Text { get; set; } = "";
    public string? Reply { get; set; }
    public ReviewStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
