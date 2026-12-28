using BookStudio.Core.Common;
using BookStudio.Core.Shop;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BookStudio.Infrastructure.Shop;

/// <summary>The gift shop's tables: the same PostgreSQL database as Book Studio, in their own schema "shop" with their own
/// migrations. Book Studio's tables are only read (<see cref="BookSync"/>), never changed from here.</summary>
public sealed class ShopDbContext(DbContextOptions<ShopDbContext> options) : IdentityDbContext<ShopUser, ShopRole, string>(options)
{
    public const string Schema = "shop";

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<TaxCategory> TaxCategories => Set<TaxCategory>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductVariant> Variants => Set<ProductVariant>();
    public DbSet<BundlePart> BundleParts => Set<BundlePart>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<BookOffer> BookOffers => Set<BookOffer>();
    public DbSet<ProductReview> Reviews => Set<ProductReview>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<StockLevel> Stock => Set<StockLevel>();
    public DbSet<StockMove> StockMoves => Set<StockMove>();
    public DbSet<StockReservation> Reservations => Set<StockReservation>();
    public DbSet<Town> Towns => Set<Town>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<WishlistItem> WishlistItems => Set<WishlistItem>();
    public DbSet<CustomerAddress> Addresses => Set<CustomerAddress>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<ReturnRequest> Returns => Set<ReturnRequest>();
    public DbSet<Coupon> Coupons => Set<Coupon>();
    public DbSet<CouponUse> CouponUses => Set<CouponUse>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Refund> Refunds => Set<Refund>();
    public DbSet<WebhookEvent> WebhookEvents => Set<WebhookEvent>();
    public DbSet<Shipment> Shipments => Set<Shipment>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<NumberSeries> NumberSeries => Set<NumberSeries>();
    public DbSet<EmailMessage> Emails => Set<EmailMessage>();
    public DbSet<EmailTemplate> EmailTemplates => Set<EmailTemplate>();
    public DbSet<AdminNotice> Notices => Set<AdminNotice>();
    public DbSet<PushDevice> PushDevices => Set<PushDevice>();
    public DbSet<AuditEntry> Audit => Set<AuditEntry>();
    public DbSet<Enquiry> Enquiries => Set<Enquiry>();
    public DbSet<Integration> Integrations => Set<Integration>();
    public DbSet<ShopSetting> Settings => Set<ShopSetting>();

