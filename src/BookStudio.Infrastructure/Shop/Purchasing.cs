using BookStudio.Core.Shop;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Shop;

/// <summary>What arrived of one thing.</summary>
public sealed record Arrived(Guid VariantId, int Good, int Damaged);

/// <summary>Purchase orders: ordering from suppliers and receiving the goods into stock.</summary>
public sealed class Purchasing(ShopDbContext db, StockService stock, TimeProvider clock)
{
    public async Task<PurchaseOrder> CreateAsync(Guid supplierId, Guid warehouseId, DateOnly? expectedOn, string? notes, IReadOnlyList<(Guid VariantId, int Quantity, decimal UnitCost)> items, string by, CancellationToken cancellationToken = default)
    {
        if (items.Count == 0 || items.Any(i => i.Quantity <= 0 || i.UnitCost < 0) || items.DistinctBy(i => i.VariantId).Count() != items.Count)
        {
            throw new ShopRuleException("Add each thing once, with a number above zero and its cost.", "items");
        }

        return await db.InTransactionAsync(async () =>
        {
            var order = new PurchaseOrder
            {
                Number = $"PO-{await db.NextNumberAsync("PO", cancellationToken):0000}",
                SupplierId = supplierId, WarehouseId = warehouseId, ExpectedOn = expectedOn, Notes = notes, CreatedBy = by, CreatedAt = clock.GetUtcNow(),
                Items = [.. items.Select(i => new PurchaseOrderItem { VariantId = i.VariantId, Quantity = i.Quantity, UnitCost = i.UnitCost })],
            };
            db.PurchaseOrders.Add(order);
            await db.SaveChangesAsync(cancellationToken);
            return order;
        }, cancellationToken);
    }

    public Task OrderAsync(Guid id, CancellationToken cancellationToken = default) =>
        MoveAsync(id, PurchaseOrderStatus.Ordered, o => o.Status == PurchaseOrderStatus.Draft, cancellationToken);

    public Task CancelAsync(Guid id, CancellationToken cancellationToken = default) =>
        MoveAsync(id, PurchaseOrderStatus.Cancelled, o => o.Status is PurchaseOrderStatus.Draft or PurchaseOrderStatus.Ordered, cancellationToken);

    /// <summary>Books the goods in: the good pieces go on the shelf, the broken ones are counted apart. Never more than
    /// was ordered.</summary>
    public Task<GoodsReceipt> ReceiveAsync(Guid id, IReadOnlyList<Arrived> arrived, string? notes, string by, CancellationToken cancellationToken = default) => db.InTransactionAsync(async () =>
    {
        var order = await LockAsync(id, cancellationToken);
        arrived = [.. arrived.Where(a => a.Good > 0 || a.Damaged > 0)];
        if (order.Status is not (PurchaseOrderStatus.Ordered or PurchaseOrderStatus.PartlyReceived))
        {
            throw new ShopRuleException("Goods can only be received for an order that was sent to the supplier.");
        }

        if (arrived.Count == 0 || arrived.Any(a => a.Good < 0 || a.Damaged < 0) || arrived.DistinctBy(a => a.VariantId).Count() != arrived.Count)
        {
            throw new ShopRuleException("Type how many pieces arrived.", "items");
        }

        var receipt = new GoodsReceipt { Number = $"GRN-{await db.NextNumberAsync("GRN", cancellationToken):0000}", PurchaseOrderId = order.Id, By = by, Notes = notes, At = clock.GetUtcNow() };
        foreach (var a in arrived)
        {
            var item = order.Items.Find(i => i.VariantId == a.VariantId) ?? throw new ShopRuleException("This thing isn't on the purchase order.", "items");
            if (item.Received + a.Good + a.Damaged > item.Quantity)
            {
                throw new ShopRuleException($"Only {item.Quantity - item.Received} more were ordered.", "items");
            }

            item.Received += a.Good + a.Damaged;
            receipt.Items.Add(new GoodsReceiptItem { VariantId = a.VariantId, Good = a.Good, Damaged = a.Damaged });
            if (a.Good > 0)
            {
                await stock.ChangeAsync(a.VariantId, order.WarehouseId, StockMoveType.Received, a.Good, receipt.Number, by, order.Number, cancellationToken);
            }

            if (a.Damaged > 0)
            {
                await stock.ArrivedDamagedAsync(a.VariantId, order.WarehouseId, a.Damaged, receipt.Number, by, cancellationToken);
            }

            // The newest cost price is what the stock value and the profit are worked out from.
            await db.Variants.Where(v => v.Id == a.VariantId).ExecuteUpdateAsync(s => s.SetProperty(v => v.CostPrice, item.UnitCost), cancellationToken);
        }

        db.Add(receipt);
        order.Status = order.Items.TrueForAll(i => i.Received >= i.Quantity) ? PurchaseOrderStatus.Received : PurchaseOrderStatus.PartlyReceived;
        await db.SaveChangesAsync(cancellationToken);
        return receipt;
    }, cancellationToken);

    public async Task PayAsync(Guid id, decimal amount, DateOnly paidOn, string reference, string by, CancellationToken cancellationToken = default)
    {
        if (amount <= 0 || !await db.PurchaseOrders.AnyAsync(o => o.Id == id, cancellationToken))
        {
            throw new ShopRuleException("Type an amount above zero.", "amount");
        }

        db.Add(new SupplierPayment { PurchaseOrderId = id, Amount = amount, PaidOn = paidOn, Reference = reference, By = by });
        await db.SaveChangesAsync(cancellationToken);
    }

    private Task MoveAsync(Guid id, PurchaseOrderStatus to, Func<PurchaseOrder, bool> may, CancellationToken cancellationToken) => db.InTransactionAsync(async () =>
    {
        var order = await LockAsync(id, cancellationToken);
        if (!may(order))
        {
            throw new ShopRuleException($"A purchase order that is {order.Status} can't become {to}.");
        }

        order.Status = to;
    }, cancellationToken);

    private async Task<PurchaseOrder> LockAsync(Guid id, CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM shop.\"PurchaseOrders\" WHERE \"Id\" = {id} FOR UPDATE", cancellationToken);
        return await db.PurchaseOrders.Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == id, cancellationToken) ?? throw new ShopRuleException("There is no such purchase order.");
    }
}
