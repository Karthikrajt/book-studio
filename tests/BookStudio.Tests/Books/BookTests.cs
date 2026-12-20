using BookStudio.Core.Books;

namespace BookStudio.Tests.Books;

public sealed class BookTests
{
    private static Book BookAt(params BookStatus[] path)
    {
        var book = new Book();
        foreach (var status in path)
        {
            book.MoveTo(status);
        }

        return book;
    }

    private static void Approve(Book book, int gate) =>
        book.Approvals.Add(new Approval { Gate = gate, Decision = ApprovalDecision.Approved });

    private static readonly BookStatus[] ToListingApproved =
    [
        BookStatus.IdeaApproved, BookStatus.Generating, BookStatus.DraftReady, BookStatus.DraftApproved,
        BookStatus.ListingReady, BookStatus.ListingApproved,
    ];

    [Fact]
    public void New_book_starts_as_an_idea() => Assert.Equal(BookStatus.Idea, new Book().Status);

    [Fact]
    public void Book_cannot_skip_a_status()
    {
        var book = new Book();
        Assert.Throws<InvalidOperationException>(() => book.MoveTo(BookStatus.Generating));
        Assert.Equal(BookStatus.Idea, book.Status);
    }

    [Fact]
    public void Book_cannot_be_queued_without_all_three_approvals()
    {
        var book = BookAt(ToListingApproved);
        Approve(book, 1);
        Approve(book, 2);

        Assert.Throws<InvalidOperationException>(() => book.MoveTo(BookStatus.Queued));

        Approve(book, 3);
        book.MoveTo(BookStatus.Queued);
        Assert.Equal(BookStatus.Queued, book.Status);
    }

    [Fact]
    public void A_later_rejection_at_a_gate_cancels_its_earlier_approval()
    {
        var book = BookAt(ToListingApproved);
        Approve(book, 1);
        Approve(book, 2);
        Approve(book, 3);
        book.Approvals.Add(new Approval { Gate = 2, Decision = ApprovalDecision.Redo, At = DateTimeOffset.UtcNow.AddMinutes(1) });

        Assert.False(book.HasPassedAllGates());
        Assert.Throws<InvalidOperationException>(() => book.MoveTo(BookStatus.Queued));
    }

    [Fact]
    public void Next_version_copies_pages_and_keeps_the_old_version_unchanged()
    {
        var v1 = new BookVersion { Number = 1, Pages = [new Page { Number = 1, Subject = "cow", Locked = true }] };

        var v2 = v1.CopyAsNext("redo");
        v2.Pages[0].Subject = "horse";

        Assert.Equal(2, v2.Number);
        Assert.Equal("cow", v1.Pages[0].Subject);
        Assert.True(v2.Pages[0].Locked);
        Assert.NotEqual(v1.Pages[0].Id, v2.Pages[0].Id);
    }

    [Fact]
    public void Page_allows_at_most_three_redos_and_none_when_locked()
    {
        var page = new Page();
        Assert.True(page.CanRedo(Page.MaxRedos));
        page.RedoCount = Page.MaxRedos;
        Assert.False(page.CanRedo(Page.MaxRedos));
        Assert.False(new Page { Locked = true }.CanRedo(Page.MaxRedos));
    }

    [Fact]
    public void Page_follows_a_lower_redo_limit_from_settings_but_never_goes_above_three()
    {
        var page = new Page { RedoCount = 1 };
        Assert.False(page.CanRedo(1));
        Assert.True(page.CanRedo(2));
        Assert.False(new Page().CanRedo(0));

        page.RedoCount = Page.MaxRedos;
        Assert.False(page.CanRedo(10));
        Assert.Equal(Page.MaxRedos, new BookStudio.Core.Money.SpendLimits(MaxRedosPerPage: 10).RedosPerPage);
        Assert.Equal(2, new BookStudio.Core.Money.SpendLimits(MaxRedosPerPage: 2).RedosPerPage);
    }
}
