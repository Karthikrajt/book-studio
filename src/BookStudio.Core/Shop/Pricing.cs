namespace BookStudio.Core.Shop;

public enum DiscountKind
{
    Percent,
    Fixed,
    FreeShipping,
}

/// <summary>A coupon the customer types, or, when <see cref="Automatic"/>, a promotion that applies by itself.</summary>
public sealed class Coupon
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public bool Automatic { get; set; }
    public DiscountKind Kind { get; set; }

    /// <summary>Percent or rupees, by <see cref="Kind"/>.</summary>
    public decimal Value { get; set; }
    public decimal MinimumCart { get; set; }
    public decimal? MaximumDiscount { get; set; }
    public DateTimeOffset? StartsAt { get; set; }
    public DateTimeOffset? EndsAt { get; set; }
    public int? UsageLimit { get; set; }
    public int? PerCustomerLimit { get; set; }
    public bool FirstOrderOnly { get; set; }

    /// <summary>Only for this customer's email address.</summary>
    public string? CustomerEmail { get; set; }

    /// <summary>Only for these products or categories. Both empty means everything.</summary>
    public List<Guid> ProductIds { get; set; } = [];
    public List<Guid> CategoryIds { get; set; } = [];
    public bool Active { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public bool Covers(Guid productId, Guid categoryId) =>
        (ProductIds.Count == 0 && CategoryIds.Count == 0) || ProductIds.Contains(productId) || CategoryIds.Contains(categoryId);

    /// <summary>Why this coupon can't be used now, in words for the customer, or null.</summary>
    public string? Problem(decimal coveredSubtotal, decimal cartSubtotal, int uses, int usesByCustomer, int earlierOrders, string? email, DateTimeOffset now) =>
        !Active || now < StartsAt ? "This code can't be used."
        : now > EndsAt ? "This code has ended."
        : CustomerEmail is { Length: > 0 } && !string.Equals(CustomerEmail, email, StringComparison.OrdinalIgnoreCase) ? "This code is for another customer."
        : uses >= UsageLimit ? "This code has been used up."
        : usesByCustomer >= PerCustomerLimit ? "You have already used this code."
        : FirstOrderOnly && earlierOrders > 0 ? "This code is only for a first order."
        : cartSubtotal < MinimumCart ? $"This code needs a cart of ₹{MinimumCart:0.##} or more."
        : Kind != DiscountKind.FreeShipping && coveredSubtotal <= 0 ? "This code doesn't cover anything in your cart."
        : null;
}

