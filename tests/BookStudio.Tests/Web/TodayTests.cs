using BookStudio.Core.Books;
using BookStudio.Web.Components.Shared;

namespace BookStudio.Tests.Web;

/// <summary>What Today says about a book that waits for the owner (specs/061-today-page).</summary>
public class TodayTests
{
    private static readonly BookStatus[] Path =
    [
        BookStatus.IdeaApproved, BookStatus.Generating, BookStatus.DraftReady, BookStatus.DraftApproved, BookStatus.ListingReady,
        BookStatus.ListingApproved, BookStatus.Queued, BookStatus.Publishing, BookStatus.InStoreReview, BookStatus.Live,
    ];

    private static Book At(BookStatus status, bool planned = true)
    {
        var book = new Book { Title = "Kites" };
        foreach (var next in status == BookStatus.Rejected ? [status] : Path.Take(Array.IndexOf(Path, status) + 1))
        {
            book.MoveTo(next);
        }

        if (planned)
        {
            book.Versions.Add(new BookVersion { Number = 1 });
        }

        return book;
    }

    [Theory]
    [InlineData(BookStatus.Idea, "Decision 1 of 3", "Check the plan", "/idea")]
    [InlineData(BookStatus.DraftReady, "Decision 2 of 3", "Check the pages", "/review")]
    [InlineData(BookStatus.ListingReady, "Decision 3 of 3", "Check the listing", "/listing")]
    public void A_waiting_book_says_which_decision_and_leads_to_it(BookStatus status, string step, string action, string end)
    {
        var book = At(status);

        Assert.True(Ui.CanDecide(book));
        Assert.Equal((step, action), Ui.Decision(book));
        Assert.EndsWith(end, Ui.NextLink(book));
    }

    [Fact]
    public void An_idea_without_its_page_list_can_not_be_decided_yet()
    {
        var book = At(BookStatus.Idea, planned: false);

        Assert.False(Ui.CanDecide(book));
        Assert.Equal(("Preparing the page list…", "Open"), Ui.Decision(book));
    }

    [Theory]
    [InlineData(BookStatus.Generating)]
    [InlineData(BookStatus.Queued)]
    [InlineData(BookStatus.Live)]
    [InlineData(BookStatus.Rejected)]
    public void Other_books_need_no_decision(BookStatus status) => Assert.False(Ui.CanDecide(At(status)));
}
