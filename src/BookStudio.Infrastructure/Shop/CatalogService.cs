using System.Globalization;
using System.Text;
using BookStudio.Core.Common;
using BookStudio.Core.Shop;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BookStudio.Infrastructure.Shop;

public sealed record PartInput(Guid VariantId, int Quantity);

public sealed record VariantInput(
    Guid? Id, string Name, string Sku, string? Isbn, decimal Price, decimal? SalePrice, decimal? CostPrice, int WeightGrams, decimal LengthCm, decimal WidthCm, decimal HeightCm,
    bool IsDigital, bool Active, int LowStockAt, string? PricingJson, List<PartInput>? Parts);

public sealed record ImageInput(string Url, string Alt);

public sealed record ProductInput(
    ProductType Type, string Name, string? Slug, string? ShortDescription, string? Description, Guid CategoryId, string? Brand, Guid? TaxCategoryId, string? AgeRange, string? Language, string? Theme,
    List<string>? Contents, string? SeoTitle, string? SeoDescription, List<VariantInput> Variants, List<ImageInput> Images);

/// <summary>Creates and changes products. The rule for going on sale is in <see cref="Product.Missing"/>.</summary>
public sealed class CatalogService(ShopDbContext db, ShopSettingsStore settings, IFileStore files, ShopLog log, TimeProvider clock)
{
    public async Task<Product> SaveAsync(Guid? id, ProductInput input, string by, CancellationToken cancellationToken = default)
    {
        Check(input);
        try
        {
            return await db.InTransactionAsync(async () =>
            {
                var product = id is null ? null : await FindAsync(id.Value, cancellationToken);
                if (product is null)
                {
                    product = new Product { CreatedAt = clock.GetUtcNow() };
                    db.Products.Add(product);
                }

                if (!await db.Categories.AnyAsync(c => c.Id == input.CategoryId, cancellationToken))
                {
                    throw new ShopRuleException("Choose a category.", "categoryId");
                }

                var before = product.Variants.ToDictionary(v => v.Id, v => v.CurrentPrice);
                (product.Type, product.Name, product.ShortDescription, product.Description) = (input.Type, input.Name.Trim(), input.ShortDescription?.Trim() ?? "", input.Description?.Trim() ?? "");
                product.Slug = await FreeSlugAsync(db, string.IsNullOrWhiteSpace(input.Slug) ? (product.Slug.Length > 0 ? product.Slug : input.Name) : input.Slug, product.Id, cancellationToken);
                (product.CategoryId, product.Brand, product.TaxCategoryId, product.AgeRange, product.Language, product.Theme) =
                    (input.CategoryId, Trim(input.Brand), input.TaxCategoryId, Trim(input.AgeRange), Trim(input.Language), Trim(input.Theme));
                product.Contents = [.. (input.Contents ?? []).Select(c => c.Trim()).Where(c => c.Length > 0).Take(40)];
                (product.SeoTitle, product.SeoDescription, product.UpdatedAt) = (Trim(input.SeoTitle), Trim(input.SeoDescription), clock.GetUtcNow());
                await VariantsAsync(product, input.Variants, cancellationToken);
                db.ProductImages.RemoveRange(product.Images);
                product.Images = [];
                db.ProductImages.AddRange(input.Images.Select((image, i) => new ProductImage { ProductId = product.Id, Url = image.Url, Alt = ShopDb.Short(image.Alt, 200), Sort = i }));
                await db.SaveChangesAsync(cancellationToken);

                var prices = product.Variants.Where(v => before.TryGetValue(v.Id, out var was) && was != v.CurrentPrice).Select(v => $"{v.Name}: {before[v.Id]:0.##} → {v.CurrentPrice:0.##}").ToList();
                log.Audit(by, id is null ? "Product created" : "Product changed", product.Name, prices.Count > 0 ? "Price " + string.Join("; ", prices) : null);
                if (product.Status == ProductStatus.Active)
                {
                    await EnsureCompleteAsync(product, cancellationToken);
                }

                return product;
            }, cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } db)
        {
            throw new ShopRuleException(db.ConstraintName?.Contains("Isbn", StringComparison.Ordinal) == true ? "Another product has this ISBN." : "Another product has this SKU.", "variants");
        }
    }

    public Task SetStatusAsync(Guid id, ProductStatus status, string by, CancellationToken cancellationToken = default) => db.InTransactionAsync(async () =>
    {
        var product = await FindAsync(id, cancellationToken) ?? throw new ShopRuleException("There is no such product.");
        if (status == ProductStatus.Active)
        {
            if (product.BookId is { } book && !await db.BookOffers.AnyAsync(o => o.BookId == book && o.Published && o.Decision == BookDecision.Approved, cancellationToken))
            {
                throw new ShopRuleException("The book of this product isn't finished in Book Studio, or it was turned down for the shop.");
            }

            await EnsureCompleteAsync(product, cancellationToken);
        }

        log.Audit(by, "Product status", product.Name, $"{product.Status} → {status}");
        (product.Status, product.UpdatedAt, product.DeletedAt) = (status, clock.GetUtcNow(), status == ProductStatus.Archived ? clock.GetUtcNow() : null);
    }, cancellationToken);

