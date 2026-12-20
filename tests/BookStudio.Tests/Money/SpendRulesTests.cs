using BookStudio.Core.Books;
using BookStudio.Core.Money;

namespace BookStudio.Tests.Money;

public sealed class SpendRulesTests
{
    private static readonly SpendLimits Limits = new(MonthlyInr: 9500, ColouringBookInr: 150, StoryBookInr: 300);

    [Fact]
    public void Allows_a_call_inside_both_limits() =>
        Assert.Equal(SpendVerdict.Allowed, SpendRules.Check(Limits, 1000, 50, BookType.Colouring, false, 5));

    [Fact]
    public void Stops_at_the_monthly_limit_even_for_an_approved_book() =>
        Assert.Equal(SpendVerdict.MonthlyLimitReached, SpendRules.Check(Limits, 9498, 0, BookType.Colouring, true, 5));

    [Fact]
    public void Book_waits_when_its_own_limit_would_be_passed() =>
        Assert.Equal(SpendVerdict.BookLimitReached, SpendRules.Check(Limits, 0, 148, BookType.Colouring, false, 5));

    [Fact]
    public void Story_books_have_a_higher_limit() =>
        Assert.Equal(SpendVerdict.Allowed, SpendRules.Check(Limits, 0, 148, BookType.PictureStory, false, 5));

    [Fact]
    public void Owner_ok_lets_a_book_pass_its_own_limit() =>
        Assert.Equal(SpendVerdict.Allowed, SpendRules.Check(Limits, 0, 148, BookType.Colouring, true, 5));

    [Fact]
    public void Calls_not_tied_to_a_book_only_check_the_month() =>
        Assert.Equal(SpendVerdict.Allowed, SpendRules.Check(Limits, 0, 0, null, false, 5));

    [Fact]
    public void Month_starts_on_the_first_at_midnight_utc() =>
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
            SpendRules.MonthStart(new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.FromHours(5.5))));
}
