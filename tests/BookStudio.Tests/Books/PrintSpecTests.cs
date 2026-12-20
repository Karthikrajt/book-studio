using BookStudio.Core.Books;

namespace BookStudio.Tests.Books;

public sealed class PrintSpecTests
{
    [Theory]
    [InlineData(5, 24)]   // at least KDP's minimum
    [InlineData(30, 66)]  // 4 + 60 + 1 = 65, rounded up to even
    [InlineData(50, 106)]
    public void Interior_page_count_is_even_and_at_least_24(int drawings, int expected) =>
        Assert.Equal(expected, PrintSpec.InteriorPages(drawings));

    [Theory]
    [InlineData(10, 24)]  // 3 + 10 + 1 = 14, raised to KDP's minimum
    [InlineData(30, 34)]  // 3 + 30 + 1
    [InlineData(51, 56)]  // 3 + 51 + 1 = 55, rounded up to even
    public void Without_blank_backs_each_drawing_takes_one_page(int drawings, int expected) =>
        Assert.Equal(expected, PrintSpec.InteriorPages(drawings, blankBacks: false));

    [Fact]
    public void Cover_is_back_plus_spine_plus_front_with_bleed()
    {
        var (width, height) = PrintSpec.CoverSize(100);
        Assert.Equal(0.125 + 8.5 + 100 * 0.002252 + 8.5 + 0.125, width, 6);
        Assert.Equal(11.25, height, 6);
    }
}
