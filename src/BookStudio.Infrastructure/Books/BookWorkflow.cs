using BookStudio.Core.Books;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Jobs;
using BookStudio.Infrastructure.Publishing;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BookStudio.Infrastructure.Books;

/// <summary>What the owner can do: add ideas and decide at the three gates. Every decision is logged as an
/// <see cref="Approval"/>, and each status change goes through the book's rules, so no gate can be skipped.</summary>
public sealed class BookWorkflow(
    BookStudioDbContext db,
    IBackgroundJobClient jobs,
    Publisher publisher,
    BookStudio.Infrastructure.Settings.BookDefaultsStore defaults,
    TimeProvider clock)
{
    public async Task<Book> CreateIdeaAsync(NewIdea idea, string by, CancellationToken cancellationToken = default)
    {
        var language = BookLanguages.Normalise(idea.Language)
            ?? throw new InvalidOperationException($"Books in {idea.Language} can't be made yet. Choose {string.Join(" or ", BookLanguages.Offered)}.");
        var book = new Book
        {
            Type = idea.Type,
            Title = idea.Title.Trim(),
            Idea = idea.Idea.Trim(),
            Theme = string.IsNullOrWhiteSpace(idea.Theme) ? idea.Idea.Trim() : idea.Theme.Trim(),
            AgeRange = idea.AgeRange.Trim(),
            PageCount = Math.Clamp(idea.PageCount, 10, 80),
            Language = language,
            PenName = string.IsNullOrWhiteSpace(idea.PenName) ? (await defaults.GetAsync(cancellationToken)).PenName : idea.PenName.Trim(),
            CreatedBy = by,
            CreatedAt = clock.GetUtcNow(),
        };
        if (!string.IsNullOrWhiteSpace(idea.SeriesName))
        {
            var name = idea.SeriesName.Trim();
            var series = await db.Series.FirstOrDefaultAsync(s => s.Name == name, cancellationToken)
                ?? db.Series.Add(new Series { Name = name, Theme = book.Theme, AgeRange = book.AgeRange }).Entity;
            book.Series = series;
            book.SeriesNumber = series.NextNumber++;
        }

        book.StatusNote = "Preparing the page list and a sample page";
        db.Books.Add(book);
        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<BookJobs>(j => j.PrepareIdea(book.Id, null));
        return book;
    }

    // ---- Gate 1: idea ----

    public async Task ApproveIdeaAsync(Guid bookId, string by, string? note, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        if (book.CurrentVersion is null)
        {
            throw new InvalidOperationException("Wait for the page list before approving.");
        }

        Log(book, 1, ApprovalDecision.Approved, by, note);
        book.MoveTo(BookStatus.IdeaApproved, "Waiting for the generator");
        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<BookJobs>(j => j.Generate(book.Id));
    }

    public async Task RedoIdeaAsync(Guid bookId, string by, string note, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        BookStatusRules.EnsureCanMove(book.Status, BookStatus.IdeaApproved);
        Log(book, 1, ApprovalDecision.Redo, by, note);
        book.StatusNote = "Making a new page list";
        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<BookJobs>(j => j.PrepareIdea(book.Id, note));
    }

    // ---- Gate 2: draft ----

    public async Task ApproveDraftAsync(Guid bookId, string by, string? note, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        Log(book, 2, ApprovalDecision.Approved, by, note);
        book.MoveTo(BookStatus.DraftApproved, "Writing the listing");
        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<BookJobs>(j => j.BuildListing(book.Id, null));
    }

    /// <summary>Sends the pages marked for a redo back to the generator.</summary>
    public async Task RedoDraftAsync(Guid bookId, string by, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        var requested = book.CurrentVersion?.Pages.Where(p => p.RedoRequested).OrderBy(p => p.Number).ToList() ?? [];
        if (requested.Count == 0)
        {
            throw new InvalidOperationException("Mark at least one page for a redo first.");
        }

        Log(book, 2, ApprovalDecision.Redo, by, string.Join("; ", requested.Select(p => $"Page {p.Number}: {p.RedoNote}")));
        book.MoveTo(BookStatus.Generating, $"Redrawing {requested.Count} page(s)");
        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<BookJobs>(j => j.RedoPages(book.Id));
    }

    // ---- Gate 3: listing ----

    public async Task ApproveListingAsync(Guid bookId, string by, string? note, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        if (book.Listings.Count == 0)
        {
            throw new InvalidOperationException("The book has no listing yet.");
        }

        Log(book, 3, ApprovalDecision.Approved, by, note);
        book.MoveTo(BookStatus.ListingApproved);
        book.MoveTo(BookStatus.Queued, "Waiting for a publishing slot");
        await db.SaveChangesAsync(cancellationToken);
        await publisher.ScheduleAsync(book.Id, cancellationToken);
        jobs.Enqueue<BookJobs>(j => j.PublishDue());
    }

    public async Task RedoListingAsync(Guid bookId, string by, string note, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        BookStatusRules.EnsureCanMove(book.Status, BookStatus.ListingApproved);
        Log(book, 3, ApprovalDecision.Redo, by, note);
        book.StatusNote = "Rewriting the listing";
        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<BookJobs>(j => j.BuildListing(book.Id, note));
    }

    // ---- Any gate ----

    /// <summary>Rejects the book at its current gate (Idea, DraftReady or ListingReady) or after a store rejection.</summary>
    public async Task RejectAsync(Guid bookId, string by, string? note, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        var gate = book.Status switch
        {
            BookStatus.Idea => 1,
            BookStatus.DraftReady => 2,
            BookStatus.ListingReady => 3,
            _ => 0,
        };
        if (gate > 0)
        {
            Log(book, gate, ApprovalDecision.Rejected, by, note);
        }

        book.MoveTo(BookStatus.Rejected, string.IsNullOrWhiteSpace(note) ? null : note);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Lets a book that hit its per-book spending limit carry on, and restarts its waiting step.</summary>
    public async Task ApproveOverBudgetAsync(Guid bookId, string by, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        book.OverBudgetApproved = true;
        book.StatusNote = $"Over-budget spending OK'd by {by}";
        await db.SaveChangesAsync(cancellationToken);
        Resume(book);
    }

    /// <summary>Starts the step the book is waiting on again (after a spending stop or a failed job).</summary>
    public void Resume(Book book)
    {
        switch (book.Status)
        {
            case BookStatus.Idea:
                jobs.Enqueue<BookJobs>(j => j.PrepareIdea(book.Id, null));
                break;
            case BookStatus.IdeaApproved:
            case BookStatus.ChecksFailed:
                jobs.Enqueue<BookJobs>(j => j.Generate(book.Id));
                break;
            case BookStatus.Generating:
                if (book.CurrentVersion?.Pages.Any(p => p.RedoRequested) == true)
                {
                    jobs.Enqueue<BookJobs>(j => j.RedoPages(book.Id));
                }
                else
                {
                    jobs.Enqueue<BookJobs>(j => j.Generate(book.Id));
                }

                break;
            case BookStatus.DraftApproved:
                jobs.Enqueue<BookJobs>(j => j.BuildListing(book.Id, null));
                break;
        }
    }

    private void Log(Book book, int gate, ApprovalDecision decision, string by, string? note)
    {
        var approval = new Approval
        {
            BookId = book.Id,
            Gate = gate,
            Decision = decision,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            By = by,
            At = clock.GetUtcNow(),
            VersionNumber = book.CurrentVersion?.Number ?? 0,
        };
        db.Approvals.Add(approval);
        book.Approvals.Add(approval);
    }

    private async Task<Book> LoadAsync(Guid bookId, CancellationToken cancellationToken) =>
        await db.Books
            .Include(b => b.Versions).ThenInclude(v => v.Pages)
            .Include(b => b.Approvals)
            .Include(b => b.Listings)
            .AsSplitQuery()
            .FirstOrDefaultAsync(b => b.Id == bookId, cancellationToken)
        ?? throw new InvalidOperationException("Book not found.");
}

/// <summary>What the owner types or picks on the New idea screen.</summary>
public sealed record NewIdea(
    BookType Type,
    string Idea,
    string Title,
    string Theme,
    string AgeRange,
    int PageCount,
    string? SeriesName,
    string? PenName,
    string? Language = null);
