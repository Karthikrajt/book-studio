using BookStudio.Core.Books;
using BookStudio.Infrastructure.Settings;

namespace BookStudio.Tests.Stories;

public sealed class StoryRulesTests
{
    [Theory]
    [InlineData(12, 24)]
    [InlineData(16, 24)]
    [InlineData(19, 26)]
    [InlineData(20, 26)]
    [InlineData(24, 30)]
    public void Interior_pages_add_front_and_back_matter_and_are_even_and_at_least_24(int storyPages, int expected) =>
        Assert.Equal(expected, StoryRules.InteriorPages(storyPages));

    [Theory]
    [InlineData(5, 12)]
    [InlineData(16, 16)]
    [InlineData(40, 24)]
    public void Story_pages_stay_between_12_and_24(int asked, int expected) =>
        Assert.Equal(expected, StoryRules.ClampStoryPages(asked));

    [Theory]
    [InlineData("3-5", 25)]
    [InlineData("3-6", 40)]
    [InlineData("6-8", 40)]
    [InlineData("7-9", 60)]
    [InlineData("6-12", 60)]
    [InlineData("8-12", 90)]
    [InlineData("9-12", 90)]
    [InlineData("Adults", 90)]
    [InlineData("", 40)]
    public void Fewer_words_per_page_for_younger_readers(string ages, int max) =>
        Assert.Equal(max, StoryRules.MaxWordsPerPage(ages));

    [Fact]
    public void Word_check_fails_empty_and_too_long_pages()
    {
        Assert.True(StoryRules.CheckWords("Dishu and Ruva fly a red kite.", "3-5").Passed);
        Assert.False(StoryRules.CheckWords("", "3-5").Passed);
        Assert.False(StoryRules.CheckWords(string.Join(' ', Enumerable.Repeat("word", 26)), "3-5").Passed);
    }

    [Fact]
    public void Hero_names_are_read_from_the_brand_description()
    {
        Assert.Equal(["Dishu", "Ruva"], StoryRules.HeroNames(BookDefaults.DefaultHeroes));
        Assert.Empty(StoryRules.HeroNames(""));
        Assert.Equal(["Ruva"], StoryRules.MissingHeroes(["Dishu finds the kite."], ["Dishu", "Ruva"]));
    }

    [Fact]
    public void A_hero_named_only_in_a_picture_description_is_missing_from_the_story()
    {
        Page[] pages = [new() { Number = 1, Text = "Dishu finds the kite.", Subject = "Dishu and Ruva hold a kite." }];
        var check = StoryRules.CheckHeroes(pages, ["Dishu", "Ruva"], "English");
        Assert.False(check.Passed);
        Assert.Contains("Ruva", check.Detail);
        Assert.DoesNotContain("Dishu", check.Detail);

        // Tamil words may write the names in Tamil script, so the English scenes still count there.
        Assert.True(StoryRules.CheckHeroes(pages, ["Dishu", "Ruva"], "Tamil").Passed);
        Assert.False(StoryRules.CheckHeroes(pages, ["Dishu", "Mira"], "Tamil").Passed);
    }

    [Fact]
    public void Words_go_at_the_bottom_unless_top_is_asked()
    {
        Assert.Equal(StoryRules.Top, StoryRules.Placement("top"));
        Assert.Equal(StoryRules.Bottom, StoryRules.Placement("middle"));
        Assert.Equal(StoryRules.Bottom, StoryRules.Placement(null));
    }

    [Fact]
    public void Cover_is_two_square_panels_and_a_premium_colour_spine_with_bleed()
    {
        var (width, height) = StoryRules.CoverSize(24);
        Assert.Equal(0.125 + 8.5 + 24 * 0.002347 + 8.5 + 0.125, width, 6);
        Assert.Equal(8.75, height, 6);
    }

    [Theory]
    [InlineData("3-5", 200, 500)]
    [InlineData("7-9", 500, 1000)]
    [InlineData("6-12", 500, 1000)]
    [InlineData("9-12", 700, 1400)]
    public void Collection_stories_are_longer_for_ages_9_to_12(string ages, int min, int max) =>
        Assert.Equal((min, max), StoryPartRules.WordRange(ages));
}
