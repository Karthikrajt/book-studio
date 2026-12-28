using System.Net.Mail;
using System.Text.RegularExpressions;
using BookStudio.Core.Shop;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BookStudio.Infrastructure.Shop;

public sealed record CartLine(Guid VariantId, int Quantity);

/// <summary>What the browser sends. It holds no prices: those only come from the database.</summary>
public sealed record CheckoutRequest(List<CartLine> Items, string? Coupon = null, string? ShippingOption = null, string? Email = null, PostalAddress? Address = null, string? Gstin = null, string? Note = null, string? RequestKey = null);

public sealed record DeliveryOption(string Id, string Name, decimal Price, int? Days);

public sealed record QuoteLine(Guid VariantId, Guid ProductId, string Slug, string Name, string VariantName, string? ImageUrl, bool IsDigital, int Quantity, decimal UnitPrice, decimal Discount, decimal Total, int? Available, string? Problem);

public sealed record Quote(
    IReadOnlyList<QuoteLine> Lines, decimal Subtotal, decimal Discount, decimal Shipping, decimal Tax, decimal Total, string? Coupon, string? CouponMessage, string? Promotion,
    bool NeedsDelivery, IReadOnlyList<DeliveryOption> DeliveryOptions, string? DeliveryOption, IReadOnlyList<string> Problems);

/// <summary>One line of an offer the team makes for an enquiry.</summary>
public sealed record OfferLine(string Name, int Quantity, decimal UnitPrice, Guid? TaxCategoryId);

/// <summary>Prices a cart and turns it into an order. Everything is worked out again here from the database; what the
/// browser showed counts for nothing.</summary>
public sealed partial class CheckoutService(ShopDbContext db, StockService stock, ShopSettingsStore settings, IEnumerable<IShippingProvider> couriers, TimeProvider clock)
{
    private const int MaxLines = 50, MaxQuantity = 200;

    private sealed record Priced(Quote Quote, List<(ProductVariant Variant, int Quantity)> Items, PriceTotals Totals, Coupon? Coupon, StoreSettings Store, DeliveryOption? Delivery);

    public async Task<Quote> QuoteAsync(CheckoutRequest request, string? email, CancellationToken cancellationToken = default) => (await PriceAsync(request, email, cancellationToken)).Quote;

