using BookStudio.Core.Books;
using BookStudio.Core.Planning;

namespace BookStudio.Tests.Planning;

/// <summary>Which topics are worth a book, decided without AI.</summary>
public sealed class TrendRulesTests
{
    private static readonly TrendOptions Limits = new();
    private static readonly DateOnly MustLast = new(2027, 2, 5);

    private static TrendTopic Topic(string topic = "total solar eclipse", DateOnly? until = null, params string[] urls) => new()
    {
        Topic = topic,
        Until = until,
        Pages = [.. (urls.Length == 0 ? ["https://a.com/1", "https://b.org/2"] : urls).Select(u => new TrendPage("", u, ""))],
    };

    [Fact]
    public void A_good_topic_passes() => Assert.Null(TrendRules.Refuse(Topic(until: MustLast), MustLast, ["ocean animals"], 100, Limits));

    [Fact]
    public void Two_pages_of_one_website_are_not_enough() =>
        Assert.Contains("1 of the 2", TrendRules.Refuse(Topic(urls: ["https://news.a.com/1", "https://www.a.com/2"]), MustLast, [], 200, Limits));

    [Fact]
    public void A_topic_that_ends_too_early_is_refused() =>
        Assert.Contains("too soon", TrendRules.Refuse(Topic(until: MustLast.AddDays(-1)), MustLast, [], 200, Limits));

    [Fact]
    public void A_book_must_earn_enough_and_the_sum_must_be_known()
    {
        Assert.Contains("less than ₹100", TrendRules.Refuse(Topic(), MustLast, [], 99, Limits));
        Assert.Contains("not known", TrendRules.Refuse(Topic(), MustLast, [], null, Limits));
    }

    [Theory]
    [InlineData("total solar eclipse of August 2027", "solar eclipse", true)]
    [InlineData("garden butterflies", "Butterflies in the garden", true)]
    [InlineData("space", "space camp crafts", false)]
    [InlineData("baby pandas", "baby penguins", false)]
    public void The_same_topic_in_other_words_is_a_repeat(string a, string b, bool same)
    {
        Assert.Equal(same, TrendRules.SameTopic(a, b));
        Assert.Equal(same, TrendRules.Refuse(Topic(b), MustLast, [a], 200, Limits) is not null);
    }

    [Theory]
    [InlineData("https://news.bbc.co.uk/x", "bbc.co.uk")]
    [InlineData("https://www.nasa.gov/x", "nasa.gov")]
    [InlineData("https://edition.cnn.com", "cnn.com")]
    [InlineData("javascript:alert(1)", null)]
    public void A_website_is_named_without_its_sub_domains(string url, string? site) => Assert.Equal(site, TrendRules.Website(url));

    [Fact]
    public void The_topic_must_outlast_the_slot_the_review_and_four_weeks_of_sale() =>
        Assert.Equal(new DateOnly(2027, 2, 5), TrendRules.MustLastUntil(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero), Limits));

    [Fact]
    public void The_day_is_the_day_in_india() =>
        Assert.Equal(new DateOnly(2026, 12, 26), TrendRules.DayInIndia(new DateTimeOffset(2026, 12, 25, 18, 30, 0, TimeSpan.Zero)));

    [Fact]
    public void Sizes_stay_inside_the_limits() => Assert.Equal((22, 16), (Limits.PagesFor(BookType.Colouring), Limits.PagesFor(BookType.PictureStory)));

    [Theory]
    [InlineData("World Cup colouring")]
    [InlineData("Olympics for kids")]
    public void Protected_events_are_not_topics(string text) => Assert.NotEmpty(new ContentSafety().Check(text));
}
