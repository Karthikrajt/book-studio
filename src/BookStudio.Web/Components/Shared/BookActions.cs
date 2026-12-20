using BookStudio.Core.Books;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Web.Components.Shared;

/// <summary>Book actions shared by more than one screen, so each runs the same code wherever its button is.</summary>
public static class BookActions
{
    /// <summary>Starts the book's current background step again (after a stop or a stuck job).</summary>
    public static async Task ResumeAsync(IServiceProvider sp, Guid bookId)
    {
        var db = sp.GetRequiredService<BookStudioDbContext>();
        var b = await db.Books.Include(x => x.Versions).ThenInclude(v => v.Pages).FirstAsync(x => x.Id == bookId);
        b.StatusNote = "Trying again";
        await db.SaveChangesAsync();
        sp.GetRequiredService<BookWorkflow>().Resume(b);
    }

    /// <summary>The statuses where a background step runs, so "Try again" makes sense.</summary>
    public static bool CanResume(BookStatus status) =>
        status is BookStatus.Idea or BookStatus.IdeaApproved or BookStatus.Generating or BookStatus.ChecksFailed or BookStatus.DraftApproved;
}
