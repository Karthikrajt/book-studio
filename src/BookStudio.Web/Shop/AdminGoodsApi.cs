using BookStudio.Core.Shop;
using BookStudio.Infrastructure.Shop;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Web.Shop;

/// <summary>Books, products, stock, buying and offers in the admin portal.</summary>
public static class AdminGoodsApi
{
    public sealed record StatusInput(ProductStatus Status, List<Guid>? Ids);
    public sealed record CategoryInput(string? Name, string? Slug, string? Description, Guid? ParentId, int Sort, bool Active);
    public sealed record TaxInput(string? Name, string? HsnCode, decimal RatePercent, bool Active);
    public sealed record StockInput(Guid VariantId, Guid WarehouseId, Guid? ToWarehouseId, int Quantity, string? Remarks);
    public sealed record PlaceInput(Guid VariantId, Guid WarehouseId, Guid? LocationId);
    public sealed record WarehouseInput(string? Name, string? Code, string? ContactName, string? Phone, string? Address, string? City, string? State, string? Pin, string? ShiprocketPickup, string? DelhiveryPickup, bool Active, bool IsDefault, List<LocationInput>? Locations);
    public sealed record LocationInput(Guid? Id, string? Code, string? Name);
    public sealed record TownInput(string? StateCode, string? Name, List<TownArea>? Areas);
    public sealed record SupplierInput(string? Name, string? ContactName, string? Phone, string? Email, string? Address, string? Gstin, string? Notes, bool Active);
    public sealed record PurchaseLine(Guid VariantId, int Quantity, decimal UnitCost);
    public sealed record PurchaseInput(Guid SupplierId, Guid WarehouseId, DateOnly? ExpectedOn, string? Notes, List<PurchaseLine> Items);
    public sealed record ReceiveInput(List<Arrived> Items, string? Notes);
    public sealed record PayInput(decimal Amount, DateOnly PaidOn, string? Reference);
    public sealed record CouponInput(string? Code, string? Name, bool Automatic, DiscountKind Kind, decimal Value, decimal MinimumCart, decimal? MaximumDiscount, DateTimeOffset? StartsAt, DateTimeOffset? EndsAt, int? UsageLimit, int? PerCustomerLimit, bool FirstOrderOnly, string? CustomerEmail, List<Guid>? ProductIds, List<Guid>? CategoryIds, bool Active);

    public static void MapAdminGoods(this RouteGroupBuilder api)
    {
        Books(api.MapGroup("/books").WithTags("Admin books"));
        Products(api);
        Stock(api);
        Towns(api);
        Buying(api);
        Coupons(api.MapGroup("/coupons").WithTags("Admin marketing"));
    }

    private static void Books(RouteGroupBuilder books)
    {
        books.MapGet("/", async (ShopDbContext db, [AsParameters] Paging paging, BookDecision? decision, CancellationToken ct) =>
        {
            var query = db.BookOffers.AsNoTracking().Where(b => decision == null || b.Decision == decision);
            if (paging.Like is { } like) query = query.Where(b => EF.Functions.ILike(b.Title, like, "\\"));
            return await paging.ReadAsync(query.OrderBy(b => b.Decision == BookDecision.Waiting ? 0 : 1).ThenByDescending(b => b.FirstSeenAt)
                .Select(b => new { Book = b, Product = db.Products.Where(p => p.Id == b.ProductId).Select(p => new { p.Id, p.Status }).FirstOrDefault() }), x => new { x.Book, x.Product, Changed = x.Book.ApprovedVersion is { } v && v < x.Book.VersionNumber }, ct);
        }).Needs(Permissions.Books);
        books.MapPost("/sync", async (BookSync sync, CancellationToken ct) => { await sync.SyncAsync(ct); return Results.NoContent(); }).Needs(Permissions.Books);
        books.MapPost("/{id:guid}/approve", async (Guid id, HttpContext http, BookSync sync, CancellationToken ct) => new { ProductId = await sync.ApproveAsync(id, http.By(), ct) }).Needs(Permissions.Books);
        books.MapPost("/{id:guid}/reject", async (Guid id, ShopApi.ReasonInput input, HttpContext http, BookSync sync, CancellationToken ct) => { await sync.RejectAsync(id, input.Reason ?? "", http.By(), ct); return Results.NoContent(); }).Needs(Permissions.Books);
    }

