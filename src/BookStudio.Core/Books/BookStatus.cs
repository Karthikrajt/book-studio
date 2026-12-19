namespace BookStudio.Core.Books;

/// <summary>
/// Where a book is in its life. The allowed moves between statuses are in <see cref="BookStatusRules"/>.
/// </summary>
public enum BookStatus
{
    /// <summary>Created from an idea; waiting for Gate 1.</summary>
    Idea,

    /// <summary>The owner approved the idea at Gate 1.</summary>
    IdeaApproved,

    /// <summary>Overnight jobs are writing, drawing and laying out the book.</summary>
    Generating,

    /// <summary>Automatic checks failed; the book goes back to generation without the owner's time.</summary>
    ChecksFailed,

    /// <summary>The draft passed the checks; waiting for Gate 2.</summary>
    DraftReady,

    /// <summary>The owner approved the draft at Gate 2.</summary>
    DraftApproved,

    /// <summary>Listing text, keywords and prices are ready; waiting for Gate 3.</summary>
    ListingReady,

    /// <summary>The owner approved the listing at Gate 3.</summary>
    ListingApproved,

    /// <summary>Waiting for a free publishing slot within the store caps.</summary>
    Queued,

    /// <summary>Being uploaded, or its upload pack is with the owner.</summary>
    Publishing,

    /// <summary>Submitted; the store is reviewing it.</summary>
    InStoreReview,

    /// <summary>On sale.</summary>
    Live,

    /// <summary>Rejected by the owner at a gate, or by a store.</summary>
    Rejected,

    /// <summary>No longer worked on or sold.</summary>
    Retired,
}
