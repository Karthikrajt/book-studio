using BookStudio.Core.Shop;
using BookStudio.Infrastructure.Shop;

namespace BookStudio.Tests.Shop;

/// <summary>The shop's rules that need no database.</summary>
public sealed class ShopRulesTests
{
    private static PriceLine Line(decimal price, int quantity = 1, decimal tax = 0) => new(Guid.NewGuid(), Guid.NewGuid(), price, quantity, tax);

    [Fact]
    public void Tax_is_taken_out_of_the_price_and_never_added()
    {
        var home = PriceCalculator.Calculate([Line(118, 1, 18)], null, 59, 18, gstRegistered: true, sameState: true);
        Assert.Equal((177m, 27m), (home.Total, home.Tax));
        Assert.Equal((100m, 9m, 9m, 0m), (home.Lines[0].Taxable, home.Lines[0].Cgst, home.Lines[0].Sgst, home.Lines[0].Igst));

        var away = PriceCalculator.Calculate([Line(118, 1, 18)], null, 0, 18, gstRegistered: true, sameState: false);
        Assert.Equal((0m, 0m, 18m), (away.Lines[0].Cgst, away.Lines[0].Sgst, away.Lines[0].Igst));
    }

    [Fact]
    public void A_business_without_gst_shows_no_tax()
    {
        var sum = PriceCalculator.Calculate([Line(118, 1, 18)], null, 59, 18, gstRegistered: false, sameState: true);
        Assert.Equal((177m, 0m, 0m), (sum.Total, sum.Tax, sum.ShippingTax));
    }

    [Theory]
    [InlineData(10)]
    [InlineData(33.33)]
    [InlineData(99)]
    public void A_discount_shared_over_lines_always_adds_up(decimal percent)
    {
        var lines = new[] { Line(33.33m, 3, 5), Line(0.05m, 1, 12), Line(149.99m, 2, 18) };
        var sum = PriceCalculator.Calculate(lines, new Coupon { Kind = DiscountKind.Percent, Value = percent }, 40, 18, true, true);
        Assert.Equal(sum.Discount, sum.Lines.Sum(l => l.Discount));
        Assert.Equal(sum.Subtotal - sum.Discount + 40, sum.Total);
        Assert.All(sum.Lines, l => Assert.True(l.Total >= 0 && l.Taxable + l.Cgst + l.Sgst + l.Igst == l.Total));
    }

    [Fact]
    public void A_fixed_coupon_never_makes_the_price_negative_and_keeps_to_its_products()
    {
        var (a, b) = (Line(100), Line(50));
        var sum = PriceCalculator.Calculate([a, b], new Coupon { Kind = DiscountKind.Fixed, Value = 500, ProductIds = [b.ProductId] }, 0, 0, false, true);
        Assert.Equal((0m, 50m, 100m), (sum.Lines[0].Discount, sum.Lines[1].Discount, sum.Total));
        Assert.Equal(20, PriceCalculator.Calculate([a], new Coupon { Kind = DiscountKind.Percent, Value = 50, MaximumDiscount = 20 }, 0, 0, false, true).Discount);
        Assert.Equal(0, PriceCalculator.Calculate([a], new Coupon { Kind = DiscountKind.FreeShipping }, 80, 0, false, true).Shipping);
    }

    [Fact]
    public void A_coupon_says_why_it_cannot_be_used()
    {
        var now = DateTimeOffset.UtcNow;
        string? Problem(Coupon c, decimal cart = 500, int uses = 0, int mine = 0, int earlier = 0) => c.Problem(cart, cart, uses, mine, earlier, "a@b.test", now);
        Assert.Null(Problem(new Coupon()));
        Assert.NotNull(Problem(new Coupon { Active = false }));
        Assert.NotNull(Problem(new Coupon { EndsAt = now.AddMinutes(-1) }));
        Assert.NotNull(Problem(new Coupon { StartsAt = now.AddMinutes(1) }));
        Assert.NotNull(Problem(new Coupon { MinimumCart = 501 }));
        Assert.NotNull(Problem(new Coupon { UsageLimit = 1 }, uses: 1));
        Assert.NotNull(Problem(new Coupon { PerCustomerLimit = 1 }, mine: 1));
        Assert.NotNull(Problem(new Coupon { FirstOrderOnly = true }, earlier: 1));
        Assert.NotNull(Problem(new Coupon { CustomerEmail = "other@b.test" }));
    }