    private static void Products(RouteGroupBuilder api)
    {
        var products = api.MapGroup("/products").WithTags("Admin products");
        products.MapGet("/", async (ShopDbContext db, StockService stock, ShopSettingsStore settings, [AsParameters] Paging paging, ProductStatus? status, ProductType? type, Guid? category, CancellationToken ct) =>
        {
            var query = db.Products.AsNoTracking().Include(p => p.Variants).Include(p => p.Images).Include(p => p.Category).AsSplitQuery().Where(p => (status == null ? p.Status != ProductStatus.Archived : p.Status == status) && (type == null || p.Type == type) && (category == null || p.CategoryId == category));
            if (paging.Like is { } like) query = query.Where(p => EF.Functions.ILike(p.Name, like, "\\") || p.Variants.Any(v => EF.Functions.ILike(v.Sku, like, "\\") || (v.Isbn != null && EF.Functions.ILike(v.Isbn, like, "\\"))));
            var gst = (await settings.GetAsync(ct)).GstRegistered;
            var page = await paging.ReadAsync(query.OrderByDescending(p => p.UpdatedAt), p => p, ct);
            var free = await stock.AvailableAsync([.. page.Items.SelectMany(p => p.Variants).Where(v => !v.IsDigital).Select(v => v.Id)], ct);
            return new { page.Total, page.Page, page.Size, Items = page.Items.Select(p => new { p.Id, p.Name, p.Slug, p.Type, p.Status, Category = p.Category!.Name, p.BookId, p.UpdatedAt, Image = ShopViews.Picture(p.Images.OrderBy(i => i.Sort).FirstOrDefault()?.Url), From = p.Variants.Where(v => v.Active).Select(v => (decimal?)v.CurrentPrice).Min(), Free = p.Variants.Where(v => !v.IsDigital && v.Active).Select(v => (int?)free[v.Id]).Sum(), HasGoods = p.Variants.Exists(v => !v.IsDigital), Variants = p.Variants.Count(v => v.Active), Missing = p.Missing(gst) }) };
        }).Needs(Permissions.Catalog);
        // For choosing a product in forms: stock, purchases, bundles and offers.
        products.MapGet("/variants", async (HttpContext http, ShopDbContext db, string? q, CancellationToken ct) =>
        {
            var costs = http.May(Permissions.Catalog) || http.May(Permissions.Purchasing); // What we pay isn't for everyone on the team.
            var like = new Paging { Q = q }.Like;
            var rows = await db.Variants.AsNoTracking().Where(v => v.Active && v.Product!.Status != ProductStatus.Archived && (like == null || EF.Functions.ILike(v.Product.Name, like, "\\") || EF.Functions.ILike(v.Sku, like, "\\"))).OrderBy(v => v.Product!.Name).ThenBy(v => v.Sort).Take(200)
                .Select(v => new { v.Id, v.ProductId, Product = v.Product!.Name, v.Name, v.Sku, v.IsDigital, IsBundle = v.Parts.Count > 0, CostPrice = costs ? v.CostPrice : null, v.Price }).ToListAsync(ct);
            return rows;
        });
        products.MapGet("/{id:guid}", async (Guid id, CatalogService catalog, ShopSettingsStore settings, CancellationToken ct) =>
        {
            var p = await catalog.FindAsync(id, ct) ?? throw new ShopRuleException("There is no such product.");
            return new
            {
                p.Id, p.Type, p.Name, p.Slug, p.ShortDescription, p.Description, p.CategoryId, p.Brand, p.TaxCategoryId, p.BookId, p.Status, p.AgeRange, p.Language, p.Theme, p.Contents, p.AiDisclosure, p.SeoTitle, p.SeoDescription, p.CreatedAt, p.UpdatedAt, Missing = p.Missing((await settings.GetAsync(ct)).GstRegistered),
                Images = p.Images.OrderBy(i => i.Sort).Select(i => new { i.Url, Address = ShopViews.Picture(i.Url), i.Alt }),
                Variants = p.Variants.OrderBy(v => v.Sort).Select(v => new { v.Id, v.Name, v.Sku, v.Isbn, v.Price, v.SalePrice, v.CostPrice, v.WeightGrams, v.LengthCm, v.WidthCm, v.HeightCm, v.IsDigital, HasFile = v.DigitalFile is not null, v.Active, v.LowStockAt, v.PricingJson, Parts = v.Parts.Select(x => new { VariantId = x.PartVariantId, x.Quantity }) }),
            };
        }).Needs(Permissions.Catalog);
        products.MapPost("/", async (ProductInput input, HttpContext http, CatalogService catalog, CancellationToken ct) => new { (await catalog.SaveAsync(null, input, http.By(), ct)).Id }).Needs(Permissions.Catalog);
        products.MapPut("/{id:guid}", async (Guid id, ProductInput input, HttpContext http, CatalogService catalog, ShopDbContext db, CancellationToken ct) =>
            await db.Products.AnyAsync(p => p.Id == id, ct) ? new { (await catalog.SaveAsync(id, input, http.By(), ct)).Id } : throw new ShopRuleException("There is no such product.")).Needs(Permissions.Catalog);
        products.MapPost("/status", async (StatusInput input, HttpContext http, CatalogService catalog, ShopDbContext db, CancellationToken ct) =>
        {
            var problems = new List<string>();
            foreach (var id in (input.Ids ?? []).Distinct().Take(200))
            {
                try
                {
                    await catalog.SetStatusAsync(id, input.Status, http.By(), ct);
                }
                catch (ShopRuleException ex)
                {
                    db.ChangeTracker.Clear();
                    problems.Add($"{await db.Products.Where(p => p.Id == id).Select(p => p.Name).FirstOrDefaultAsync(ct)}: {ex.Message}");
                }
            }

            return new { Problems = problems };
        }).Needs(Permissions.Catalog);
        products.MapPost("/{id:guid}/copy", async (Guid id, HttpContext http, CatalogService catalog, CancellationToken ct) => new { (await catalog.CopyAsync(id, http.By(), ct)).Id }).Needs(Permissions.Catalog);
        products.MapPost("/images", async (HttpContext http, ShopImages images, CancellationToken ct) =>
        {
            var name = await images.SaveAsync((await http.Request.FileAsync(ShopImages.MaxBytes, ct)).Bytes, ct);
            return new { Url = name, Address = ShopViews.Picture(name) };
        }).Needs(Permissions.Catalog);
        products.MapPost("/variants/{id:guid}/file", async (Guid id, HttpContext http, CatalogService catalog, CancellationToken ct) => { await catalog.SetFileAsync(id, (await http.Request.FileAsync(45 * 1024 * 1024, ct)).Bytes, http.By(), ct); return Results.NoContent(); }).Needs(Permissions.Catalog);

        var categories = api.MapGroup("/categories").WithTags("Admin products");
        categories.MapGet("/", async (ShopDbContext db, CancellationToken ct) => await db.Categories.AsNoTracking().OrderBy(c => c.Sort).ThenBy(c => c.Name).Select(c => new { c.Id, c.Name, c.Slug, c.Description, c.ParentId, c.Sort, c.Active, Products = db.Products.Count(p => p.CategoryId == c.Id && p.Status != ProductStatus.Archived) }).ToListAsync(ct));
        categories.MapPost("/", (CategoryInput input, HttpContext http, ShopDbContext db, ShopLog log, CancellationToken ct) => SaveCategoryAsync(null, input, http, db, log, ct)).Needs(Permissions.Catalog);
        categories.MapPut("/{id:guid}", (Guid id, CategoryInput input, HttpContext http, ShopDbContext db, ShopLog log, CancellationToken ct) => SaveCategoryAsync(id, input, http, db, log, ct)).Needs(Permissions.Catalog);
        categories.MapDelete("/{id:guid}", async (Guid id, HttpContext http, ShopDbContext db, ShopLog log, CancellationToken ct) =>
        {
            var c = await db.Categories.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new ShopRuleException("There is no such category.");
            if (IsShelf(c)) throw new ShopRuleException("The landing page needs this shelf. You can rename it, but not delete it.");
            db.Categories.Remove(c);
            log.Audit(http.By(), "Category deleted", c.Name, null, http.Ip());
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).Needs(Permissions.Catalog);

        var taxes = api.MapGroup("/taxes").WithTags("Admin tax");
        taxes.MapGet("/", async (ShopDbContext db, CancellationToken ct) => await db.TaxCategories.AsNoTracking().OrderBy(t => t.Name).Select(t => new { t.Id, t.Name, t.HsnCode, t.RatePercent, t.Active, Products = db.Products.Count(p => p.TaxCategoryId == t.Id) }).ToListAsync(ct));
        taxes.MapPost("/", (TaxInput input, HttpContext http, ShopDbContext db, ShopLog log, CancellationToken ct) => SaveTaxAsync(null, input, http, db, log, ct)).Needs(Permissions.Tax);
        taxes.MapPut("/{id:guid}", (Guid id, TaxInput input, HttpContext http, ShopDbContext db, ShopLog log, CancellationToken ct) => SaveTaxAsync(id, input, http, db, log, ct)).Needs(Permissions.Tax);
        taxes.MapDelete("/{id:guid}", async (Guid id, HttpContext http, ShopDbContext db, ShopLog log, CancellationToken ct) => { log.Audit(http.By(), "Tax category deleted", id.ToString(), null, http.Ip()); db.TaxCategories.Remove(await db.TaxCategories.FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw new ShopRuleException("There is no such tax category.")); await db.SaveChangesAsync(ct); return Results.NoContent(); }).Needs(Permissions.Tax);
    }

    private static bool IsShelf(Category c) => c.ParentId is null && c.Slug is "books" or "toys" or "gifts";

    private static async Task<object> SaveCategoryAsync(Guid? id, CategoryInput input, HttpContext http, ShopDbContext db, ShopLog log, CancellationToken ct)
    {
        var name = ShopDb.Short(input.Name, 80);
        if (name.Length < 2) throw new ShopRuleException("Type a name.", "name");
        var all = await db.Categories.ToListAsync(ct);
        var c = id is null ? new Category() : all.Find(x => x.Id == id) ?? throw new ShopRuleException("There is no such category.");
        var shelf = id is not null && IsShelf(c);
        for (var up = input.ParentId; up is not null; up = all.Find(x => x.Id == up)?.ParentId)
        {
            if (up == c.Id || shelf || all.TrueForAll(x => x.Id != up)) throw new ShopRuleException("A category can't be inside itself, and the three shelves of the landing page stay at the top.", "parentId");
        }

        (c.Name, c.Description, c.ParentId, c.Sort, c.Active) = (name, input.Description is null ? null : ShopDb.Short(input.Description, 280), input.ParentId, input.Sort, input.Active || shelf);
        if (!shelf)
        {
            c.Slug = CatalogService.Slug(string.IsNullOrWhiteSpace(input.Slug) ? name : input.Slug);
            if (all.Exists(x => x.Id != c.Id && x.Slug == c.Slug)) throw new ShopRuleException("Another category has this web address.", "slug");
        }

        if (id is null) db.Categories.Add(c);
        log.Audit(http.By(), id is null ? "Category created" : "Category changed", name, null, http.Ip());
        await db.SaveChangesAsync(ct);
        return new { c.Id };
    }

    private static async Task<object> SaveTaxAsync(Guid? id, TaxInput input, HttpContext http, ShopDbContext db, ShopLog log, CancellationToken ct)
    {
        var (name, hsn) = (ShopDb.Short(input.Name, 80), ShopDb.Short(input.HsnCode, 8));
        if (name.Length < 2) throw new ShopRuleException("Type a name.", "name");
        if (hsn.Length is not (4 or 6 or 8) || !hsn.All(char.IsAsciiDigit)) throw new ShopRuleException("An HSN or SAC code has 4, 6 or 8 digits.", "hsnCode");
        if (input.RatePercent is < 0 or > 100) throw new ShopRuleException("The rate is between 0 and 100 percent.", "ratePercent");
        var t = id is null ? new TaxCategory() : await db.TaxCategories.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new ShopRuleException("There is no such tax category.");
        var before = t.RatePercent;
        (t.Name, t.HsnCode, t.RatePercent, t.Active) = (name, hsn, input.RatePercent, input.Active);
        if (id is null) db.TaxCategories.Add(t);
        log.Audit(http.By(), "Tax category saved", name, id is null ? $"{t.RatePercent:0.###}%" : $"{before:0.###}% → {t.RatePercent:0.###}%", http.Ip());
        await db.SaveChangesAsync(ct);
        return new { t.Id };
    }

    private static void Stock(RouteGroupBuilder api)
    {
        var stock = api.MapGroup("/stock").WithTags("Admin stock");
        stock.MapGet("/", async (ShopDbContext db, [AsParameters] Paging paging, Guid? warehouse, string? only, CancellationToken ct) =>
        {
            var query = db.Variants.AsNoTracking().Where(v => !v.IsDigital && v.Active && v.Parts.Count == 0 && v.Product!.Status != ProductStatus.Archived);
            if (paging.Like is { } like) query = query.Where(v => EF.Functions.ILike(v.Product!.Name, like, "\\") || EF.Functions.ILike(v.Sku, like, "\\"));
            var rows = query.Select(v => new { v.Id, v.ProductId, Product = v.Product!.Name, v.Name, v.Sku, v.LowStockAt, OnHand = db.Stock.Where(s => s.VariantId == v.Id && (warehouse == null || s.WarehouseId == warehouse)).Sum(s => s.OnHand), Reserved = db.Stock.Where(s => s.VariantId == v.Id && (warehouse == null || s.WarehouseId == warehouse)).Sum(s => s.Reserved), Damaged = db.Stock.Where(s => s.VariantId == v.Id && (warehouse == null || s.WarehouseId == warehouse)).Sum(s => s.Damaged) });
            rows = only switch { "low" => rows.Where(r => r.OnHand - r.Reserved > 0 && r.OnHand - r.Reserved <= r.LowStockAt), "out" => rows.Where(r => r.OnHand - r.Reserved <= 0), _ => rows };
            var page = await paging.ReadAsync(rows.OrderBy(r => r.Product).ThenBy(r => r.Name), r => r, ct);
            var ids = page.Items.Select(i => i.Id).ToList();
            var places = (await db.Stock.AsNoTracking().Where(s => ids.Contains(s.VariantId)).Select(s => new { s.VariantId, s.WarehouseId, Warehouse = s.Warehouse!.Name, s.LocationId, s.OnHand, s.Reserved, s.Damaged }).ToListAsync(ct)).ToLookup(s => s.VariantId);
            return new { page.Total, page.Page, page.Size, Items = page.Items.Select(i => new { i.Id, i.ProductId, i.Product, i.Name, i.Sku, i.LowStockAt, i.OnHand, i.Reserved, i.Damaged, Free = i.OnHand - i.Reserved, Places = places[i.Id] }) };
        }).Needs(Permissions.Inventory);
        stock.MapGet("/moves", async (ShopDbContext db, [AsParameters] Paging paging, Guid? variant, StockMoveType? type, CancellationToken ct) =>
        {
            var query = db.StockMoves.AsNoTracking().Where(m => (variant == null || m.VariantId == variant) && (type == null || m.Type == type));
            if (paging.Like is { } like) query = query.Where(m => EF.Functions.ILike(m.Variant!.Product!.Name, like, "\\") || EF.Functions.ILike(m.Variant.Sku, like, "\\") || (m.Reference != null && EF.Functions.ILike(m.Reference, like, "\\")));
            return await paging.ReadAsync(query.OrderByDescending(m => m.At).ThenByDescending(m => m.Id).Select(m => new { m.Id, m.At, Product = m.Variant!.Product!.Name, m.Variant.Name, m.Variant.Sku, Warehouse = db.Warehouses.Where(w => w.Id == m.WarehouseId).Select(w => w.Name).First(), m.Type, m.Before, m.Change, m.After, m.Reference, m.By, m.Remarks }), m => m, ct);
        }).Needs(Permissions.Inventory);
        void Change(string name, Func<StockInput, string, StockService, CancellationToken, Task> work) => stock.MapPost("/" + name, async (StockInput input, HttpContext http, StockService service, CancellationToken ct) =>
        {
            if (input.Quantity is < -1_000_000 or > 1_000_000) throw new ShopRuleException("This number is too big.", "quantity");
            await work(input with { Remarks = input.Remarks is null ? null : ShopDb.Short(input.Remarks, 280) }, http.By(), service, ct);
            return Results.NoContent();
        }).Needs(Permissions.Inventory);
        static int Positive(int n) => n > 0 ? n : throw new ShopRuleException("Type a number above zero.", "quantity");
        Change("opening", (i, by, s, ct) => s.ChangeAsync(i.VariantId, i.WarehouseId, StockMoveType.Opening, Positive(i.Quantity), null, by, i.Remarks, ct));
        Change("adjust", (i, by, s, ct) => string.IsNullOrWhiteSpace(i.Remarks) ? throw new ShopRuleException("Write why the number changes.", "remarks") : s.ChangeAsync(i.VariantId, i.WarehouseId, StockMoveType.Adjustment, i.Quantity, null, by, i.Remarks, ct));
        Change("damage", (i, by, s, ct) => s.ChangeAsync(i.VariantId, i.WarehouseId, StockMoveType.Damaged, -Positive(i.Quantity), null, by, i.Remarks, ct));
        Change("count", (i, by, s, ct) => i.Quantity < 0 ? throw new ShopRuleException("Type what you counted.", "quantity") : s.CountAsync(i.VariantId, i.WarehouseId, i.Quantity, by, i.Remarks, ct));
        Change("transfer", (i, by, s, ct) => s.TransferAsync(i.VariantId, i.WarehouseId, i.ToWarehouseId ?? throw new ShopRuleException("Choose where it goes.", "toWarehouseId"), Positive(i.Quantity), by, i.Remarks, ct));
        stock.MapPost("/place", async (PlaceInput input, ShopDbContext db, CancellationToken ct) =>
        {
            if (input.LocationId is { } place && !await db.Set<WarehouseLocation>().AnyAsync(l => l.Id == place && l.WarehouseId == input.WarehouseId, ct)) throw new ShopRuleException("This place isn't in that warehouse.");
            await db.Stock.Where(s => s.VariantId == input.VariantId && s.WarehouseId == input.WarehouseId).ExecuteUpdateAsync(s => s.SetProperty(x => x.LocationId, input.LocationId), ct);
            return Results.NoContent();
        }).Needs(Permissions.Inventory);

        var warehouses = api.MapGroup("/warehouses").WithTags("Admin stock");
        warehouses.MapGet("/", async (ShopDbContext db, CancellationToken ct) => (await db.Warehouses.AsNoTracking().Include(w => w.Locations).OrderByDescending(w => w.IsDefault).ThenBy(w => w.Name).ToListAsync(ct)));
        warehouses.MapPost("/", (WarehouseInput input, HttpContext http, ShopDbContext db, ShopLog log, CancellationToken ct) => SaveWarehouseAsync(null, input, http, db, log, ct)).Needs(Permissions.Inventory);
        warehouses.MapPut("/{id:guid}", (Guid id, WarehouseInput input, HttpContext http, ShopDbContext db, ShopLog log, CancellationToken ct) => SaveWarehouseAsync(id, input, http, db, log, ct)).Needs(Permissions.Inventory);
    }

    /// <summary>The master lists behind every address in the admin: states (fixed, by GST code), their towns, and the areas of a town.</summary>
    private static void Towns(RouteGroupBuilder api)
    {
        var towns = api.MapGroup("/towns").WithTags("Admin places");
        towns.MapGet("/names", async (ShopDbContext db, string? state, CancellationToken ct) => await db.Towns.AsNoTracking().Where(t => t.StateCode == state).OrderBy(t => t.Name).Select(t => new { t.Name, t.Areas }).ToListAsync(ct)); // Fills the address lists.
        towns.MapGet("/states", async (ShopDbContext db, ShopSettingsStore settings, CancellationToken ct) =>
        {
            var (store, counts) = (await settings.GetAsync(ct), await db.Towns.GroupBy(t => t.StateCode).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct));
            return IndianStates.All.OrderBy(s => s.Value).Select(s => new { Id = s.Key, Name = s.Value, Towns = counts.GetValueOrDefault(s.Key), Delivers = !store.NoDeliveryStates.Contains(s.Key) });
        }).Needs(Permissions.Settings);
        towns.MapGet("/", async (ShopDbContext db, [AsParameters] Paging paging, string? state, CancellationToken ct) =>
        {
            var query = db.Towns.AsNoTracking().Where(t => t.StateCode == state);
            if (paging.Like is { } like) query = query.Where(t => EF.Functions.ILike(t.Name, like, "\\"));
            return await paging.ReadAsync(query.OrderBy(t => t.Name), t => t, ct);
        }).Needs(Permissions.Settings);
        towns.MapPost("/", (TownInput input, HttpContext http, ShopDbContext db, ShopLog log, CancellationToken ct) => SaveTownAsync(null, input, http, db, log, ct)).Needs(Permissions.Settings);
        towns.MapPut("/{id:guid}", (Guid id, TownInput input, HttpContext http, ShopDbContext db, ShopLog log, CancellationToken ct) => SaveTownAsync(id, input, http, db, log, ct)).Needs(Permissions.Settings);
        towns.MapDelete("/{id:guid}", async (Guid id, HttpContext http, ShopDbContext db, ShopLog log, CancellationToken ct) =>
        {
            var t = await db.Towns.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new ShopRuleException("There is no such town.");
            db.Towns.Remove(t);
            log.Audit(http.By(), "Town removed", t.Name, null, http.Ip());
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).Needs(Permissions.Settings);
    }

    private static async Task<object> SaveTownAsync(Guid? id, TownInput input, HttpContext http, ShopDbContext db, ShopLog log, CancellationToken ct)
    {
        var t = id is null ? new Town { StateCode = input.StateCode ?? "" } : await db.Towns.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new ShopRuleException("There is no such town.");
        if (!IndianStates.All.ContainsKey(t.StateCode)) throw new ShopRuleException("Choose a state.", "stateCode");
        var name = ShopDb.Short(input.Name, 80);
        if (name.Length < 2) throw new ShopRuleException("Type a name.", "name");
        if (await db.Towns.AnyAsync(x => x.Id != t.Id && x.StateCode == t.StateCode && x.Name.ToLower() == name.ToLower(), ct)) throw new ShopRuleException("This state already has a town with this name.", "name");
        var areas = (input.Areas ?? []).Select(a => new TownArea { Name = ShopDb.Short(a.Name, 80), Pin = ShopDb.Short(a.Pin, 10) }).Where(a => a.Name.Length + a.Pin.Length > 0).Take(500).ToList();
        if (areas.Find(a => a.Name.Length == 0 || a.Pin.Length != 6 || a.Pin[0] == '0' || !a.Pin.All(char.IsAsciiDigit)) is { } wrong) throw new ShopRuleException($"Type a name and a 6-digit PIN code for {(wrong.Name.Length > 0 ? wrong.Name : wrong.Pin)}.");
        (t.Name, t.Areas) = (name, areas);
        if (id is null) db.Towns.Add(t);
        log.Audit(http.By(), "Town saved", t.Name, null, http.Ip());
        await db.SaveChangesAsync(ct);
        return new { t.Id };
    }

    private static Task<object> SaveWarehouseAsync(Guid? id, WarehouseInput input, HttpContext http, ShopDbContext db, ShopLog log, CancellationToken ct) => db.InTransactionAsync<object>(async () =>
    {
        string Text(string? t, int most) => ShopDb.Short(t, most);
        var w = id is null ? new Warehouse() : await db.Warehouses.Include(x => x.Locations).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new ShopRuleException("There is no such warehouse.");
        (w.Name, w.Code) = (Text(input.Name, 80), Text(input.Code, 20).ToUpperInvariant());
        if (w.Name.Length < 2 || w.Code.Length < 2) throw new ShopRuleException("Type a name and a short code.", "name");
        (w.ContactName, w.Phone, w.Address, w.City, w.State, w.Pin) = (Text(input.ContactName, 100), Text(input.Phone, 20), Text(input.Address, 280), Text(input.City, 80), Text(input.State, 80), Text(input.Pin, 6));
        (w.ShiprocketPickup, w.DelhiveryPickup) = (input.ShiprocketPickup?.Trim(), input.DelhiveryPickup?.Trim());
        if (w.IsDefault && !input.IsDefault) throw new ShopRuleException("Make another warehouse the main one instead.", "isDefault");
        if (!input.Active && (w.IsDefault || await db.Stock.AnyAsync(s => s.WarehouseId == w.Id && s.OnHand > 0, ct))) throw new ShopRuleException("The main warehouse, or one with things in it, can't be closed.", "active");
        w.Active = input.Active;
        if (input.IsDefault && !w.IsDefault)
        {
            await db.Warehouses.Where(x => x.IsDefault).ExecuteUpdateAsync(s => s.SetProperty(x => x.IsDefault, false), ct);
            w.IsDefault = true;
        }

        if (id is null) db.Warehouses.Add(w);
        var wanted = (input.Locations ?? []).Where(l => !string.IsNullOrWhiteSpace(l.Code)).Take(500).ToList();
        db.RemoveRange(w.Locations.Where(l => wanted.TrueForAll(x => x.Id != l.Id)));
        foreach (var l in wanted)
        {
            var row = w.Locations.Find(x => x.Id == l.Id);
            if (row is null) db.Add(row = new WarehouseLocation { WarehouseId = w.Id });
            (row.Code, row.Name) = (Text(l.Code, 40), Text(l.Name, 80));
        }

        log.Audit(http.By(), "Warehouse saved", w.Name, null, http.Ip());
        await db.SaveChangesAsync(ct);
        return new { w.Id };
    }, ct);

    private static void Buying(RouteGroupBuilder api)
    {
        var suppliers = api.MapGroup("/suppliers").WithTags("Admin purchasing");
        suppliers.MapGet("/", async (ShopDbContext db, CancellationToken ct) => await db.Suppliers.AsNoTracking().OrderBy(s => s.Name).Select(s => new { s.Id, s.Name, s.ContactName, s.Phone, s.Email, s.Address, s.Gstin, s.Notes, s.Active, Orders = db.PurchaseOrders.Count(p => p.SupplierId == s.Id) }).ToListAsync(ct)).Needs(Permissions.Purchasing);
        suppliers.MapPost("/", (SupplierInput input, HttpContext http, ShopDbContext db, ShopLog log, CancellationToken ct) => SaveSupplierAsync(null, input, http, db, log, ct)).Needs(Permissions.Purchasing);
        suppliers.MapPut("/{id:guid}", (Guid id, SupplierInput input, HttpContext http, ShopDbContext db, ShopLog log, CancellationToken ct) => SaveSupplierAsync(id, input, http, db, log, ct)).Needs(Permissions.Purchasing);

        var purchases = api.MapGroup("/purchases").WithTags("Admin purchasing");
        purchases.MapGet("/", async (ShopDbContext db, [AsParameters] Paging paging, PurchaseOrderStatus? status, Guid? supplier, CancellationToken ct) =>
        {
            var query = db.PurchaseOrders.AsNoTracking().Include(p => p.Items).Include(p => p.Payments).Include(p => p.Supplier).Include(p => p.Warehouse).AsSplitQuery().Where(p => (status == null || p.Status == status) && (supplier == null || p.SupplierId == supplier));
            if (paging.Like is { } like) query = query.Where(p => EF.Functions.ILike(p.Number, like, "\\") || EF.Functions.ILike(p.Supplier!.Name, like, "\\"));
            return await paging.ReadAsync(query.OrderByDescending(p => p.CreatedAt), p => new { p.Id, p.Number, Supplier = p.Supplier!.Name, Warehouse = p.Warehouse!.Name, p.Status, p.ExpectedOn, p.CreatedAt, p.Total, Paid = p.Payments.Sum(x => x.Amount), Pieces = p.Items.Sum(i => i.Quantity), Received = p.Items.Sum(i => i.Received) }, ct);
        }).Needs(Permissions.Purchasing);
        purchases.MapGet("/{id:guid}", async (Guid id, ShopDbContext db, CancellationToken ct) =>
        {
            var p = await db.PurchaseOrders.AsNoTracking().Include(x => x.Items).ThenInclude(i => i.Variant!.Product).Include(x => x.Receipts).ThenInclude(r => r.Items).Include(x => x.Payments).Include(x => x.Supplier).Include(x => x.Warehouse).AsSplitQuery().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new ShopRuleException("There is no such purchase order.");
            return new
            {
                p.Id, p.Number, p.Status, Supplier = p.Supplier!.Name, Warehouse = p.Warehouse!.Name, p.ExpectedOn, p.Notes, p.CreatedAt, p.CreatedBy, p.Total,
                Items = p.Items.Select(i => new { i.VariantId, Name = $"{i.Variant!.Product!.Name}, {i.Variant.Name}", i.Variant.Sku, i.Quantity, i.Received, i.UnitCost }),
                Receipts = p.Receipts.OrderBy(r => r.At).Select(r => new { r.Number, r.At, r.By, r.Notes, Items = r.Items.Select(i => new { i.VariantId, i.Good, i.Damaged }) }), Payments = p.Payments.OrderBy(x => x.PaidOn).Select(x => new { x.Amount, x.PaidOn, x.Reference, x.By }),
            };
        }).Needs(Permissions.Purchasing);
        purchases.MapPost("/", async (PurchaseInput input, HttpContext http, Purchasing service, CancellationToken ct) => new { (await service.CreateAsync(input.SupplierId, input.WarehouseId, input.ExpectedOn, input.Notes is null ? null : ShopDb.Short(input.Notes, 1900), [.. (input.Items ?? []).Select(i => (i.VariantId, i.Quantity, i.UnitCost))], http.By(), ct)).Id }).Needs(Permissions.Purchasing);
        purchases.MapPost("/{id:guid}/order", async (Guid id, Purchasing service, CancellationToken ct) => { await service.OrderAsync(id, ct); return Results.NoContent(); }).Needs(Permissions.Purchasing);
        purchases.MapPost("/{id:guid}/cancel", async (Guid id, Purchasing service, CancellationToken ct) => { await service.CancelAsync(id, ct); return Results.NoContent(); }).Needs(Permissions.Purchasing);
        purchases.MapPost("/{id:guid}/receive", async (Guid id, ReceiveInput input, HttpContext http, Purchasing service, CancellationToken ct) => new { (await service.ReceiveAsync(id, input.Items ?? [], ShopDb.Short(input.Notes, 280), http.By(), ct)).Number }).Needs(Permissions.Purchasing);
        purchases.MapPost("/{id:guid}/pay", async (Guid id, PayInput input, HttpContext http, Purchasing service, CancellationToken ct) => { await service.PayAsync(id, input.Amount, input.PaidOn, ShopDb.Short(input.Reference, 200), http.By(), ct); return Results.NoContent(); }).Needs(Permissions.Purchasing);
    }

    private static async Task<object> SaveSupplierAsync(Guid? id, SupplierInput input, HttpContext http, ShopDbContext db, ShopLog log, CancellationToken ct)
    {
        var s = id is null ? new Supplier() : await db.Suppliers.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new ShopRuleException("There is no such supplier.");
        s.Name = ShopDb.Short(input.Name, 120) is { Length: > 1 } name ? name : throw new ShopRuleException("Type a name.", "name");
        (s.ContactName, s.Phone, s.Address, s.Notes, s.Active) = (ShopDb.Short(input.ContactName, 100), ShopDb.Short(input.Phone, 20), ShopDb.Short(input.Address, 280), input.Notes is null ? null : ShopDb.Short(input.Notes, 2000), input.Active);
        s.Email = string.IsNullOrWhiteSpace(input.Email) ? "" : CheckoutService.Email(input.Email);
        s.Gstin = input.Gstin?.Trim().ToUpperInvariant() is { Length: > 0 } gstin ? (CheckoutService.GstinShape().IsMatch(gstin) ? gstin : throw new ShopRuleException("This GSTIN doesn't look right.", "gstin")) : null;
        if (id is null) db.Suppliers.Add(s);
        log.Audit(http.By(), "Supplier saved", s.Name, null, http.Ip());
        await db.SaveChangesAsync(ct);
        return new { s.Id };
    }

    private static void Coupons(RouteGroupBuilder coupons)
    {
        coupons.MapGet("/", async (ShopDbContext db, bool? automatic, CancellationToken ct) => await db.Coupons.AsNoTracking().Where(c => c.Automatic == (automatic ?? false)).OrderByDescending(c => c.CreatedAt).Select(c => new { Coupon = c, Uses = db.CouponUses.Count(u => u.CouponId == c.Id && !u.Cancelled) }).ToListAsync(ct)).Needs(Permissions.Marketing);
        coupons.MapPost("/", (CouponInput input, HttpContext http, ShopDbContext db, ShopLog log, TimeProvider clock, CancellationToken ct) => SaveCouponAsync(null, input, http, db, log, clock, ct)).Needs(Permissions.Marketing);
        coupons.MapPut("/{id:guid}", (Guid id, CouponInput input, HttpContext http, ShopDbContext db, ShopLog log, TimeProvider clock, CancellationToken ct) => SaveCouponAsync(id, input, http, db, log, clock, ct)).Needs(Permissions.Marketing);
        coupons.MapDelete("/{id:guid}", async (Guid id, HttpContext http, ShopDbContext db, ShopLog log, CancellationToken ct) =>
        {
            var c = await db.Coupons.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new ShopRuleException("There is no such code.");
            if (await db.CouponUses.AnyAsync(u => u.CouponId == id, ct)) throw new ShopRuleException("This was used on an order. Switch it off instead.");
            db.Coupons.Remove(c);
            log.Audit(http.By(), "Coupon deleted", c.Code, null, http.Ip());
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).Needs(Permissions.Marketing);
    }

    private static async Task<object> SaveCouponAsync(Guid? id, CouponInput input, HttpContext http, ShopDbContext db, ShopLog log, TimeProvider clock, CancellationToken ct)
    {
        var c = id is null ? new Coupon { CreatedAt = clock.GetUtcNow(), Automatic = input.Automatic } : await db.Coupons.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new ShopRuleException("There is no such code.");
        var code = c.Automatic ? (c.Code.Length > 0 ? c.Code : ShopDb.Reference("AUTO")) : ShopDb.Short(input.Code, 30).ToUpperInvariant();
        if (code.Length < 3 || !code.All(x => char.IsAsciiLetterOrDigit(x) || x == '-') || (!c.Automatic && code.StartsWith("AUTO-", StringComparison.Ordinal))) throw new ShopRuleException("A code has 3 to 30 letters, numbers or dashes.", "code");
        if (input.Kind == DiscountKind.Percent && input.Value is <= 0 or > 100 || input.Kind == DiscountKind.Fixed && input.Value is <= 0 or > 1_000_000) throw new ShopRuleException("Type how much it saves.", "value");
        if (input.EndsAt <= input.StartsAt) throw new ShopRuleException("The end is before the start.", "endsAt");
        if (input.MinimumCart < 0 || input.MaximumDiscount <= 0 || input.UsageLimit <= 0 || input.PerCustomerLimit <= 0) throw new ShopRuleException("The limits are numbers above zero, or empty.");
        (c.Code, c.Name, c.Kind, c.Value, c.MinimumCart, c.MaximumDiscount) = (code, ShopDb.Short(input.Name, 80) is { Length: > 0 } name ? name : code, input.Kind, input.Kind == DiscountKind.FreeShipping ? 0 : input.Value, input.MinimumCart, input.MaximumDiscount);
        (c.StartsAt, c.EndsAt, c.UsageLimit, c.PerCustomerLimit, c.FirstOrderOnly, c.Active) = (input.StartsAt?.ToUniversalTime(), input.EndsAt?.ToUniversalTime(), input.UsageLimit, input.PerCustomerLimit, input.FirstOrderOnly, input.Active);
        (c.CustomerEmail, c.ProductIds, c.CategoryIds) = (string.IsNullOrWhiteSpace(input.CustomerEmail) ? null : CheckoutService.Email(input.CustomerEmail), input.ProductIds ?? [], input.CategoryIds ?? []);
        if (id is null) db.Coupons.Add(c);
        log.Audit(http.By(), id is null ? "Coupon created" : "Coupon changed", c.Code, $"{c.Kind} {c.Value:0.##}", http.Ip());
        await db.SaveChangesAsync(ct);
        return new { c.Id };
    }
}
