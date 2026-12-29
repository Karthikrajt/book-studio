namespace BookStudio.Core.Shop;

/// <summary>What the owner sets for the whole shop. One row, kept as JSON.</summary>
public sealed class StoreSettings
{
    /// <summary>Off until the owner opens the shop. While it is off nobody can order.</summary>
    public bool Open { get; set; }
    public string LegalName { get; set; } = "";
    public string Address { get; set; } = "";
    public string City { get; set; } = "";
    public string StateCode { get; set; } = "33";
    public string Pin { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";

    /// <summary>The number customers can write to on WhatsApp, with the country code and only digits (919876543210). Empty: no button in the shop.</summary>
    public string WhatsApp { get; set; } = "";

    /// <summary>The shop's own address on the internet, for links in emails and for sign-in with Google. No slash at the end.</summary>
    public string SiteUrl { get; set; } = "";

    /// <summary>Empty when the business isn't registered for GST; no tax is then shown or collected.</summary>
    public string Gstin { get; set; } = "";
    public string InvoicePrefix { get; set; } = "DRA";
    public decimal ShippingTaxPercent { get; set; }

    public bool GuestCheckout { get; set; } = true;
    public int MinutesToPay { get; set; } = 30;

    /// <summary>The delivery charge for one order, with tax inside. Null: not decided yet, so parcels can't be ordered.</summary>
    public decimal? DeliveryCharge { get; set; }
    public decimal? FreeDeliveryFrom { get; set; }

    /// <summary>Ask this courier company for the real price instead of using the fixed charge.</summary>
    public string? LiveRatesFrom { get; set; }

    /// <summary>Starts of PIN codes we don't deliver to, with commas.</summary>
    public string NoDeliveryPins { get; set; } = "";

    /// <summary>GST codes of the states we don't deliver to. PDFs can still be bought there.</summary>
    public List<string> NoDeliveryStates { get; set; } = [];
    public int ReturnDays { get; set; }

    /// <summary>Off: everything is the shop's own, so the admin shows no suppliers, purchase orders or their report.</summary>
    public bool BuysFromSuppliers { get; set; }

    /// <summary>Extra charges of one return gift pack, by name (theme, name, photo, pouch, cover, wrap). Empty: the prices in ecommerce/web/src/rules.js.</summary>
    public Dictionary<string, decimal> GiftCharges { get; set; } = [];

    /// <summary>The parts of the home page in their order, and the hidden ones. Empty means the approved order.</summary>
    public List<string> HomeSections { get; set; } = [];
    public List<string> HiddenSections { get; set; } = [];

    /// <summary>Policy texts the owner approved, by page. A page that isn't here shows as a draft.</summary>
    public Dictionary<string, string> Policies { get; set; } = [];

    /// <summary>Questions and answers, when the owner changed them.</summary>
    public List<ShopQuestion> Questions { get; set; } = [];

    /// <summary>Email domains that admins may sign in with through Google. Empty: any approved admin account.</summary>
    public List<string> AdminGoogleDomains { get; set; } = [];

    /// <summary>Admins need an authenticator code as well as their password.</summary>
    public bool AdminsNeedCode { get; set; }

    public bool GstRegistered => Gstin.Length > 0;

    /// <summary>What has to be filled in before the shop can open.</summary>
    public IReadOnlyList<string> MissingToOpen() =>
    [
        .. LegalName.Length == 0 ? ["The legal name of the business"] : Array.Empty<string>(),
        .. Address.Length == 0 || City.Length == 0 || Pin.Length == 0 ? ["The business address"] : Array.Empty<string>(),
        .. Email.Length == 0 || Phone.Length == 0 ? ["An email address and phone number for customers"] : Array.Empty<string>(),
        .. new[] { "terms", "privacy", "shipping", "returns", "refunds", "cancel", "contact" }
            .Where(p => !Policies.ContainsKey(p)).Select(p => $"Your approved text for the policy page “{p}”"),
    ];
}

public sealed record ShopQuestion(string Group, string Ask, string Answer);

/// <summary>A named JSON value of the shop, such as the store settings.</summary>
public sealed class ShopSetting
{
    public string Key { get; set; } = "";
    public string Json { get; set; } = "{}";
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>A connection to another company. Its secrets are encrypted and never shown again.</summary>
public sealed class Integration
{
    public string Key { get; set; } = "";
    public bool Enabled { get; set; }

    /// <summary>False: the company's test mode.</summary>
    public bool Live { get; set; }

    /// <summary>Values that aren't secret, such as a client id, as JSON.</summary>
    public string SettingsJson { get; set; } = "{}";
    public string? ProtectedSecrets { get; set; }
    public DateTimeOffset? LastOkAt { get; set; }
    public DateTimeOffset? LastErrorAt { get; set; }
    public string? LastError { get; set; }
    public DateTimeOffset? LastWebhookAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public enum InvoiceKind
{
    Invoice,
    CreditNote,
}

/// <summary>An invoice or credit note. The numbers run without gaps within a financial year.</summary>
public sealed class Invoice
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public InvoiceKind Kind { get; set; }
    public string Number { get; set; } = "";
    public Guid OrderId { get; set; }
    public Guid? RefundId { get; set; }
    public decimal Amount { get; set; }