    public async Task<Order> PlaceAsync(CheckoutRequest request, string? userId, CancellationToken cancellationToken = default)
    {
        if (request.RequestKey is not { Length: >= 20 and <= 100 })
        {
            throw new ShopRuleException("Please reload the page and try again.");
        }

        var email = Email(request.Email);
        if (await db.Orders.AsNoTracking().Include(o => o.Items).FirstOrDefaultAsync(o => o.RequestKey == request.RequestKey, cancellationToken) is { } before)
        {
            return Same(before, userId, email);
        }

        var first = await PriceAsync(request, email, cancellationToken);
        if (first.Quote.Problems.Count > 0)
        {
            throw new ShopRuleException(first.Quote.Problems[0], first.Quote.Lines.Any(l => l.Problem is not null) ? "stock" : null);
        }

        var address = Address(request.Address, first.Quote.NeedsDelivery);
        if (first.Coupon is null && !string.IsNullOrWhiteSpace(request.Coupon) && first.Quote.Promotion is null)
        {
            throw new ShopRuleException(first.Quote.CouponMessage ?? "This code can't be used.", "coupon");
        }

        try
        {
            return await db.InTransactionAsync(async () =>
            {
                if (first.Coupon is { } coupon)
                {
                    await UseCouponAsync(coupon.Id, first, email, cancellationToken);
                }

                var now = clock.GetUtcNow();
                var order = new Order
                {
                    Number = ShopDb.Reference("DR"), UserId = userId, Email = email, Address = address, BuyerGstin = Gstin(request.Gstin, address.StateCode), RequestKey = request.RequestKey,
                    CustomerNote = string.IsNullOrWhiteSpace(request.Note) ? null : ShopDb.Short(request.Note, 500), CreatedAt = now, ExpiresAt = now.AddMinutes(Math.Clamp(first.Store.MinutesToPay, 10, 1440)),
                    CouponId = first.Coupon?.Id, CouponCode = first.Coupon?.Code, ShippingOption = first.Delivery?.Name,
                    Items = [.. first.Items.Select((item, i) => Line(item.Variant, item.Quantity, first.Totals.Lines[i], first.Store.GstRegistered))],
                };
                Money(order, first.Totals);
                db.Orders.Add(order);
                if (first.Coupon is not null)
                {
                    db.CouponUses.Add(new CouponUse { CouponId = first.Coupon.Id, OrderId = order.Id, Email = email, At = now });
                }

                await db.SaveChangesAsync(cancellationToken);
                await stock.ReserveAsync(order, cancellationToken);
                return order;
            }, cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_Orders_RequestKey" })
        {
            // The same tap arrived twice at the same moment.
            return Same(await db.Orders.AsNoTracking().Include(o => o.Items).FirstAsync(o => o.RequestKey == request.RequestKey, cancellationToken), userId, email);
        }
    }

    /// <summary>Turns an enquiry into an offer the customer can pay: an order with its own lines and prices.</summary>
    public Task<Order> OfferAsync(Guid enquiryId, string email, PostalAddress address, IReadOnlyList<OfferLine> lines, decimal delivery, int daysToPay, string? note, CancellationToken cancellationToken = default) => db.InTransactionAsync(async () =>
    {
        var store = await settings.GetAsync(cancellationToken);
        var enquiry = await db.Enquiries.FirstOrDefaultAsync(e => e.Id == enquiryId, cancellationToken) ?? throw new ShopRuleException("There is no such enquiry.");
        if (enquiry.OrderId is { } old && await db.Orders.AnyAsync(o => o.Id == old && o.Status != OrderStatus.Cancelled, cancellationToken))
        {
            throw new ShopRuleException("This enquiry already has an offer. Cancel that order first.");
        }

        if (lines.Count is 0 or > MaxLines || lines.Any(l => string.IsNullOrWhiteSpace(l.Name) || l.Quantity is <= 0 or > 10_000 || l.UnitPrice is <= 0 or > 1_000_000) || delivery is < 0 or > 100_000)
        {
            throw new ShopRuleException("Every line needs a name, a number and a price.", "lines");
        }

        address = Address(address, needsDelivery: true);
        var taxes = await db.TaxCategories.AsNoTracking().ToDictionaryAsync(t => t.Id, cancellationToken);
        TaxCategory? Tax(OfferLine l) => l.TaxCategoryId is { } id ? taxes.GetValueOrDefault(id) : null;
        if (store.GstRegistered && lines.Any(l => Tax(l) is null))
        {
            throw new ShopRuleException("Choose a tax category for every line.", "lines");
        }

        var totals = PriceCalculator.Calculate([.. lines.Select(l => new PriceLine(Guid.Empty, Guid.Empty, l.UnitPrice, l.Quantity, Tax(l)?.RatePercent ?? 0))], null, delivery, store.ShippingTaxPercent, store.GstRegistered, address.StateCode == store.StateCode);
        var now = clock.GetUtcNow();
        var order = new Order
        {
            Number = ShopDb.Reference("DR"), Email = Email(email), Address = address, EnquiryId = enquiryId, CustomerNote = note is null ? null : ShopDb.Short(note, 500), CreatedAt = now,
            ExpiresAt = now.AddDays(Math.Clamp(daysToPay, 1, 30)), ShippingOption = "Delivery",
            Items = [.. lines.Select((l, i) => new OrderItem
            {
                Name = ShopDb.Short(l.Name, 200), Sku = "CUSTOM", CategoryName = "Return gifts", Quantity = l.Quantity, UnitPrice = l.UnitPrice, HsnCode = Tax(l)?.HsnCode ?? "", TaxRate = store.GstRegistered ? Tax(l)!.RatePercent : 0,
                Taxable = totals.Lines[i].Taxable, Cgst = totals.Lines[i].Cgst, Sgst = totals.Lines[i].Sgst, Igst = totals.Lines[i].Igst, Total = totals.Lines[i].Total,
            })],
        };
        Money(order, totals);
        db.Orders.Add(order);
        (enquiry.OrderId, enquiry.Status) = (order.Id, EnquiryStatus.Quoted);
        await db.SaveChangesAsync(cancellationToken);
        return order;
    }, cancellationToken);

    private async Task<Priced> PriceAsync(CheckoutRequest request, string? email, CancellationToken cancellationToken)
    {
        var store = await settings.GetAsync(cancellationToken);
        var wanted = (request.Items ?? []).GroupBy(i => i.VariantId).Select(g => (Id: g.Key, Quantity: g.Sum(i => (long)i.Quantity))).ToList();
        if (wanted.Count > MaxLines || wanted.Exists(w => w.Quantity is <= 0 or > MaxQuantity))
        {
            throw new ShopRuleException($"One order can have at most {MaxLines} different things and {MaxQuantity} of each.", "items");
        }

        var ids = wanted.Select(w => w.Id).ToList();
        var variants = await db.Variants.AsNoTracking().Include(v => v.Product!.Category).Include(v => v.Product!.TaxCategory).Include(v => v.Product!.Images).Where(v => ids.Contains(v.Id)).ToDictionaryAsync(v => v.Id, cancellationToken);
        var free = await stock.AvailableAsync(ids, cancellationToken);
        var items = new List<(ProductVariant Variant, int Quantity)>();
        var problems = new List<string>();
        if (!store.Open)
        {
            problems.Add("The shop isn't open for orders yet.");
        }

        var gone = 0;
        foreach (var (id, quantity) in wanted)
        {
            if (variants.GetValueOrDefault(id) is { Active: true, Product.Status: ProductStatus.Active } v)
            {
                items.Add((v, (int)quantity));
            }
            else
            {
                gone++;
            }
        }

        if (gone > 0) problems.Add(gone == 1 ? "One thing in your cart is no longer sold. Please take it out." : $"{gone} things in your cart are no longer sold. Please take them out.");
        if (wanted.Count == 0) problems.Add("Your cart is empty.");

        // Several lines can need the same piece: a book and a bundle with that book.
        var short_ = new HashSet<Guid>();
        var needs = await stock.NeedsAsync(items.Where(i => !i.Variant.IsDigital).Select(i => (i.Variant.Id, i.Quantity)), cancellationToken);
        var partsFree = await stock.AvailableAsync(needs.Keys, cancellationToken);
        var scarce = needs.Where(n => partsFree[n.Key] < n.Value).Select(n => n.Key).ToHashSet();
        if (scarce.Count > 0)
        {
            var bundles = await db.BundleParts.AsNoTracking().Where(p => ids.Contains(p.BundleVariantId) && scarce.Contains(p.PartVariantId)).Select(p => p.BundleVariantId).ToListAsync(cancellationToken);
            short_.UnionWith(scarce.Concat(bundles));
            problems.Add("Some things in your cart aren't in stock in that number.");
        }

        var needsDelivery = items.Exists(i => !i.Variant.IsDigital);
        var lines = items.Select(i => new PriceLine(i.Variant.ProductId, i.Variant.Product!.CategoryId, i.Variant.CurrentPrice, i.Quantity, i.Variant.Product.TaxCategory?.RatePercent ?? 0)).ToList();
        var same = request.Address is null || request.Address.StateCode == store.StateCode;
        PriceTotals Sum(Coupon? coupon, decimal shipping) => PriceCalculator.Calculate(lines, coupon, shipping, store.ShippingTaxPercent, store.GstRegistered, same);

        var (coupon, couponMessage) = await CouponAsync(request.Coupon, lines, needsDelivery, email, c => Sum(c, 0).Discount, cancellationToken);
        var goods = Sum(coupon, 0);
        var options = needsDelivery ? await DeliveryAsync(request, items, goods.Total, store, problems, cancellationToken) : [];
        var delivery = options.FirstOrDefault(o => o.Id == request.ShippingOption) ?? options.FirstOrDefault();
        var totals = Sum(coupon, delivery?.Price ?? 0);
        var quote = new Quote(
            [.. items.Select((i, n) => new QuoteLine(i.Variant.Id, i.Variant.ProductId, i.Variant.Product!.Slug, i.Variant.Product.Name, i.Variant.Name, i.Variant.Product.Images.OrderBy(x => x.Sort).FirstOrDefault()?.Url, i.Variant.IsDigital,
                i.Quantity, i.Variant.CurrentPrice, totals.Lines[n].Discount, totals.Lines[n].Total, i.Variant.IsDigital ? null : Math.Max(0, free[i.Variant.Id]),
                short_.Contains(i.Variant.Id) ? (free[i.Variant.Id] <= 0 ? "Sold out" : $"Only {free[i.Variant.Id]} left") : null))],
            totals.Subtotal, totals.Discount, totals.Shipping, totals.Tax, totals.Total, coupon is { Automatic: false } ? coupon.Code : null, couponMessage, coupon is { Automatic: true } ? coupon.Name : null,
            needsDelivery, options, delivery?.Id, problems);
        return new Priced(quote, items, totals, coupon, store, delivery);
    }

    /// <summary>One discount per order: the typed code or a running promotion, whichever saves more.</summary>
    private async Task<(Coupon? Best, string? Message)> CouponAsync(string? code, List<PriceLine> lines, bool needsDelivery, string? email, Func<Coupon, decimal> saves, CancellationToken cancellationToken)
    {
        code = code?.Trim().ToUpperInvariant() ?? "";
        var candidates = await db.Coupons.AsNoTracking().Where(c => c.Active && (c.Automatic || c.Code == code)).ToListAsync(cancellationToken);
        Coupon? best = null;
        string? message = code.Length > 0 && !candidates.Exists(c => !c.Automatic) ? "We don't know this code." : null;
        foreach (var coupon in candidates)
        {
            if (await ProblemAsync(coupon, lines, email, cancellationToken) is { } problem)
            {
                message = coupon.Automatic ? message : problem;
                continue;
            }

            if (coupon.Kind == DiscountKind.FreeShipping && !needsDelivery)
            {
                message = coupon.Automatic ? message : "This code is for free delivery, and nothing in your cart needs delivery.";
                continue;
            }

            if (best is null || Worth(coupon) > Worth(best) || (Worth(coupon) == Worth(best) && !coupon.Automatic))
            {
                best = coupon;
            }
        }

        if (best is { Automatic: true } && code.Length > 0 && message is null)
        {
            message = $"“{best.Name}” already saves you more than this code.";
        }

        return (best, message);

        // Free delivery has no fixed worth here, so it only wins from discounts of nothing, unless it was typed.
        decimal Worth(Coupon c) => c.Kind == DiscountKind.FreeShipping ? (c.Automatic ? 0.01m : 0.02m) : saves(c);
    }

    private async Task<string?> ProblemAsync(Coupon coupon, IReadOnlyList<PriceLine> lines, string? email, CancellationToken cancellationToken)
    {
        var uses = db.CouponUses.AsNoTracking().Where(u => u.CouponId == coupon.Id && !u.Cancelled);
        var mail = email?.Trim().ToLowerInvariant();
        return coupon.Problem(
            lines.Where(l => coupon.Covers(l.ProductId, l.CategoryId)).Sum(l => l.UnitPrice * l.Quantity), lines.Sum(l => l.UnitPrice * l.Quantity),
            coupon.UsageLimit is null ? 0 : await uses.CountAsync(cancellationToken),
            coupon.PerCustomerLimit is null || mail is null ? 0 : await uses.CountAsync(u => u.Email == mail, cancellationToken),
            coupon.FirstOrderOnly && mail is not null ? await db.Orders.CountAsync(o => o.Email == mail && o.Status != OrderStatus.Cancelled, cancellationToken) : 0,
            mail, clock.GetUtcNow());
    }

    // The coupon's row stays locked until the order is saved, so the last use can't be taken twice.
    private async Task UseCouponAsync(Guid id, Priced first, string email, CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM shop.\"Coupons\" WHERE \"Id\" = {id} FOR UPDATE", cancellationToken);
        var coupon = await db.Coupons.AsNoTracking().FirstAsync(c => c.Id == id, cancellationToken);
        var lines = first.Items.Select(i => new PriceLine(i.Variant.ProductId, i.Variant.Product!.CategoryId, i.Variant.CurrentPrice, i.Quantity, 0)).ToList();
        if (await ProblemAsync(coupon, lines, email, cancellationToken) is { } problem)
        {
            throw new ShopRuleException(problem, "coupon");
        }
    }

    private async Task<List<DeliveryOption>> DeliveryAsync(CheckoutRequest request, List<(ProductVariant Variant, int Quantity)> items, decimal goods, StoreSettings store, List<string> problems, CancellationToken cancellationToken)
    {
        if (request.Address?.StateCode is { } state && store.NoDeliveryStates.Contains(state))
        {
            problems.Add($"Sorry, we don't deliver to {IndianStates.Name(state)} yet.");
            return [];
        }

        var pin = request.Address?.Pin?.Trim() ?? "";
        if (pin.Length > 0 && store.NoDeliveryPins.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Any(p => pin.StartsWith(p, StringComparison.Ordinal)))
        {
            problems.Add("Sorry, we don't deliver to this PIN code yet.");
            return [];
        }

        if (store.FreeDeliveryFrom is { } from && goods >= from && (store.DeliveryCharge is not null || store.LiveRatesFrom is not null))
        {
            return [new DeliveryOption("free", "Free delivery", 0, null)];
        }

        if (store.LiveRatesFrom is { Length: > 0 } key && Pin().IsMatch(pin) && couriers.FirstOrDefault(c => c.Key == key && c.Can.HasFlag(ShippingCan.Rates)) is { } courier
            && await db.Warehouses.AsNoTracking().Where(w => w.Active && w.Pin != "").OrderByDescending(w => w.IsDefault).FirstOrDefaultAsync(cancellationToken) is { } warehouse)
        {
            try
            {
                var things = items.Where(i => !i.Variant.IsDigital).ToList();
                var rates = await courier.RatesAsync(new RateQuestion(warehouse.Pin, pin, Math.Max(50, things.Sum(t => t.Variant.WeightGrams * t.Quantity)),
                    Math.Max(10, things.Max(t => t.Variant.LengthCm)), Math.Max(10, things.Max(t => t.Variant.WidthCm)), Math.Max(1, things.Sum(t => t.Variant.HeightCm * t.Quantity)), goods), cancellationToken);
                if (rates.Count == 0)
                {
                    problems.Add("No courier delivers to this PIN code.");
                    return [];
                }

                return [.. rates.OrderBy(r => r.Price).Take(4).Select(r => new DeliveryOption(r.CourierId, r.CourierName, Math.Ceiling(r.Price), r.Days))];
            }
            catch (Exception ex) when (ex is IntegrationException or ShopRuleException)
            {
                // The courier company doesn't answer: the shop's own charge is used, if there is one.
            }
        }

        if (store.DeliveryCharge is { } charge)
        {
            return [new DeliveryOption("standard", "Delivery", charge, null)];
        }

        problems.Add("We can't send parcels yet. Files to download can be ordered.");
        return [];
    }

    private static OrderItem Line(ProductVariant v, int quantity, PricedLine sum, bool gst) => new()
    {
        ProductId = v.ProductId, VariantId = v.Id, BookId = v.Product!.BookId, Name = v.Product.Name, VariantName = v.Name, Sku = v.Sku, Isbn = v.Isbn, CategoryName = v.Product.Category?.Name ?? "",
        ImageUrl = v.Product.Images.OrderBy(i => i.Sort).FirstOrDefault()?.Url, IsDigital = v.IsDigital, DigitalFile = v.DigitalFile, WeightGrams = v.WeightGrams, Quantity = quantity, UnitPrice = v.CurrentPrice, UnitCost = v.CostPrice,
        Discount = sum.Discount, HsnCode = v.Product.TaxCategory?.HsnCode ?? "", TaxRate = gst ? v.Product.TaxCategory?.RatePercent ?? 0 : 0, Taxable = sum.Taxable, Cgst = sum.Cgst, Sgst = sum.Sgst, Igst = sum.Igst, Total = sum.Total,
    };

    private static void Money(Order order, PriceTotals totals) =>
        (order.Subtotal, order.Discount, order.Shipping, order.ShippingTax, order.Tax, order.Total) = (totals.Subtotal, totals.Discount, totals.Shipping, totals.ShippingTax, totals.Tax, totals.Total);

    private static Order Same(Order order, string? userId, string email) =>
        order.Email == email && order.UserId == userId ? order : throw new ShopRuleException("Please reload the page and try again.");

    public static string Email(string? email) =>
        email?.Trim().ToLowerInvariant() is { Length: > 4 and < 200 } mail && MailAddress.TryCreate(mail, out var a) && a.Address == mail && mail[(mail.IndexOf('@') + 1)..].Contains('.')
            ? mail : throw new ShopRuleException("Type a correct email address.", "email");

    /// <summary>Checks an address. An order of files needs only a name and a state (for the tax).</summary>
    public static PostalAddress Address(PostalAddress? a, bool needsDelivery)
    {
        a ??= new PostalAddress();
        string Text(string? value, int most) => ShopDb.Short(value, most);
        var clean = new PostalAddress { Name = Text(a.Name, 100), Phone = Text(a.Phone, 20), Line1 = Text(a.Line1, 200), Line2 = Text(a.Line2, 200), City = Text(a.City, 80), StateCode = Text(a.StateCode, 2), Pin = Text(a.Pin, 6) };
        if (clean.Name.Length < 2) throw new ShopRuleException("Type your name.", "name");
        if (!IndianStates.All.ContainsKey(clean.StateCode)) throw new ShopRuleException("Choose your state.", "stateCode");
        if (needsDelivery)
        {
            var phone = new string([.. clean.Phone.Where(char.IsAsciiDigit)]);
            phone = phone.Length > 10 && phone.StartsWith("91", StringComparison.Ordinal) ? phone[2..] : phone;
            clean.Phone = Mobile().IsMatch(phone) ? phone : throw new ShopRuleException("Type a 10-digit Indian mobile number.", "phone");
            if (clean.Line1.Length < 5) throw new ShopRuleException("Type your house and street.", "line1");
            if (clean.City.Length < 2) throw new ShopRuleException("Type your town or city.", "city");
            if (!Pin().IsMatch(clean.Pin)) throw new ShopRuleException("Type your 6-digit PIN code.", "pin");
        }

        return clean;
    }

    private static string? Gstin(string? text, string state)
    {
        text = text?.Trim().ToUpperInvariant() ?? "";
        return text.Length == 0 ? null : GstinShape().IsMatch(text) && text.StartsWith(state, StringComparison.Ordinal) ? text : throw new ShopRuleException("This GSTIN doesn't fit. It has 15 characters and starts with your state's code.", "gstin");
    }

    [GeneratedRegex(@"^[1-9]\d{5}$")]
    private static partial Regex Pin();

    [GeneratedRegex(@"^[6-9]\d{9}$")]
    private static partial Regex Mobile();

    [GeneratedRegex(@"^\d{2}[A-Z]{5}\d{4}[A-Z][A-Z\d]Z[A-Z\d]$")]
    public static partial Regex GstinShape();
}
