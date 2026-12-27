using BookStudio.Core.Shop;
using BookStudio.Infrastructure.Shop;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Shop;

public sealed class ShopStockTests(ShopWorld shop) : IClassFixture<ShopWorld>
{
    [Fact]
    public async Task Twenty_customers_at_once_cannot_buy_more_than_five_pieces()
    {
        var variant = await shop.ProductAsync(stock: 5);
        var tries = await Task.WhenAll(Enumerable.Range(0, 20).Select(async _ =>
        {
            try { await shop.OrderAsync(variant); return true; }
            catch (ShopRuleException) { return false; }
        }));
        var stock = await shop.StockAsync(variant);
        Assert.Equal((5, 5, 5), (tries.Count(t => t), stock.OnHand, stock.Reserved));
    }

    [Fact]
    public async Task Paying_takes_the_stock_and_cancelling_puts_it_back_with_a_full_history()
    {
        var variant = await shop.ProductAsync(stock: 10);
        var order = await shop.PaidOrderAsync(variant, 3);
        Assert.Equal((7, 0), ((await shop.StockAsync(variant)).OnHand, (await shop.StockAsync(variant)).Reserved));
        await shop.RunAsync(sp => sp.GetRequiredService<PaymentService>().CancelAsync(order.Id, "admin", "Changed my mind", false));
        Assert.Equal(10, (await shop.StockAsync(variant)).OnHand);
        var moves = await shop.DbAsync(db => db.StockMoves.Where(m => m.VariantId == variant).OrderBy(m => m.At).ThenBy(m => m.Id).ToListAsync());
        Assert.Equal([StockMoveType.Opening, StockMoveType.Reserved, StockMoveType.Sold, StockMoveType.CancelledSale], moves.Select(m => m.Type));
        Assert.All(moves, m => Assert.Equal(m.After, m.Before + m.Change));
    }

    [Fact]
    public async Task A_bundle_takes_its_parts_and_is_as_scarce_as_the_scarcest()
    {
        var (a, b) = (await shop.ProductAsync(stock: 10), await shop.ProductAsync(stock: 4));
        var bundle = await shop.ProductAsync(price: 250, parts: [new(a, 1), new(b, 2)]);
        Assert.Equal(2, (await shop.RunAsync(sp => sp.GetRequiredService<StockService>().AvailableAsync([bundle])))[bundle]);
        await shop.PaidOrderAsync(bundle, 2);
        Assert.Equal((8, 0), ((await shop.StockAsync(a)).OnHand, (await shop.StockAsync(b)).OnHand));
        await Assert.ThrowsAsync<ShopRuleException>(() => shop.OrderAsync(bundle));
    }

    [Fact]
    public async Task Stock_moves_between_warehouses_and_never_below_what_is_kept()
    {
        var variant = await shop.ProductAsync(stock: 5);
        await shop.OrderAsync(variant, 4);
        await shop.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ShopDbContext>();
            var service = sp.GetRequiredService<StockService>();
            var main = await ShopWorld.WarehouseAsync(db);
            var other = new Warehouse { Name = "Other", Code = "O" + Guid.NewGuid().ToString("N")[..6] };
            db.Warehouses.Add(other);
            await db.SaveChangesAsync();
            await Assert.ThrowsAsync<ShopRuleException>(() => service.TransferAsync(variant, main, other.Id, 2, "x", null));
            await service.TransferAsync(variant, main, other.Id, 1, "x", null);
            await Assert.ThrowsAsync<ShopRuleException>(() => service.ChangeAsync(variant, main, StockMoveType.Adjustment, -1, null, "x", "lost"));
            await service.CountAsync(variant, other.Id, 3, "x", null);
            Assert.Equal((4, 3), ((await db.Stock.AsNoTracking().FirstAsync(s => s.VariantId == variant && s.WarehouseId == main)).OnHand, (await db.Stock.AsNoTracking().FirstAsync(s => s.VariantId == variant && s.WarehouseId == other.Id)).OnHand));
        });
    }

    [Fact]
    public async Task Goods_are_received_in_parts_and_never_more_than_ordered()
    {
        var variant = await shop.ProductAsync(stock: 0);
        await shop.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ShopDbContext>();
            var buying = sp.GetRequiredService<Purchasing>();
            var supplier = new Supplier { Name = "Printer" };
            db.Suppliers.Add(supplier);
            await db.SaveChangesAsync();
            var po = await buying.CreateAsync(supplier.Id, await ShopWorld.WarehouseAsync(db), null, null, [(variant, 10, 31m)], "x");
            await Assert.ThrowsAsync<ShopRuleException>(() => buying.ReceiveAsync(po.Id, [new(variant, 1, 0)], null, "x"));
            await buying.OrderAsync(po.Id);
            await buying.ReceiveAsync(po.Id, [new(variant, 5, 1)], null, "x");
            Assert.Equal(PurchaseOrderStatus.PartlyReceived, (await db.PurchaseOrders.AsNoTracking().FirstAsync(p => p.Id == po.Id)).Status);
            await Assert.ThrowsAsync<ShopRuleException>(() => buying.ReceiveAsync(po.Id, [new(variant, 5, 0)], null, "x"));
            db.ChangeTracker.Clear();
            await buying.ReceiveAsync(po.Id, [new(variant, 4, 0)], null, "x");
            Assert.Equal(PurchaseOrderStatus.Received, (await db.PurchaseOrders.AsNoTracking().FirstAsync(p => p.Id == po.Id)).Status);
            Assert.Equal(31m, (await db.Variants.AsNoTracking().FirstAsync(v => v.Id == variant)).CostPrice);
        });
        var stock = await shop.StockAsync(variant);
        Assert.Equal((9, 1), (stock.OnHand, stock.Damaged));
    }

    [Fact]
    public async Task Changing_a_product_keeps_a_variant_that_was_sold_and_low_stock_is_reported_once()
    {
        var variant = await shop.ProductAsync(stock: 3);
        await shop.PaidOrderAsync(variant, 1);
        await shop.PaidOrderAsync(variant, 1);
        await shop.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ShopDbContext>();
            var catalog = sp.GetRequiredService<CatalogService>();
            var row = await db.Variants.AsNoTracking().Include(v => v.Product).FirstAsync(v => v.Id == variant);
            Assert.Equal(1, await db.Notices.CountAsync(n => n.Kind == "Low stock" && n.Link!.EndsWith(row.Sku)));
            var p = row.Product!;
            await catalog.SaveAsync(p.Id, new ProductInput(p.Type, p.Name, p.Slug, "", "Text", p.CategoryId, null, p.TaxCategoryId, null, null, null, null, null, null,
                [new VariantInput(null, "New", row.Sku + "-N", null, 80, null, null, 100, 1, 1, 1, false, true, 1, null, null)], [new ImageInput("shop/y.webp", "y")]), "x");
            Assert.False((await db.Variants.AsNoTracking().FirstAsync(v => v.Id == variant)).Active);
            Assert.Equal(1, await db.ProductImages.CountAsync(i => i.ProductId == p.Id));
        });
    }
}
