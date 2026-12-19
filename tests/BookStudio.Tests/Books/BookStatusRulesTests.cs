using BookStudio.Core.Books;

namespace BookStudio.Tests.Books;

public class BookStatusRulesTests
{
    public static TheoryData<BookStatus, BookStatus> AllowedMoves => new()
    {
        { BookStatus.Idea, BookStatus.IdeaApproved },
        { BookStatus.Idea, BookStatus.Rejected },
        { BookStatus.IdeaApproved, BookStatus.Generating },
        { BookStatus.Generating, BookStatus.DraftReady },
        { BookStatus.Generating, BookStatus.ChecksFailed },
        { BookStatus.ChecksFailed, BookStatus.Generating },
        { BookStatus.DraftReady, BookStatus.DraftApproved },
        { BookStatus.DraftReady, BookStatus.Generating },
        { BookStatus.DraftReady, BookStatus.Rejected },
        { BookStatus.DraftApproved, BookStatus.ListingReady },
        { BookStatus.ListingReady, BookStatus.ListingApproved },
        { BookStatus.ListingReady, BookStatus.Rejected },
        { BookStatus.ListingApproved, BookStatus.Queued },
        { BookStatus.Queued, BookStatus.Publishing },
        { BookStatus.Publishing, BookStatus.InStoreReview },
        { BookStatus.InStoreReview, BookStatus.Live },
        { BookStatus.InStoreReview, BookStatus.Rejected },
        { BookStatus.Live, BookStatus.Retired },
        { BookStatus.Rejected, BookStatus.Retired },
    };

    public static TheoryData<BookStatus, BookStatus> BlockedMoves => new()
    {
        // Skipping Gate 1.
        { BookStatus.Idea, BookStatus.Generating },
        // Skipping Gate 2.
        { BookStatus.Generating, BookStatus.DraftApproved },
        { BookStatus.DraftReady, BookStatus.ListingReady },
        // Skipping Gate 3.
        { BookStatus.ListingReady, BookStatus.Queued },
        { BookStatus.DraftApproved, BookStatus.Publishing },
        // Failed checks never reach the owner as a draft.
        { BookStatus.ChecksFailed, BookStatus.DraftReady },
        // No going back once live, and retired is final.
        { BookStatus.Live, BookStatus.Idea },
        { BookStatus.Retired, BookStatus.Live },
        // Staying put is not a move.
        { BookStatus.Queued, BookStatus.Queued },
    };

    [Theory]
    [MemberData(nameof(AllowedMoves))]
    public void Allowed_moves_are_permitted(BookStatus from, BookStatus to)
    {
        Assert.True(BookStatusRules.CanMove(from, to));
        BookStatusRules.EnsureCanMove(from, to);
    }

    [Theory]
    [MemberData(nameof(BlockedMoves))]
    public void Blocked_moves_are_refused(BookStatus from, BookStatus to)
    {
        Assert.False(BookStatusRules.CanMove(from, to));
        Assert.Throws<InvalidOperationException>(() => BookStatusRules.EnsureCanMove(from, to));
    }

    [Fact]
    public void Every_status_has_a_rule()
    {
        foreach (var status in Enum.GetValues<BookStatus>())
        {
            _ = BookStatusRules.NextStatuses(status);
        }

        Assert.Empty(BookStatusRules.NextStatuses(BookStatus.Retired));
    }

    [Fact]
    public void Queued_can_only_be_reached_through_all_three_gates()
    {
        // Walk every path from Idea; any path that reaches Queued must pass all three approvals.
        var paths = new Stack<List<BookStatus>>();
        paths.Push([BookStatus.Idea]);
        var checkedPaths = 0;

        while (paths.Count > 0)
        {
            var path = paths.Pop();
            var last = path[^1];

            if (last == BookStatus.Queued)
            {
                Assert.Contains(BookStatus.IdeaApproved, path);
                Assert.Contains(BookStatus.DraftApproved, path);
                Assert.Contains(BookStatus.ListingApproved, path);
                checkedPaths++;
                continue;
            }

            foreach (var next in BookStatusRules.NextStatuses(last))
            {
                // Each loop (redo, regenerate) is followed once, so the walk ends.
                if (path.Count(s => s == next) < 2)
                {
                    paths.Push([.. path, next]);
                }
            }
        }

        Assert.True(checkedPaths > 0);
    }
}
