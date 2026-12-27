using BookStudio.Core.Shop;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Shop;

/// <summary>The only place that changes stock. Every change locks the rows it touches first, so two orders can never sell
/// the same piece, and writes a line in the stock history.</summary>
public sealed class StockService(ShopDbContext db, ShopLog log, TimeProvider clock)
{
    /// <summary>Free pieces of each variant over all active warehouses. A bundle has as many as its scarcest part allows.</summary>
    public async Task<Dictionary<Guid, int>> AvailableAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken cancellationToken = default)
    {
        var parts = await db.BundleParts.AsNoTracking().Where(p => variantIds.Contains(p.BundleVariantId)).ToListAsync(cancellationToken);
        var all = variantIds.Concat(parts.Select(p => p.PartVariantId)).Distinct().ToList();
        var free = await db.Stock.AsNoTracking().Where(s => all.Contains(s.VariantId) && s.Warehouse!.Active)
            .GroupBy(s => s.VariantId).Select(g => new { g.Key, Free = g.Sum(s => s.OnHand - s.Reserved) })
            .ToDictionaryAsync(x => x.Key, x => x.Free, cancellationToken);
        var bundles = parts.GroupBy(p => p.BundleVariantId).ToDictionary(g => g.Key, g => g.Min(p => free.GetValueOrDefault(p.PartVariantId) / p.Quantity));
        return variantIds.Distinct().ToDictionary(id => id, id => bundles.TryGetValue(id, out var n) ? n : free.GetValueOrDefault(id));
    }

    /// <summary>What has to leave the shelf for these things. A bundle counts as its parts, a file as nothing.</summary>
    public async Task<Dictionary<Guid, int>> NeedsAsync(IEnumerable<(Guid VariantId, int Quantity)> items, CancellationToken cancellationToken = default)
    {
        var wanted = items.GroupBy(i => i.VariantId).ToDictionary(g => g.Key, g => g.Sum(i => i.Quantity));
        var parts = (await db.BundleParts.AsNoTracking().Where(p => wanted.Keys.Contains(p.BundleVariantId)).ToListAsync(cancellationToken)).ToLookup(p => p.BundleVariantId);
        var needs = new Dictionary<Guid, int>();
        foreach (var (id, quantity) in wanted)
        {
            if (parts.Contains(id))
            {
                foreach (var part in parts[id])
                {
                    needs[part.PartVariantId] = needs.GetValueOrDefault(part.PartVariantId) + (part.Quantity * quantity);
                }
            }
            else
            {
                needs[id] = needs.GetValueOrDefault(id) + quantity;
            }
        }

        return needs;
    }

    /// <summary>Keeps pieces aside for an order until it is paid or runs out. Throws when there aren't enough.</summary>
    public Task ReserveAsync(Order order, CancellationToken cancellationToken = default) => db.InTransactionAsync(async () =>
    {
        var needs = await NeedsAsync(order.Items.Where(i => !i.IsDigital && i.VariantId is not null).Select(i => (i.VariantId!.Value, i.Quantity)), cancellationToken);
        if (needs.Count == 0)
        {
            return;
        }

        var levels = await LockAsync(needs.Keys, null, cancellationToken);
        var warehouses = await db.Warehouses.AsNoTracking().Where(w => w.Active).OrderByDescending(w => w.IsDefault).ThenBy(w => w.Code).Select(w => w.Id).ToListAsync(cancellationToken);
        int Free(Guid variant, Guid warehouse) => levels.Find(l => l.VariantId == variant && l.WarehouseId == warehouse)?.Available ?? 0;

        // One warehouse that has everything makes one parcel; only without one is the order split.
        var whole = warehouses.Where(w => needs.All(n => Free(n.Key, w) >= n.Value)).Take(1).ToList();
        foreach (var (variant, quantity) in needs)
        {
            var left = quantity;
            foreach (var warehouse in whole.Count > 0 ? whole : warehouses)
            {
                var take = Math.Min(left, Free(variant, warehouse));
                if (take <= 0)
                {
                    continue;
                }

                var level = levels.First(l => l.VariantId == variant && l.WarehouseId == warehouse);
                Write(level, StockMoveType.Reserved, level.Available, -take, order.Number, "shop", null);
                level.Reserved += take;
                db.Reservations.Add(new StockReservation { OrderId = order.Id, VariantId = variant, WarehouseId = warehouse, Quantity = take, CreatedAt = clock.GetUtcNow() });
                left -= take;
            }

            if (left > 0)
            {
                var name = await db.Variants.Where(v => v.Id == variant).Select(v => v.Product!.Name).FirstAsync(cancellationToken);
                throw new ShopRuleException($"There aren't enough of “{name}” left. Please change your cart.", "stock");
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }, cancellationToken);

    /// <summary>The order is paid: the kept pieces leave the stock.</summary>
    public Task CommitAsync(Order order, CancellationToken cancellationToken = default) => EndAsync(order, sold: true, cancellationToken);

    /// <summary>The order won't be paid: the kept pieces are free again.</summary>
    public Task ReleaseAsync(Order order, CancellationToken cancellationToken = default) => EndAsync(order, sold: false, cancellationToken);

    private Task EndAsync(Order order, bool sold, CancellationToken cancellationToken) => db.InTransactionAsync(async () =>
    {
        var held = await db.Reservations.Where(r => r.OrderId == order.Id && r.Status == ReservationStatus.Held).ToListAsync(cancellationToken);
        if (held.Count == 0)
        {
            return;
        }

        var levels = await LockAsync(held.Select(r => r.VariantId), null, cancellationToken);
        foreach (var reservation in held)
        {
            var level = levels.First(l => l.VariantId == reservation.VariantId && l.WarehouseId == reservation.WarehouseId);
            if (sold)
            {
                Write(level, StockMoveType.Sold, level.OnHand, -reservation.Quantity, order.Number, "shop", null);
                level.OnHand -= reservation.Quantity;
            }
            else
            {
                Write(level, StockMoveType.Released, level.Available, reservation.Quantity, order.Number, "shop", null);
            }

            level.Reserved -= reservation.Quantity;
            reservation.Status = sold ? ReservationStatus.Committed : ReservationStatus.Released;
        }

        await db.SaveChangesAsync(cancellationToken);
        if (sold)
        {
            await WarnLowAsync(held.Select(r => r.VariantId).Distinct().ToList(), cancellationToken);
        }
    }, cancellationToken);

    /// <summary>Puts the pieces of a paid order back: cancelled before it left, or come back from the customer.</summary>
    /// <param name="order">The order.</param>
    /// <param name="type"><see cref="StockMoveType.CancelledSale"/> or <see cref="StockMoveType.Returned"/>.</param>
    /// <param name="damaged">How many of each variant came back broken; they are counted apart and not sold again.</param>
    /// <param name="by">Who did it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public Task PutBackAsync(Order order, StockMoveType type, IReadOnlyDictionary<Guid, int>? damaged, string by, CancellationToken cancellationToken = default) => db.InTransactionAsync(async () =>
    {
        var sold = await db.Reservations.Where(r => r.OrderId == order.Id && r.Status == ReservationStatus.Committed).ToListAsync(cancellationToken);
        var levels = await LockAsync(sold.Select(r => r.VariantId), null, cancellationToken);
        var broken = damaged?.ToDictionary() ?? [];
        foreach (var reservation in sold)
        {
            var level = levels.First(l => l.VariantId == reservation.VariantId && l.WarehouseId == reservation.WarehouseId);
            var bad = Math.Clamp(broken.GetValueOrDefault(reservation.VariantId), 0, reservation.Quantity);
            broken[reservation.VariantId] = broken.GetValueOrDefault(reservation.VariantId) - bad;
            var good = reservation.Quantity - bad;
            if (good > 0)
            {
                Write(level, type, level.OnHand, good, order.Number, by, null);
                level.OnHand += good;
            }

            if (bad > 0)
            {
                Write(level, StockMoveType.Damaged, level.OnHand, 0, order.Number, by, $"{bad} came back damaged");
                level.Damaged += bad;
            }

            reservation.Status = ReservationStatus.Released;
        }

        await db.SaveChangesAsync(cancellationToken);
    }, cancellationToken);

    /// <summary>Adds or takes pieces: opening stock, goods received, adjustments, damage.</summary>
    public Task ChangeAsync(Guid variantId, Guid warehouseId, StockMoveType type, int change, string? reference, string by, string? remarks, CancellationToken cancellationToken = default) => db.InTransactionAsync(async () =>
    {
        if (change == 0)
        {
            throw new ShopRuleException("The number can't be zero.", "quantity");
        }

        var level = await OneAsync(variantId, warehouseId, cancellationToken);
        if (level.OnHand + change < level.Reserved)
        {
            throw new ShopRuleException(level.Reserved > 0
                ? $"There are {level.OnHand} pieces, and {level.Reserved} are kept for orders being paid."
                : $"There are only {level.OnHand} pieces.", "quantity");
        }

        Write(level, type, level.OnHand, change, reference, by, remarks);
        level.OnHand += change;
        if (type == StockMoveType.Damaged)
        {
            level.Damaged -= change;
        }

        await db.SaveChangesAsync(cancellationToken);
        if (change < 0)
        {
            await WarnLowAsync([variantId], cancellationToken);
        }
    }, cancellationToken);

    /// <summary>Notes pieces that arrived broken. They were never on the shelf.</summary>
    public Task ArrivedDamagedAsync(Guid variantId, Guid warehouseId, int quantity, string reference, string by, CancellationToken cancellationToken = default) => db.InTransactionAsync(async () =>
    {
        var level = await OneAsync(variantId, warehouseId, cancellationToken);
        Write(level, StockMoveType.Damaged, level.OnHand, 0, reference, by, $"{quantity} arrived damaged");
        level.Damaged += quantity;
        await db.SaveChangesAsync(cancellationToken);
    }, cancellationToken);

    /// <summary>Sets the shelf to what was counted by hand.</summary>
    public Task CountAsync(Guid variantId, Guid warehouseId, int counted, string by, string? remarks, CancellationToken cancellationToken = default) => db.InTransactionAsync(async () =>
    {
        var level = await OneAsync(variantId, warehouseId, cancellationToken);
        if (counted == level.OnHand)
        {
            return;
        }

        await ChangeAsync(variantId, warehouseId, StockMoveType.Reconciled, counted - level.OnHand, null, by, remarks ?? $"Counted {counted}", cancellationToken);
    }, cancellationToken);

    public Task TransferAsync(Guid variantId, Guid from, Guid to, int quantity, string by, string? remarks, CancellationToken cancellationToken = default) => db.InTransactionAsync(async () =>
    {
        if (from == to || quantity <= 0)
        {
            throw new ShopRuleException("Choose two different warehouses and at least one piece.", "quantity");
        }

        await EnsureRowAsync(variantId, from, cancellationToken);
        await EnsureRowAsync(variantId, to, cancellationToken);
        await LockAsync([variantId], null, cancellationToken); // both rows in one go, so two transfers can't block each other
        var reference = ShopDb.Reference("TR");
        await ChangeAsync(variantId, from, StockMoveType.TransferOut, -quantity, reference, by, remarks, cancellationToken);
        await ChangeAsync(variantId, to, StockMoveType.TransferIn, quantity, reference, by, remarks, cancellationToken);
    }, cancellationToken);

    /// <summary>Tells the team when a variant has run low or out. Not more than once a day for each.</summary>
    public async Task WarnLowAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken cancellationToken = default)
    {
        var free = await AvailableAsync(variantIds, cancellationToken);
        var variants = await db.Variants.AsNoTracking().Include(v => v.Product)
            .Where(v => variantIds.Contains(v.Id) && !v.IsDigital && v.Active && v.Product!.Status == ProductStatus.Active).ToListAsync(cancellationToken);
        var since = clock.GetUtcNow().AddDays(-1);
        foreach (var v in variants.Where(v => free[v.Id] <= v.LowStockAt))
        {
            var kind = free[v.Id] <= 0 ? "Out of stock" : "Low stock";
            var link = $"#/inventory?q={v.Sku}";
            if (!await db.Notices.AnyAsync(n => n.Kind == kind && n.Link == link && n.At > since, cancellationToken))
            {
                log.Notice(kind, $"{v.Product!.Name}, {v.Name}: {free[v.Id]} left.", link);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private void Write(StockLevel level, StockMoveType type, int before, int change, string? reference, string by, string? remarks) =>
        db.StockMoves.Add(new StockMove
        {
            VariantId = level.VariantId, WarehouseId = level.WarehouseId, Type = type, Before = before, Change = change, After = before + change,
            Reference = reference, By = by, Remarks = remarks, At = clock.GetUtcNow(),
        });

    private async Task<StockLevel> OneAsync(Guid variantId, Guid warehouseId, CancellationToken cancellationToken)
    {
        await EnsureRowAsync(variantId, warehouseId, cancellationToken);
        return (await LockAsync([variantId], warehouseId, cancellationToken)).Single();
    }

    private async Task EnsureRowAsync(Guid variantId, Guid warehouseId, CancellationToken cancellationToken)
    {
        var fits = await db.Variants.AnyAsync(v => v.Id == variantId && !v.IsDigital && v.Parts.Count == 0, cancellationToken)
            && await db.Warehouses.AnyAsync(w => w.Id == warehouseId, cancellationToken);
        if (!fits)
        {
            throw new ShopRuleException("Files and bundles have no stock of their own. Choose a thing and a warehouse.", "variantId");
        }

        await db.Database.ExecuteSqlAsync($"INSERT INTO shop.\"Stock\" (\"VariantId\", \"WarehouseId\", \"OnHand\", \"Reserved\", \"Damaged\") VALUES ({variantId}, {warehouseId}, 0, 0, 0) ON CONFLICT DO NOTHING", cancellationToken);
    }

    /// <summary>Locks the rows until the transaction ends, always in the same order so two orders can't block each other,
    /// and reads them fresh.</summary>
    private async Task<List<StockLevel>> LockAsync(IEnumerable<Guid> variantIds, Guid? warehouseId, CancellationToken cancellationToken)
    {
        var ids = variantIds.Distinct().ToArray();
        var levels = await db.Stock.FromSql($"SELECT * FROM shop.\"Stock\" WHERE \"VariantId\" = ANY({ids}) AND ({warehouseId}::uuid IS NULL OR \"WarehouseId\" = {warehouseId}) ORDER BY \"VariantId\", \"WarehouseId\" FOR UPDATE").ToListAsync(cancellationToken);
        foreach (var level in levels)
        {
            // Rows this context already knew keep their old numbers otherwise.
            await db.Entry(level).ReloadAsync(cancellationToken);
        }

        return levels;
    }
}