    [Theory]
    [InlineData(OrderStatus.PendingPayment, OrderStatus.Shipped, false)]
    [InlineData(OrderStatus.PendingPayment, OrderStatus.Confirmed, true)]
    [InlineData(OrderStatus.Shipped, OrderStatus.Cancelled, false)]
    [InlineData(OrderStatus.Delivered, OrderStatus.ReturnRequested, true)]
    [InlineData(OrderStatus.Refunded, OrderStatus.Confirmed, false)]
    [InlineData(OrderStatus.Confirmed, OrderStatus.PendingPayment, false)]
    public void Orders_only_move_along_the_allowed_ways(OrderStatus from, OrderStatus to, bool may) => Assert.Equal(may, OrderStatusRules.CanMove(from, to));

    [Fact]
    public void A_parcel_order_cannot_jump_to_delivered()
    {
        var order = new Order { Items = [new OrderItem()] };
        order.MoveTo(OrderStatus.Confirmed, "x", null, DateTimeOffset.UtcNow);
        Assert.Throws<ShopRuleException>(() => order.MoveTo(OrderStatus.Delivered, "x", null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Late_courier_news_never_takes_a_parcel_back()
    {
        Assert.False(ShipmentRules.Accepts(ShipmentStatus.Delivered, ShipmentStatus.InTransit));
        Assert.False(ShipmentRules.Accepts(ShipmentStatus.InTransit, ShipmentStatus.PickupScheduled));
        Assert.True(ShipmentRules.Accepts(ShipmentStatus.DeliveryFailed, ShipmentStatus.OutForDelivery));
        Assert.True(ShipmentRules.Accepts(ShipmentStatus.AwbGenerated, ShipmentStatus.Delivered));
    }

    [Theory]
    [InlineData("2026-03-31T18:00:00Z", "25-26")]
    [InlineData("2026-03-31T18:31:00Z", "26-27")]
    public void The_financial_year_starts_on_1_April_in_India(string at, string year) => Assert.Equal(year, Invoice.FinancialYear(DateTimeOffset.Parse(at, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void A_product_needs_everything_a_customer_must_know_before_it_is_sold()
    {
        var product = new Product { Name = "Book", Description = "x", BookId = Guid.NewGuid(), Images = [new()], Variants = [new() { Price = 10, IsDigital = true }] };
        Assert.Equal(["The file of the digital version", "A tax category", "The AI disclosure of the book"], product.Missing(gstRegistered: true));
    }

    [Fact]
    public void Only_the_super_admin_role_manages_the_team_and_the_keys()
    {
        foreach (var (role, permissions) in Permissions.StartingRoles.Where(r => r.Key != Permissions.SuperAdmin))
        {
            Assert.False(permissions.Contains(Permissions.Users) || permissions.Contains(Permissions.Integrations), role);
        }
    }

    [Fact]
    public void A_csv_cell_cannot_become_a_formula()
    {
        var csv = System.Text.Encoding.UTF8.GetString(ShopReports.Csv(new ReportTable("x", "x", ["Name", "Sum"], [["=HYPERLINK(\"bad\")", -5m]])));
        Assert.Contains("\"'=HYPERLINK(\"\"bad\"\")\",-5", csv);
    }

    [Theory]
    [InlineData("DELIVERED", false, ShipmentStatus.Delivered)]
    [InlineData("Delivered", true, ShipmentStatus.Returned)]
    [InlineData("OUT_FOR_DELIVERY", false, ShipmentStatus.OutForDelivery)]
    [InlineData("RTO Initiated", false, ShipmentStatus.RtoInitiated)]
    [InlineData("RTO Delivered", false, ShipmentStatus.RtoDelivered)]
    [InlineData("Something new", false, null)]
    public void Shiprocket_words_become_our_statuses(string words, bool isReturn, ShipmentStatus? expected) => Assert.Equal(expected, ShiprocketProvider.Status(words, isReturn));

    [Theory]
    [InlineData("In Transit", "UD", ShipmentStatus.InTransit)]
    [InlineData("In Transit", "RT", ShipmentStatus.RtoInitiated)]
    [InlineData("RTO", "DL", ShipmentStatus.RtoDelivered)]
    [InlineData("Dispatched", "UD", ShipmentStatus.OutForDelivery)]
    [InlineData("Delivered", "DL", ShipmentStatus.Delivered)]
    public void Delhivery_words_become_our_statuses(string words, string type, ShipmentStatus expected) => Assert.Equal(expected, DelhiveryProvider.Status(words, type, isReturn: false));

    [Fact]
    public void Email_words_from_customers_are_never_html()
    {
        Assert.Contains("&lt;script&gt;", Mailer.Preview("test", "Hello <script>"));
    }
}