    /// <summary>A copy as a draft, with new SKUs and without the ISBN and the book: those belong to one product only.</summary>
    public async Task<Product> CopyAsync(Guid id, string by, CancellationToken cancellationToken = default)
    {
        var from = await FindAsync(id, cancellationToken) ?? throw new ShopRuleException("There is no such product.");
        var tail = System.Security.Cryptography.RandomNumberGenerator.GetString("ABCDEFGHJKMNPQRSTUVWXYZ23456789", 4);
        return await SaveAsync(null, new ProductInput(from.Type, ShopDb.Short(from.Name + " (copy)", 200), null, from.ShortDescription, from.Description, from.CategoryId, from.Brand, from.TaxCategoryId,
            from.AgeRange, from.Language, from.Theme, from.Contents, from.SeoTitle, from.SeoDescription,
            [.. from.Variants.Where(v => !v.IsDigital).Select(v => new VariantInput(null, v.Name, ShopDb.Short($"{v.Sku}-{tail}", 60), null, v.Price, v.SalePrice, v.CostPrice, v.WeightGrams, v.LengthCm, v.WidthCm, v.HeightCm,
                false, v.Active, v.LowStockAt, v.PricingJson, [.. v.Parts.Select(p => new PartInput(p.PartVariantId, p.Quantity))]))],
            [.. from.Images.OrderBy(i => i.Sort).Select(i => new ImageInput(i.Url, i.Alt))]), by, cancellationToken);
    }

    /// <summary>Saves the file customers download for a digital variant.</summary>
    public async Task SetFileAsync(Guid variantId, byte[] pdf, string by, CancellationToken cancellationToken = default)
    {
        if (pdf.Length < 100 || !pdf.AsSpan(0, 5).SequenceEqual("%PDF-"u8))
        {
            throw new ShopRuleException("Use a PDF file.", "file");
        }

        var variant = await db.Variants.Include(v => v.Product).FirstOrDefaultAsync(v => v.Id == variantId && v.IsDigital, cancellationToken) ?? throw new ShopRuleException("There is no such digital variant.");
        var path = $"shop/files/{Guid.CreateVersion7():N}.pdf"; // A new name each time: old orders keep the file they bought.
        await files.SaveAsync(path, pdf, cancellationToken);
        variant.DigitalFile = path;
        log.Audit(by, "Digital file changed", variant.Product!.Name, variant.Name);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<Product?> FindAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Products.Include(p => p.Variants.OrderBy(v => v.Sort)).ThenInclude(v => v.Parts).Include(p => p.Images.OrderBy(i => i.Sort)).Include(p => p.Category).Include(p => p.TaxCategory)
            .AsSplitQuery().FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    /// <summary>A web address for a name that no other product has.</summary>
    public static async Task<string> FreeSlugAsync(ShopDbContext db, string name, Guid? except, CancellationToken cancellationToken = default)
    {
        var slug = Slug(name);
        var taken = await db.Products.AsNoTracking().Where(p => p.Id != except && p.Slug.StartsWith(slug)).Select(p => p.Slug).ToListAsync(cancellationToken);
        for (var i = 2; taken.Contains(slug); i++)
        {
            slug = $"{Slug(name)}-{i}";
        }

        return slug;
    }

    public static string Slug(string name)
    {
        var text = new StringBuilder();
        foreach (var c in name.Normalize(NormalizationForm.FormD).ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(c))
            {
                text.Append(c);
            }
            else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && c is not ('\'' or '’') && text.Length > 0 && text[^1] != '-')
            {
                text.Append('-');
            }
        }