/// <summary>A coupon used on an order. It counts while the order isn't cancelled.</summary>
public sealed class CouponUse
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CouponId { get; set; }
    public Guid OrderId { get; set; }
    public string Email { get; set; } = "";
    public bool Cancelled { get; set; }
    public DateTimeOffset At { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>One thing to price. <see cref="UnitPrice"/> has the tax inside.</summary>
public sealed record PriceLine(Guid ProductId, Guid CategoryId, decimal UnitPrice, int Quantity, decimal TaxRate);

public sealed record PricedLine(decimal Discount, decimal Total, decimal Taxable, decimal Cgst, decimal Sgst, decimal Igst);

public sealed record PriceTotals(IReadOnlyList<PricedLine> Lines, decimal Subtotal, decimal Discount, decimal Shipping, decimal ShippingTax, decimal Tax, decimal Total);

/// <summary>All sums of an order. Prices include GST, so the tax is taken out of them, never added on top. The server is
/// the only place that uses this for real orders.</summary>
public static class PriceCalculator
{
    /// <param name="lines">What is bought.</param>
    /// <param name="coupon">A coupon that was already checked, or null.</param>
    /// <param name="shipping">The delivery charge, with tax inside.</param>
    /// <param name="shippingTaxRate">The GST rate of the delivery charge, in percent.</param>
    /// <param name="gstRegistered">Without a GST registration no tax is shown or collected.</param>
    /// <param name="sameState">The buyer is in the seller's state: CGST + SGST instead of IGST.</param>
    public static PriceTotals Calculate(IReadOnlyList<PriceLine> lines, Coupon? coupon, decimal shipping, decimal shippingTaxRate, bool gstRegistered, bool sameState)
    {
        var gross = lines.Select(l => Round(l.UnitPrice * l.Quantity)).ToArray();
        var discounts = Discounts(lines, gross, coupon);
        var priced = new List<PricedLine>(lines.Count);
        for (var i = 0; i < lines.Count; i++)
        {
            var total = gross[i] - discounts[i];
            var (taxable, tax) = TaxInside(total, gstRegistered ? lines[i].TaxRate : 0);
            var cgst = sameState ? Round(tax / 2) : 0;
            priced.Add(new PricedLine(discounts[i], total, taxable, cgst, sameState ? tax - cgst : 0, sameState ? 0 : tax));
        }

        var charge = coupon?.Kind == DiscountKind.FreeShipping ? 0 : Round(shipping);
        var shippingTax = TaxInside(charge, gstRegistered ? shippingTaxRate : 0).Tax;
        return new PriceTotals(
            priced, gross.Sum(), discounts.Sum(), charge, shippingTax,
            priced.Sum(l => l.Cgst + l.Sgst + l.Igst) + shippingTax,
            priced.Sum(l => l.Total) + charge);
    }

    /// <summary>Splits an amount that has the tax inside.</summary>
    public static (decimal Taxable, decimal Tax) TaxInside(decimal amount, decimal ratePercent)
    {
        var taxable = Round(amount * 100 / (100 + ratePercent));
        return (taxable, amount - taxable);
    }

    public static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);

    private static decimal[] Discounts(IReadOnlyList<PriceLine> lines, decimal[] gross, Coupon? coupon)
    {
        var result = new decimal[lines.Count];
        if (coupon is null || coupon.Kind == DiscountKind.FreeShipping)
        {
            return result;
        }

        var covered = Enumerable.Range(0, lines.Count).Where(i => coupon.Covers(lines[i].ProductId, lines[i].CategoryId)).ToList();
        var sum = covered.Sum(i => gross[i]);
        if (sum <= 0)
        {
            return result;
        }

        var all = coupon.Kind == DiscountKind.Percent ? Round(sum * Math.Clamp(coupon.Value, 0, 100) / 100) : coupon.Value;
        all = Math.Clamp(Math.Min(all, coupon.MaximumDiscount ?? all), 0, sum);

        // Shared out by price; the last line takes what rounding left over, so the lines always add up.
        var left = all;
        foreach (var i in covered)
        {
            var part = i == covered[^1] ? left : Math.Min(left, Round(all * gross[i] / sum));
            result[i] = Math.Min(part, gross[i]);
            left -= result[i];
        }

        for (var k = 0; left > 0 && k < covered.Count; k++)
        {
            var more = Math.Min(left, gross[covered[k]] - result[covered[k]]);
            result[covered[k]] += more;
            left -= more;
        }

        return result;
    }
}

/// <summary>Indian states and union territories with their GST codes.</summary>
public static class IndianStates
{
    public static readonly IReadOnlyDictionary<string, string> All = new SortedDictionary<string, string>(StringComparer.Ordinal)
    {
        ["01"] = "Jammu and Kashmir", ["02"] = "Himachal Pradesh", ["03"] = "Punjab", ["04"] = "Chandigarh", ["05"] = "Uttarakhand",
        ["06"] = "Haryana", ["07"] = "Delhi", ["08"] = "Rajasthan", ["09"] = "Uttar Pradesh", ["10"] = "Bihar", ["11"] = "Sikkim",
        ["12"] = "Arunachal Pradesh", ["13"] = "Nagaland", ["14"] = "Manipur", ["15"] = "Mizoram", ["16"] = "Tripura", ["17"] = "Meghalaya",
        ["18"] = "Assam", ["19"] = "West Bengal", ["20"] = "Jharkhand", ["21"] = "Odisha", ["22"] = "Chhattisgarh", ["23"] = "Madhya Pradesh",
        ["24"] = "Gujarat", ["26"] = "Dadra and Nagar Haveli and Daman and Diu", ["27"] = "Maharashtra", ["29"] = "Karnataka", ["30"] = "Goa",
        ["31"] = "Lakshadweep", ["32"] = "Kerala", ["33"] = "Tamil Nadu", ["34"] = "Puducherry", ["35"] = "Andaman and Nicobar Islands",
        ["36"] = "Telangana", ["37"] = "Andhra Pradesh", ["38"] = "Ladakh",
    };

    public static string Name(string code) => All.TryGetValue(code, out var name) ? name : code;
}
