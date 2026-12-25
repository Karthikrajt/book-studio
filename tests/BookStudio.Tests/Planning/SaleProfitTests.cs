using BookStudio.Core.Books;
using BookStudio.Core.Planning;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Planning;
using Microsoft.Extensions.Configuration;

namespace BookStudio.Tests.Planning;

/// <summary>The sums for one copy, with the fees the app really ships with (bookstudio.json).</summary>
public sealed class SaleProfitTests
{
    private static readonly IConfiguration Shipped = new ConfigurationBuilder()
        .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "bookstudio.json")).Build();

    private static StoreRule Rule(Store store)
    {
        var options = new StoreRulesOptions();
        Shipped.GetSection("Stores").Bind(options.Rules);
        return options.For(store);
    }

    [Theory]
    [InlineData(6.99, 66, false, 0.66)]   // 50% below $9.99, less $2.84 printing
    [InlineData(9.98, 66, false, 2.15)]
    [InlineData(9.99, 66, false, 3.15)]   // 60% from $9.99
    [InlineData(9.99, 110, false, 3.15)]  // the same printing cost up to 110 pages
    [InlineData(9.99, 150, false, 2.44)]
    [InlineData(9.99, 24, true, 1.79)]    // premium colour
    [InlineData(9.99, 50, true, 0.99)]
    public void A_kdp_paperback_keeps_the_royalty_less_printing(double price, int pages, bool colour, double keep) =>
        Assert.Equal((decimal)keep, SaleProfit.For(Rule(Store.Kdp), BookFormat.Paperback, (decimal)price, pages, colour, 90)!.KeepUsd);

    /// <summary>KDP's standard colour, used from 72 pages: 60% of $12.99 less $1.00 + 72 × $0.0402.</summary>
    [Theory]
    [InlineData(12.99, 351)]
    [InlineData(9.99, 189)]
    public void A_long_colour_book_uses_the_cheaper_colour_printing(double price, int rupees) =>
        Assert.Equal(rupees, Math.Round(SaleProfit.For(Rule(Store.Kdp), BookFormat.Paperback, (decimal)price, 72, true, 90, standardColour: true)!.KeepInr));

    [Theory]
    [InlineData(3.00, 196)]
    [InlineData(4.99, 354)]
    public void An_etsy_download_keeps_the_price_less_fees(double price, int rupees) =>
        Assert.Equal(rupees, Math.Round(SaleProfit.For(Rule(Store.Etsy), BookFormat.PrintablePdf, (decimal)price, null, false, 90)!.KeepInr));

    [Theory]
    [InlineData(3.00, 1.81)]
    [InlineData(5.00, 3.56)]
    public void A_gumroad_download_keeps_the_price_less_fees_and_card_costs(double price, double keep) =>
        Assert.Equal((decimal)keep, SaleProfit.For(Rule(Store.Gumroad), BookFormat.PrintablePdf, (decimal)price, null, false, 90)!.KeepUsd, 2);

    [Fact]
    public void Unknown_page_counts_and_formats_have_no_figure()
    {
        Assert.Null(SaleProfit.For(Rule(Store.Kdp), BookFormat.Paperback, 9.99m, null, true, 90));
        Assert.Null(SaleProfit.For(Rule(Store.Kdp), BookFormat.Paperback, 9.99m, 12, true, 90));
        Assert.Null(SaleProfit.For(Rule(Store.Kdp), BookFormat.Ebook, 2.99m, 24, true, 90));
        Assert.Null(SaleProfit.For(Rule(Store.GooglePlay), BookFormat.PrintablePdf, 4.99m, null, false, 90));
    }

    [Fact]
    public void Copies_to_pay_back_are_rounded_up_and_a_loss_has_none()
    {
        var profit = SaleProfit.For(Rule(Store.Kdp), BookFormat.Paperback, 6.99m, 66, false, 90)!;
        Assert.Equal(3, profit.CopiesToPayBack(150));
        Assert.Equal(0, profit.CopiesToPayBack(0));

        var loss = SaleProfit.For(Rule(Store.Kdp), BookFormat.Paperback, 4.99m, 66, false, 90)!;
        Assert.True(loss.KeepInr < 0);
        Assert.Null(loss.CopiesToPayBack(150));
    }

    [Fact]
    public void Planned_pages_follow_the_kind_of_book()
    {
        Assert.Equal(66, ProfitCalculator.PlannedPages(BookType.Colouring, 30, blankBacks: true));
        Assert.Equal(24, ProfitCalculator.PlannedPages(BookType.PictureStory, 16, blankBacks: true));
        Assert.Null(ProfitCalculator.PlannedPages(BookType.StoryCollection, 10, blankBacks: true));
    }

    [Fact]
    public void The_shipped_calendar_is_read_and_offers_only_festivals_the_right_time_ahead()
    {
        var options = Shipped.GetSection("Planner").Get<PlannerOptions>()!;
        Assert.Contains(BookType.PictureStory, options.Types);
        Assert.Equal(["Holi", "Easter"], IncomeRules.Upcoming(options, new DateOnly(2026, 12, 25)).Select(o => o.Name));
        Assert.Contains(IncomeRules.Upcoming(options, new DateOnly(2027, 10, 1)), o => o.Name == "Christmas");
        Assert.Contains(IncomeRules.Upcoming(options, new DateOnly(2027, 11, 20)), o => o == ("Pongal", new DateOnly(2028, 1, 15)));
        Assert.Equal(2028, IncomeRules.DatesMissingFrom(options));
    }

    [Theory]
    [InlineData(5, 10, BookAdvice.MakeAnother)]
    [InlineData(4, 200, BookAdvice.Wait)]
    [InlineData(0, 89, BookAdvice.Wait)]
    [InlineData(0, 90, BookAdvice.Rework)]
    public void Advice_follows_sales(int units, int days, BookAdvice advice) =>
        Assert.Equal(advice, IncomeRules.Advise(units, days, new PlannerOptions()));
}