    public static void Configure(DbContextOptionsBuilder options, string connectionString) =>
        options.UseNpgsql(connectionString, o => o.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schema));

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(40);
        configurationBuilder.Properties<decimal>().HavePrecision(14, 2);
        configurationBuilder.Properties<string>().HaveMaxLength(300);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(Schema);

        // Plain names instead of AspNetUsers and so on.
        builder.Entity<ShopUser>(b => { b.ToTable("Users"); b.Property(x => x.PictureUrl).HasMaxLength(1000); Long(b, x => x.PasswordHash); });
        builder.Entity<ShopRole>().ToTable("Roles");
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserRole<string>>().ToTable("UserRoles");
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityRoleClaim<string>>().ToTable("RolePermissions");
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserLogin<string>>().ToTable("ExternalLogins");
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserClaim<string>>().ToTable("UserClaims");
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserToken<string>>(b => { b.ToTable("UserTokens"); Long(b, x => x.Value); });

        builder.Entity<Category>(b =>
        {
            b.HasIndex(x => x.Slug).IsUnique();
            b.HasOne<Category>().WithMany().HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<TaxCategory>(b => b.Property(x => x.RatePercent).HasPrecision(6, 3));
        builder.Entity<Product>(b =>
        {
            b.HasIndex(x => x.Slug).IsUnique();
            b.HasIndex(x => x.BookId).IsUnique().HasFilter("\"BookId\" IS NOT NULL");
            b.HasIndex(x => x.Status);
            Long(b, x => x.Description);
            b.Property(x => x.ShortDescription).HasMaxLength(500);
            Long(b, x => x.AiDisclosure);
            b.Property(x => x.Contents).HasColumnType("text[]");
            b.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.TaxCategory).WithMany().HasForeignKey(x => x.TaxCategoryId).OnDelete(DeleteBehavior.Restrict);
            b.HasMany(x => x.Images).WithOne().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<ProductVariant>(b =>
        {
            b.HasIndex(x => x.Sku).IsUnique();
            b.HasIndex(x => x.Isbn).IsUnique().HasFilter("\"Isbn\" IS NOT NULL");
            Long(b, x => x.PricingJson);
            b.HasOne(x => x.Product).WithMany(x => x.Variants).HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
            b.HasMany(x => x.Parts).WithOne().HasForeignKey(x => x.BundleVariantId).OnDelete(DeleteBehavior.Cascade);
            b.ToTable(t => t.HasCheckConstraint("CK_Variants_Price", "\"Price\" >= 0"));
        });
        builder.Entity<BundlePart>().HasOne(x => x.Part).WithMany().HasForeignKey(x => x.PartVariantId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<BookOffer>(b =>
        {
            b.HasKey(x => x.BookId);
            b.Property(x => x.BookId).ValueGeneratedNever();
            b.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.SetNull);
        });
        builder.Entity<ProductReview>(b =>
        {
            b.HasIndex(x => new { x.ProductId, x.UserId }).IsUnique();
            b.Property(x => x.Text).HasMaxLength(2000);
            b.Property(x => x.Reply).HasMaxLength(2000);
            b.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
            b.ToTable(t => t.HasCheckConstraint("CK_Reviews_Stars", "\"Stars\" BETWEEN 1 AND 5"));
        });

        builder.Entity<Warehouse>(b =>
        {
            b.HasIndex(x => x.Code).IsUnique();
            b.HasMany(x => x.Locations).WithOne().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<StockLevel>(b =>
        {
            b.ToTable("Stock", t =>
            {
                // The last line of defence against overselling: the database itself refuses it.
                t.HasCheckConstraint("CK_Stock_OnHand", "\"OnHand\" >= 0 AND \"Damaged\" >= 0");
                t.HasCheckConstraint("CK_Stock_Reserved", "\"Reserved\" >= 0 AND \"Reserved\" <= \"OnHand\"");
            });
            b.HasKey(x => new { x.VariantId, x.WarehouseId });
            b.HasOne(x => x.Variant).WithMany().HasForeignKey(x => x.VariantId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Warehouse).WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<WarehouseLocation>().WithMany().HasForeignKey(x => x.LocationId).OnDelete(DeleteBehavior.SetNull);
        });
        builder.Entity<StockMove>(b =>
        {
            b.HasIndex(x => new { x.VariantId, x.At });
            b.HasIndex(x => x.At);
            b.HasOne(x => x.Variant).WithMany().HasForeignKey(x => x.VariantId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<StockReservation>(b =>
        {
            b.HasIndex(x => x.OrderId);
            b.HasIndex(x => new { x.OrderId, x.VariantId, x.WarehouseId }).IsUnique().HasFilter("\"Status\" = 'Held'");
            b.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<ProductVariant>().WithMany().HasForeignKey(x => x.VariantId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Supplier>(b => Long(b, x => x.Notes));
        builder.Entity<Town>(b =>
        {
            b.HasIndex(x => new { x.StateCode, x.Name }).IsUnique();
            b.OwnsMany(x => x.Areas, a => a.ToJson());
        });
        builder.Entity<PurchaseOrder>(b =>
        {
            b.HasIndex(x => x.Number).IsUnique();
            b.Property(x => x.Notes).HasMaxLength(2000);
            b.HasOne(x => x.Supplier).WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Warehouse).WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
            b.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.PurchaseOrderId).OnDelete(DeleteBehavior.Cascade);
            b.HasMany(x => x.Receipts).WithOne().HasForeignKey(x => x.PurchaseOrderId).OnDelete(DeleteBehavior.Restrict);
            b.HasMany(x => x.Payments).WithOne().HasForeignKey(x => x.PurchaseOrderId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PurchaseOrderItem>().HasOne(x => x.Variant).WithMany().HasForeignKey(x => x.VariantId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<GoodsReceipt>(b =>
        {
            b.HasIndex(x => x.Number).IsUnique();
            b.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.GoodsReceiptId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<CartItem>(b =>
        {
            b.HasKey(x => new { x.UserId, x.VariantId });
            b.HasOne<ShopUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Variant).WithMany().HasForeignKey(x => x.VariantId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<WishlistItem>(b =>
        {
            b.HasKey(x => new { x.UserId, x.ProductId });
            b.HasOne<ShopUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<CustomerAddress>(b =>
        {
            b.HasOne<ShopUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            b.OwnsOne(x => x.Address);
        });

        builder.Entity<Order>(b =>
        {
            b.HasIndex(x => x.Number).IsUnique();
            b.HasIndex(x => x.UserId);
            b.HasIndex(x => x.Email);
            b.HasIndex(x => new { x.Status, x.ExpiresAt });
            b.HasIndex(x => x.CreatedAt);
            b.HasIndex(x => x.RequestKey).IsUnique().HasFilter("\"RequestKey\" IS NOT NULL");
            b.Property(x => x.CustomerNote).HasMaxLength(1000);
            b.Property(x => x.Status);
            b.OwnsOne(x => x.Address);
            b.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
            b.HasMany(x => x.Events).WithOne().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<ShopUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.SetNull);
        });
        builder.Entity<OrderItem>(b =>
        {
            b.Property(x => x.TaxRate).HasPrecision(6, 3);
            b.HasIndex(x => x.ProductId);
        });
        builder.Entity<OrderEvent>().Property(x => x.Note).HasMaxLength(1000);
        builder.Entity<ReturnRequest>(b =>
        {
            b.HasOne(x => x.Order).WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => x.OrderId).IsUnique().HasFilter("\"Status\" IN ('Requested', 'Approved')");
            b.Property(x => x.Reason).HasMaxLength(1000);
            b.Property(x => x.Answer).HasMaxLength(1000);
        });
        builder.Entity<Coupon>(b =>
        {
            b.HasIndex(x => x.Code).IsUnique();
            b.Property(x => x.ProductIds).HasColumnType("uuid[]");
            b.Property(x => x.CategoryIds).HasColumnType("uuid[]");
        });
        builder.Entity<CouponUse>(b =>
        {
            b.HasIndex(x => x.OrderId).IsUnique();
            b.HasOne<Coupon>().WithMany().HasForeignKey(x => x.CouponId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Payment>(b =>
        {
            b.HasIndex(x => x.ProviderOrderId);
            b.HasIndex(x => x.ProviderPaymentId).IsUnique().HasFilter("\"ProviderPaymentId\" IS NOT NULL");
            b.Property(x => x.Error).HasMaxLength(500);
            b.HasOne(x => x.Order).WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Refund>(b =>
        {
            b.HasIndex(x => x.ProviderRefundId).IsUnique().HasFilter("\"ProviderRefundId\" IS NOT NULL");
            b.Property(x => x.Reason).HasMaxLength(500);
            b.Property(x => x.Error).HasMaxLength(500);
            b.HasOne(x => x.Payment).WithMany(x => x.Refunds).HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<WebhookEvent>(b =>
        {
            b.HasIndex(x => new { x.Source, x.EventId }).IsUnique();
            b.HasIndex(x => x.Status);
            Long(b, x => x.ProtectedPayload);
            b.Property(x => x.Error).HasMaxLength(500);
        });

        builder.Entity<Shipment>(b =>
        {
            b.HasIndex(x => new { x.Provider, x.Awb }).IsUnique().HasFilter("\"Awb\" IS NOT NULL");
            b.HasIndex(x => x.Status);
            b.Property(x => x.LabelUrl).HasMaxLength(2000);
            b.Property(x => x.ManifestUrl).HasMaxLength(2000);
            b.Property(x => x.LastError).HasMaxLength(500);
            b.HasOne(x => x.Order).WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Warehouse).WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
            b.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.ShipmentId).OnDelete(DeleteBehavior.Cascade);
            b.HasMany(x => x.Events).WithOne().HasForeignKey(x => x.ShipmentId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<ShipmentItem>().HasOne(x => x.OrderItem).WithMany().HasForeignKey(x => x.OrderItemId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<ShipmentEvent>(b => b.HasIndex(x => new { x.ShipmentId, x.Key }).IsUnique());

        builder.Entity<Invoice>(b =>
        {
            b.HasIndex(x => x.Number).IsUnique();
            b.HasIndex(x => x.OrderId).IsUnique().HasFilter("\"Kind\" = 'Invoice'");
            b.HasIndex(x => x.RefundId).IsUnique().HasFilter("\"RefundId\" IS NOT NULL");
            Long(b, x => x.SnapshotJson);
            b.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<NumberSeries>().HasKey(x => x.Key);
        builder.Entity<EmailMessage>(b =>
        {
            b.HasIndex(x => new { x.Status, x.NextTryAt });
            Long(b, x => x.Html);
            b.Property(x => x.Error).HasMaxLength(500);
        });
        builder.Entity<EmailTemplate>(b => { b.HasKey(x => x.Key); Long(b, x => x.Body); });
        builder.Entity<PushDevice>(b => { b.HasIndex(x => x.Endpoint).IsUnique(); b.HasIndex(x => x.UserId); b.Property(x => x.Endpoint).HasMaxLength(1000); });
        builder.Entity<AdminNotice>(b => { b.HasIndex(x => x.At); b.HasIndex(x => x.Pushed).HasFilter("NOT \"Pushed\""); b.Property(x => x.Message).HasMaxLength(500); });
        builder.Entity<AuditEntry>(b => { b.HasIndex(x => x.At); b.Property(x => x.Details).HasMaxLength(2000); });
        builder.Entity<Enquiry>(b =>
        {
            b.HasIndex(x => x.Number).IsUnique();
            b.HasIndex(x => x.CreatedAt);
            b.Property(x => x.Text).HasMaxLength(2000);
            b.Property(x => x.Answer).HasMaxLength(2000);
            b.Property(x => x.Note).HasMaxLength(2000);
            Long(b, x => x.DetailsJson);
        });
        builder.Entity<Integration>(b =>
        {
            b.HasKey(x => x.Key);
            Long(b, x => x.SettingsJson);
            Long(b, x => x.ProtectedSecrets);
            b.Property(x => x.LastError).HasMaxLength(500);
        });
        builder.Entity<ShopSetting>(b => { b.HasKey(x => x.Key); Long(b, x => x.Json); });

        // The code gives every row its id. EF must know that, or it takes a new row in the list of a saved one for a changed row.
        foreach (var id in builder.Model.GetEntityTypes().Select(t => t.FindPrimaryKey()).OfType<Microsoft.EntityFrameworkCore.Metadata.IMutableKey>().Where(k => k.Properties is [{ ClrType: var type }] && type == typeof(Guid)).Select(k => k.Properties[0]))
        {
            id.ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.Never;
        }
    }

    private static void Long<T>(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<T> b, System.Linq.Expressions.Expression<Func<T, string?>> property)
        where T : class => b.Property(property).HasMaxLength(-1).HasColumnType("text");
}

/// <summary>Used only by <c>dotnet ef</c> to create migrations.</summary>
public sealed class ShopDesignTimeFactory : IDesignTimeDbContextFactory<ShopDbContext>
{
    public ShopDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ShopDbContext>();
        ShopDbContext.Configure(options, Environment.GetEnvironmentVariable("ConnectionStrings__Default") ?? "Host=localhost;Database=bookstudio;Username=bookstudio");
        return new ShopDbContext(options.Options);
    }
}
