using BookStudio.Core.Books;
using BookStudio.Infrastructure.Books;

namespace BookStudio.Web.Components.Shared;

/// <summary>Book actions shared by more than one screen, so each runs the same code wherever its button is.</summary>
public static class BookActions
{
    /// <summary>Starts the book's current background step again (after a stop or a stuck job).</summary>
    public static Task ResumeAsync(IServiceProvider sp, Guid bookId) => sp.GetRequiredService<BookWorkflow>().ResumeAsync(bookId);

    /// <summary>A background step runs or stopped, so "Try again" makes sense. An idea that waits for the owner's
    /// decision has no such step.</summary>
    public static bool CanResume(Book book) =>
        (book.Status == BookStatus.Idea && (book.CurrentVersion is null || book.StatusNote is { Length: > 0 }))
        || book.Status is BookStatus.IdeaApproved or BookStatus.Generating or BookStatus.ChecksFailed or BookStatus.DraftApproved;
}
