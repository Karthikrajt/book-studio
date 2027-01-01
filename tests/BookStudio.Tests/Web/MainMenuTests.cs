using BookStudio.Core.Books;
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

    [Theory]
    [InlineData("ideas", true)]
    [InlineData("ideas/daily?from=today", true)]
    [InlineData("ideas/new", false)]
    [InlineData("ideas/characters/cinderella", false)]
    [InlineData("ideas/things", true)]
    [InlineData("ideas/things/ITEM-0001", false)]
    [InlineData("ideas/stories", true)]
    [InlineData("ideas/stories/STORY-001", false)]
    [InlineData("books", true)]
    [InlineData("books/kids", true)]
    [InlineData("books/5f3c", false)]
    [InlineData("calendar", false)]
    public void Neighbour_buttons_show_only_on_the_pages_they_lead_to(string path, bool expected) =>
        Assert.Equal(expected, MainMenu.IsPageOf(MainMenu.SectionFor(path), path));

    [Fact]
    public void Neighbour_buttons_stay_in_their_own_part() =>
        Assert.All(MainMenu.Items, item => Assert.All(item.Pages, page => Assert.Equal(item, MainMenu.SectionFor(page.Href))));
}

public class PictureStateTests
{
    private static Book Generating(int pages, int drawn)
    {
        var book = new Book();
        book.MoveTo(BookStatus.IdeaApproved);
        book.MoveTo(BookStatus.Generating);
        book.Versions.Add(new BookVersion
        {
            Number = 1,
            Pages = Enumerable.Range(1, pages).Select(n => new Page { Number = n, ImageAssetId = n <= drawn ? Guid.NewGuid() : null }).ToList(),
        });
        return book;
    }

    [Fact]
    public void Only_the_next_page_shows_as_drawing()
    {
        var book = Generating(5, 2);
        var states = book.CurrentVersion!.Pages.Select(p => PictureStates.Of(book, p)).ToList();
        Assert.Equal([PictureState.Ready, PictureState.Ready, PictureState.Drawing, PictureState.Queued, PictureState.Queued], states);
    }

    [Fact]
    public void A_stopped_book_draws_nothing()
    {
        var book = Generating(3, 1);
        book.StatusNote = "Stopped: no key";
        Assert.All(book.CurrentVersion!.Pages.Skip(1), p => Assert.Equal(PictureState.Queued, PictureStates.Of(book, p)));
    }

    [Fact]
    public void Redraws_go_one_at_a_time()
    {
        var book = Generating(4, 4);
        book.CurrentVersion!.Pages[1].RedoRequested = true;
        book.CurrentVersion.Pages[3].RedoRequested = true;
        var states = book.CurrentVersion.Pages.Select(p => PictureStates.Of(book, p)).ToList();
        Assert.Equal([PictureState.Ready, PictureState.Redrawing, PictureState.Ready, PictureState.RedrawQueued], states);
    }
}
