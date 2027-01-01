using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Planning;
using BookStudio.Web.Components.Shared;

namespace BookStudio.Tests.Web;

/// <summary>The numbers at the top of the approval pages (specs/062-approval-pages).</summary>
public class KeyFactTests
{
    private static ProductProfit Product(Store store, BookFormat format, decimal? keepInr) =>
        new(store, format, 6.99m, keepInr is { } keep ? new SaleProfit(6.99m, 2m, 1m, keep) : null);

    [Theory]
    [InlineData(118, false)]
    [InlineData(150, false)]
    [InlineData(151, true)]
    public void The_cost_stands_beside_the_limit_and_warns_only_above_it(int estimate, bool warn)
    {
        var fact = KeyFact.Cost(estimate, 150);

        Assert.Equal(new KeyFact($"₹{estimate}", "AI cost, of ₹150 allowed", warn), fact);
    }

    [Fact]
    public void The_paperback_goes_before_other_products()
    {
        var fact = KeyFact.Keep([Product(Store.Etsy, BookFormat.PrintablePdf, 196), Product(Store.Kdp, BookFormat.Paperback, 159)]);

        Assert.Equal(new KeyFact("₹159", "you keep per paperback"), fact);
    }

    [Fact]
    public void Another_product_is_named_when_the_paperback_is_not_known()
    {
        var fact = KeyFact.Keep([Product(Store.Kdp, BookFormat.Paperback, null), Product(Store.Etsy, BookFormat.PrintablePdf, 196)]);

        Assert.Equal(new KeyFact("₹196", "you keep per printable PDF"), fact);
    }

    [Fact]
    public void A_loss_is_a_warning() =>
        Assert.Equal(new KeyFact("-₹120", "you lose per paperback", true), KeyFact.Keep([Product(Store.Kdp, BookFormat.Paperback, -120)]));

    [Fact]
    public void An_unknown_earning_is_never_guessed()
    {
        Assert.Equal("?", KeyFact.Keep([]).Number);
        Assert.Equal("?", KeyFact.Keep([Product(Store.Kdp, BookFormat.Paperback, null)]).Number);
    }
}
