namespace BookStudio.Core.Books;

/// <summary>Which look a version's print files were laid out in, so the owner can see which books still have an older one.
/// Raise <see cref="Current"/> with every change to the cover or the page layout that finished books should get too.</summary>
public static class BookLook
{
    /// <summary>1 (2027-01-02): the printable after the owner's tiger sample, its cover with logo, author and age badge on
    /// the picture, and comic words that fit their bubbles.</summary>
    public const int Current = 1;

    /// <summary>The book has files, and they were laid out before the newest look.</summary>
    public static bool IsOld(BookVersion? version) => version?.InteriorPdfPath is not null && version.LookRevision < Current;

    /// <summary>The note on a book while the newest look is put on it.</summary>
    public const string UpdatingNote = "Putting the newest look on the book";

    public static bool IsUpdating(Book book) => book.Status == BookStatus.DraftReady && book.StatusNote == UpdatingNote;

    /// <summary>The version the owner last approved, when an opened book can still go back to it: the update made one new
    /// version and nothing came after it. Null when it can't. The caller checks that the owner hasn't edited anything.</summary>
    public static BookVersion? VersionBefore(Book book)
    {
        if (book is not { UpdatingFrom: { } from, Status: BookStatus.DraftReady } || IsUpdating(book))
        {
            return null;
        }

        var gate = BookStatusRules.Finished.Contains(from) ? 3 : 2;
        var approved = book.Approvals.Where(a => a.Gate == gate && a.Decision == ApprovalDecision.Approved).MaxBy(a => a.At)?.VersionNumber;
        return book.Versions.Count(v => v.Number > approved) == 1 ? book.Versions.FirstOrDefault(v => v.Number == approved) : null;
    }
}
