using BookStudio.Web.Components.Layout;
using BookStudio.Web.Components.Shared;

namespace BookStudio.Tests.Web;

public class MainMenuTests
{
    [Theory]
    [InlineData("", "Today")]
    [InlineData("books", "Books")]
    [InlineData("books/0193e0c0-0000-7000-8000-000000000000/review", "Books")]
    [InlineData("ideas/new", "Ideas")]
    [InlineData("settings#ai", "Settings")]
    [InlineData("money?month=2026-12", "Money")]
    [InlineData("calendar/", "Calendar")]
    [InlineData("not-found", "Today")]
    public void Section_follows_the_first_part_of_the_path(string path, string expected) =>
        Assert.Equal(expected, MainMenu.SectionFor(path).Label);

    [Fact]
    public void Every_menu_icon_exists() =>
        Assert.All(MainMenu.Items, item => Assert.True(Icons.Exists(item.Icon), item.Icon));

    [Fact]
    public void Phone_bar_has_four_links_around_the_new_book_button() =>
        Assert.Equal(4, MainMenu.Items.Count(i => i.ShowOnPhone));
}