    /// <summary>Everything printed on it, as it was that day.</summary>
    public string SnapshotJson { get; set; } = "{}";
    public DateTimeOffset IssuedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>The Indian financial year of a day, such as "26-27" (April to March).</summary>
    public static string FinancialYear(DateTimeOffset at)
    {
        var day = at.ToOffset(TimeSpan.FromMinutes(330));
        var start = day.Month >= 4 ? day.Year : day.Year - 1;
        return $"{start % 100:00}-{(start + 1) % 100:00}";
    }
}

/// <summary>The last number given out, per series and financial year.</summary>
public sealed class NumberSeries
{
    public string Key { get; set; } = "";
    public int Last { get; set; }
}

public enum EmailStatus
{
    Waiting,
    Sent,
    Failed,
}

/// <summary>An email to send, kept until it is sent and then as the log.</summary>
public sealed class EmailMessage
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string To { get; set; } = "";
    public string Template { get; set; } = "";
    public string Subject { get; set; } = "";

    /// <summary>Emptied after sending when it held a private link (password reset, email check).</summary>
    public string Html { get; set; } = "";
    public bool Private { get; set; }
    public EmailStatus Status { get; set; }
    public int Attempts { get; set; }
    public string? Error { get; set; }
    public Guid? OrderId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset NextTryAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? SentAt { get; set; }
}

/// <summary>The owner's own words for an email. Without a row the built-in words are used.</summary>
public sealed class EmailTemplate
{
    public string Key { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Body { get; set; } = "";
    public bool Enabled { get; set; } = true;
}

/// <summary>Something the shop's team should look at.</summary>
public sealed class AdminNotice
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Kind { get; set; } = "";
    public string Message { get; set; } = "";
    public string? Link { get; set; }
    public DateTimeOffset At { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ReadAt { get; set; }

    /// <summary>Whether it was handed to the team's phones and computers.</summary>
    public bool Pushed { get; set; }
}

/// <summary>Who did what in the admin portal. Never changed or deleted, and never holds secrets.</summary>
public sealed class AuditEntry
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public DateTimeOffset At { get; set; } = DateTimeOffset.UtcNow;
    public string By { get; set; } = "";
    public string Action { get; set; } = "";
    public string Target { get; set; } = "";
    public string? Details { get; set; }
    public string? Ip { get; set; }
}

public enum EnquiryStatus
{
    New,
    Contacted,
    Sourcing,
    Quoted,
    Accepted,
    Declined,
    Closed,
}

/// <summary>A message, a product wish or a return gift pack a customer asked for. Not an order: it becomes one when the
/// team makes an offer from it.</summary>
public sealed class Enquiry
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Number { get; set; } = "";

    /// <summary>gift, back, product, other or help.</summary>
    public string Kind { get; set; } = "";
    public string Name { get; set; } = "";
    public string Contact { get; set; } = "";
    public string Text { get; set; } = "";

    /// <summary>What was chosen in the form, as JSON.</summary>
    public string DetailsJson { get; set; } = "{}";
    public bool WantsNews { get; set; }
    public EnquiryStatus Status { get; set; }
    public string? Answer { get; set; }
    public string? Note { get; set; }
    public Guid? OrderId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>What a team member may do. Roles are lists of these.</summary>
public static class Permissions
{
    public const string Dashboard = "dashboard.view";
    public const string Books = "books.review";
    public const string Catalog = "catalog.edit";
    public const string Inventory = "inventory.edit";
    public const string Purchasing = "purchasing.edit";
    public const string Customers = "customers.view";
    public const string CustomersEdit = "customers.edit";
    public const string Orders = "orders.view";
    public const string OrdersEdit = "orders.edit";
    public const string Payments = "payments.view";
    public const string Refund = "payments.refund";
    public const string Shipping = "shipping.edit";
    public const string Marketing = "marketing.edit";
    public const string Reviews = "reviews.edit";
    public const string Tax = "tax.edit";
    public const string Content = "content.edit";
    public const string Integrations = "integrations.edit";
    public const string Users = "users.edit";
    public const string Reports = "reports.view";
    public const string Audit = "audit.view";
    public const string Settings = "settings.edit";

    public static readonly IReadOnlyDictionary<string, string> All = new Dictionary<string, string>
    {
        [Dashboard] = "See the dashboard", [Books] = "Approve books for the shop", [Catalog] = "Change products and categories",
        [Inventory] = "Change stock and warehouses", [Purchasing] = "Suppliers and purchase orders", [Customers] = "See customers",
        [CustomersEdit] = "Block customers and answer enquiries", [Orders] = "See orders", [OrdersEdit] = "Move and cancel orders",
        [Payments] = "See payments", [Refund] = "Send refunds", [Shipping] = "Make and follow parcels", [Marketing] = "Coupons and promotions",
        [Reviews] = "Show and hide reviews", [Tax] = "Tax rates and invoices", [Content] = "Policies, questions and email texts",
        [Integrations] = "Connections to other companies", [Users] = "Team members and roles", [Reports] = "Reports and downloads",
        [Audit] = "See the log", [Settings] = "Store settings",
    };

    public const string SuperAdmin = "Super Admin";

    /// <summary>The roles the shop starts with. Super Admin always has everything and can't be changed.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> StartingRoles = new Dictionary<string, string[]>
    {
        [SuperAdmin] = [.. All.Keys],
        ["Admin"] = [.. All.Keys.Except([Users, Integrations])],
        ["Inventory Manager"] = [Dashboard, Catalog, Inventory, Purchasing, Reports],
        ["Order Manager"] = [Dashboard, Orders, OrdersEdit, Payments, Refund, Shipping, Customers],
        ["Content Manager"] = [Books, Catalog, Content, Reviews, Marketing],
        ["Customer Support"] = [Orders, Customers, CustomersEdit, Reviews],
    };
}