        var slug = text.ToString().Trim('-');
        return slug.Length == 0 ? "item" : slug.Length > 80 ? slug[..80].Trim('-') : slug;
    }

    private async Task EnsureCompleteAsync(Product product, CancellationToken cancellationToken)
    {
        await db.Entry(product).Collection(p => p.Images).LoadAsync(cancellationToken);
        var missing = product.Missing((await settings.GetAsync(cancellationToken)).GstRegistered);
        if (missing.Count > 0)
        {
            throw new ShopRuleException($"This can't be on sale yet. Missing: {string.Join("; ", missing)}.");
        }
    }

    private async Task VariantsAsync(Product product, List<VariantInput> inputs, CancellationToken cancellationToken)
    {
        var kept = new HashSet<Guid>();
        foreach (var (input, sort) in inputs.Select((v, i) => (v, i)))
        {
            var variant = product.Variants.Find(v => v.Id == input.Id);
            if (variant is null)
            {
                variant = new ProductVariant { ProductId = product.Id, IsDigital = input.IsDigital };
                db.Variants.Add(variant);
            }
            else if (variant.IsDigital != input.IsDigital)
            {
                throw new ShopRuleException("A file can't turn into a thing, or the other way round. Add a new variant.", "variants");
            }

            kept.Add(variant.Id);
            (variant.Name, variant.Sku, variant.Isbn, variant.Price, variant.SalePrice, variant.CostPrice) =
                (input.Name.Trim(), input.Sku.Trim().ToUpperInvariant(), Isbn(input.Isbn), PriceCalculator.Round(input.Price), input.SalePrice is > 0 ? PriceCalculator.Round(input.SalePrice.Value) : null, input.CostPrice);
            (variant.WeightGrams, variant.LengthCm, variant.WidthCm, variant.HeightCm, variant.Active, variant.LowStockAt, variant.PricingJson, variant.Sort) =
                (input.WeightGrams, input.LengthCm, input.WidthCm, input.HeightCm, input.Active, Math.Max(0, input.LowStockAt), input.PricingJson is { Length: > 0 and < 20_000 } json ? json : variant.PricingJson, sort);
            await PartsAsync(variant, input.Parts ?? [], cancellationToken);
        }

        foreach (var gone in product.Variants.Where(v => !kept.Contains(v.Id)).ToList())
        {
            // Something with a history stays in the database, only hidden, so old numbers still add up.
            if (await db.StockMoves.AnyAsync(m => m.VariantId == gone.Id, cancellationToken) || await db.OrderItems.AnyAsync(i => i.VariantId == gone.Id, cancellationToken)
                || await db.BundleParts.AnyAsync(p => p.PartVariantId == gone.Id, cancellationToken) || await db.Set<PurchaseOrderItem>().AnyAsync(p => p.VariantId == gone.Id, cancellationToken))
            {
                gone.Active = false;
            }
            else
            {
                db.Variants.Remove(gone);
            }
        }
    }

    private async Task PartsAsync(ProductVariant variant, List<PartInput> parts, CancellationToken cancellationToken)
    {
        var ids = parts.Select(p => p.VariantId).ToList();
        if (parts.Count > 0)
        {
            var fine = !variant.IsDigital && ids.Distinct().Count() == ids.Count && !ids.Contains(variant.Id) && parts.TrueForAll(p => p.Quantity is > 0 and <= 100)
                && await db.Variants.CountAsync(v => ids.Contains(v.Id) && !v.IsDigital && v.Parts.Count == 0, cancellationToken) == ids.Count
                && !await db.Stock.AnyAsync(s => s.VariantId == variant.Id && s.OnHand > 0, cancellationToken);
            if (!fine)
            {
                throw new ShopRuleException("A bundle is made of other single things that go in a parcel, each listed once, and has no stock of its own.", "variants");
            }
        }

        db.BundleParts.RemoveRange(variant.Parts);
        variant.Parts = [];
        db.BundleParts.AddRange(parts.Select(p => new BundlePart { BundleVariantId = variant.Id, PartVariantId = p.VariantId, Quantity = p.Quantity }));
    }

    private static void Check(ProductInput input)
    {
        void Must(bool fine, string message, string field)
        {
            if (!fine) throw new ShopRuleException(message, field);
        }

        Must(input.Name?.Trim().Length is > 0 and <= 200, "Type a name of at most 200 letters.", "name");
        Must((input.ShortDescription?.Length ?? 0) <= 500 && (input.Description?.Length ?? 0) <= 20_000, "The description is too long.", "description");
        Must(input.Variants is { Count: > 0 and <= 50 }, "Add at least one variant.", "variants");
        Must(input.Images is { Count: <= 20 } && input.Images.TrueForAll(i => ShopImages.IsName(i.Url) || (i.Url.StartsWith("shop/", StringComparison.Ordinal) && i.Url.Length < 200)), "A picture isn't one of the shop's.", "images");
        foreach (var v in input.Variants!)
        {
            Must(v.Name?.Trim().Length is > 0 and <= 100, "Every variant needs a name.", "variants");
            Must(v.Sku?.Trim().Length is > 1 and <= 60, "Every variant needs a SKU (its own short code).", "variants");
            Must(v.Price is >= 0 and < 10_000_000 && v.SalePrice is null or (>= 0 and < 10_000_000) && v.CostPrice is null or (>= 0 and < 10_000_000), "A price doesn't look right.", "variants");
            Must(v.SalePrice is null or 0 || v.SalePrice < v.Price, "The sale price must be lower than the price.", "variants");
            Must(v.WeightGrams is >= 0 and <= 100_000 && v.LengthCm is >= 0 and <= 500 && v.WidthCm is >= 0 and <= 500 && v.HeightCm is >= 0 and <= 500, "A weight or size doesn't look right.", "variants");
        }
    }

    private static string? Isbn(string? text)
    {
        var digits = new string([.. (text ?? "").ToUpperInvariant().Where(c => char.IsAsciiDigit(c) || c == 'X')]);
        if (digits.Length == 0)
        {
            return null;
        }

        var fine = digits.Length == 13 && !digits.Contains('X') && digits.Select((c, i) => (c - '0') * (i % 2 == 0 ? 1 : 3)).Sum() % 10 == 0;
        return fine ? digits : throw new ShopRuleException("This ISBN doesn't look right. It has 13 digits.", "variants");
    }

    private static string? Trim(string? text) => string.IsNullOrWhiteSpace(text) ? null : ShopDb.Short(text, 300);
}
