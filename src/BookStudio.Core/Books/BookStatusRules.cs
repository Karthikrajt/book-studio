namespace BookStudio.Core.Books;

/// <summary>
/// The only moves a book may make between statuses. Every gate is a required step:
/// no path reaches <see cref="BookStatus.Queued"/> without Gate 1, Gate 2 and Gate 3 approvals.
/// </summary>
public static class BookStatusRules
{
    /// <summary>The statuses after Gate 3: approved, and not turned down or put away since.</summary>
    public static IReadOnlyList<BookStatus> Finished { get; } = [BookStatus.ListingApproved, BookStatus.Queued, BookStatus.Publishing, BookStatus.InStoreReview, BookStatus.Live];

    /// <summary>The statuses in which the owner can open an approved book again to update it. It goes back to Gate 2, so
    /// whatever changes is approved at Gates 2 and 3 once more (see <see cref="Book.OpenForUpdate"/>).</summary>
    public static IReadOnlyList<BookStatus> CanUpdate { get; } = [BookStatus.ListingReady, .. Finished];

    private static readonly IReadOnlyDictionary<BookStatus, BookStatus[]> Allowed =
        new Dictionary<BookStatus, BookStatus[]>
        {
            // Gate 1: approve or reject the idea.
            [BookStatus.Idea] = [BookStatus.IdeaApproved, BookStatus.Rejected],
            [BookStatus.IdeaApproved] = [BookStatus.Generating],
            [BookStatus.Generating] = [BookStatus.DraftReady, BookStatus.ChecksFailed],
            [BookStatus.ChecksFailed] = [BookStatus.Generating],

            // Gate 2: approve, redo pages, or reject the draft.
            [BookStatus.DraftReady] = [BookStatus.DraftApproved, BookStatus.Generating, BookStatus.Rejected],
            [BookStatus.DraftApproved] = [BookStatus.ListingReady],

            // Gate 3: approve or reject the listing.
            [BookStatus.ListingReady] = [BookStatus.ListingApproved, BookStatus.Rejected],
            [BookStatus.ListingApproved] = [BookStatus.Queued],
            [BookStatus.Queued] = [BookStatus.Publishing],
            [BookStatus.Publishing] = [BookStatus.InStoreReview],

            // The store decides.
            [BookStatus.InStoreReview] = [BookStatus.Live, BookStatus.Rejected],
            [BookStatus.Live] = [BookStatus.Retired],
            [BookStatus.Rejected] = [BookStatus.Retired],
            [BookStatus.Retired] = [],
        };

    /// <summary>True when a book may move from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public static bool CanMove(BookStatus from, BookStatus to) =>
        Allowed.TryGetValue(from, out var targets) && targets.Contains(to);

    /// <summary>The statuses a book may move to next.</summary>
    public static IReadOnlyList<BookStatus> NextStatuses(BookStatus from) =>
        Allowed.TryGetValue(from, out var targets) ? targets : [];

    /// <summary>Throws when the move is not allowed.</summary>
    public static void EnsureCanMove(BookStatus from, BookStatus to)
    {
        if (!CanMove(from, to))
        {
            throw new InvalidOperationException($"A book cannot move from {from} to {to}.");
        }
    }
}
