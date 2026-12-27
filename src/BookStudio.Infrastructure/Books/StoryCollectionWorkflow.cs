using BookStudio.Core.Books;
using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Jobs;
using BookStudio.Infrastructure.Settings;
using BookStudio.Infrastructure.Stories;
using Hangfire;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Books;

/// <summary>What the owner does while a story collection is made story by story (Phase 15): approve or rewrite a
/// story's words, edit them, change a later story's concept, approve a story's pictures or redraw one. Each approval
/// is recorded with who and when (as a <see cref="HumanEdit"/>); each change of words or concept makes a new version.
/// These steps happen inside <see cref="BookStatus.Generating"/> and never replace Gates 1, 2 and 3.</summary>
public sealed class StoryCollectionWorkflow(
    BookStudioDbContext db,
    IBackgroundJobClient jobs,
    StoryGenerator stories,
    ContentSafety safety,
    AppSettings settings,
    TimeProvider clock)
{
    /// <summary>The longest a story page's words may be when the owner edits them.</summary>
    public const int MaxPageTextLength = 6000;

    public async Task ApproveWordsAsync(Guid bookId, int number, string by, CancellationToken cancellationToken = default)
    {
        var (book, version, part) = await CurrentAsync(bookId, number, StoryPartState.WordsReady, cancellationToken);
        if (version.StorySafetyFailed(number))
        {
            throw new InvalidOperationException($"Story {number} failed its children's safety check. Change its words and check it again, or ask for it to be written again.");
        }

        if (version.StoryFactsHeld(number))
        {
            throw new InvalidOperationException($"Story {number} did not pass its fact check. Change its words and check it again, ask for it to be written again, or say that you checked it yourself.");
        }

        StoryPartRules.MoveTo(part, StoryPartState.DrawingPictures);
        book.StatusNote = $"Drawing story {number}'s pictures";
        Record(book, version, null, $"Story {number} words", "", "Approved", by, 0);
        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<BookJobs>(j => j.Generate(book.Id, CancellationToken.None));
    }

    /// <summary>The owner read a history story against its facts and stands by it, whatever the fact check said. Recorded with
    /// who and when; it holds for these words only.</summary>
    public async Task ConfirmFactsAsync(Guid bookId, int number, string by, CancellationToken cancellationToken = default)
    {
        var (book, version, _) = await CurrentAsync(bookId, number, StoryPartState.WordsReady, cancellationToken);
        if (!version.StoryFactsHeld(number))
        {
            return;
        }

        var review = version.StoryReviews.For(number) ?? new StoryReview { StoryNumber = number };
        Record(book, version, null, $"Story {number} facts", review.FactProblems.Count == 0 ? "Not checked by the AI" : string.Join("; ", review.FactProblems.Select(p => p.Text)), "Checked by the owner", by, 0);
        version.StoryReviewJson = version.StoryReviews.With(review with
        {
            FactsByOwner = true,
            FactsWords = StoryReview.Fingerprint(version.StoryPages(number).Select(PageText.Of)),
        }).ToJson();
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Asks for the current story's words again, with the owner's note. At most the redo limit (3).</summary>
    public async Task RewriteWordsAsync(Guid bookId, int number, string? note, string by, CancellationToken cancellationToken = default)
    {
        var (book, _, part) = await CurrentAsync(bookId, number, StoryPartState.WordsReady, cancellationToken);
        var max = Math.Clamp((await settings.GetSpendLimitsAsync(cancellationToken)).RedosPerPage, 0, Page.MaxRedos);
        if (part.WordsRedoCount >= max)
        {
            throw new InvalidOperationException($"Story {number} was written again {part.WordsRedoCount} times, the most allowed. Change the words yourself, or approve them.");
        }

        part.WordsRedoCount++;
        StoryPartRules.MoveTo(part, StoryPartState.WritingWords);
        book.StatusNote = $"Writing story {number} again";
        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<BookJobs>(j => j.RewriteCollectionStory(book.Id, number, string.IsNullOrWhiteSpace(note) ? null : note.Trim(), CancellationToken.None));
    }

    /// <summary>The owner's own words for one page of the story that waits for them. Free; a new version and a
    /// <see cref="HumanEdit"/>. Blank lines separate paragraphs.</summary>
    public async Task EditWordsAsync(Guid bookId, int pageNumber, string text, string by, int seconds, CancellationToken cancellationToken = default)
    {
        text = (text ?? "").Replace("\r", "", StringComparison.Ordinal).Trim();
        if (text.Length is 0 or > MaxPageTextLength)
        {
            throw new InvalidOperationException($"A story page needs some words, up to {MaxPageTextLength:N0} characters.");
        }

        if (safety.Check(text) is { Count: > 0 } problems)
        {
            throw new InvalidOperationException("Those words can't be used in a children's book: " + string.Join("; ", problems));
        }

        var book = await LoadAsync(bookId, cancellationToken);
        var current = book.CurrentVersion ?? throw new InvalidOperationException("The book has no stories.");
        var page = current.Pages.FirstOrDefault(p => p.Number == pageNumber) ?? throw new InvalidOperationException($"The book has no page {pageNumber}.");
        Current(book, page.StoryNumber ?? 0, StoryPartState.WordsReady);
        if (page.Text == text)
        {
            return;
        }

        var next = Next(book, current, $"Story {page.StoryNumber}: words changed by the owner");
        var edited = next.Pages.First(p => p.Number == pageNumber);
        Record(book, next, edited, $"Story {page.StoryNumber} words (page {pageNumber})", edited.Text, text, by, seconds);
        edited.Text = text;
        stories.ApplyWordChecks(book, next, pageNumber);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Changes the concept of a story that hasn't started yet. Free; a new version.</summary>
    public async Task ChangeConceptAsync(Guid bookId, int number, string concept, string by, CancellationToken cancellationToken = default)
    {
        concept = (concept ?? "").Trim();
        if (concept.Length is 0 or > StoryPart.MaxConceptLength)
        {
            throw new InvalidOperationException($"A story's idea needs 1 to {StoryPart.MaxConceptLength} characters.");
        }

        if (safety.Check(concept) is { Count: > 0 } problems)
        {
            throw new InvalidOperationException("That idea can't be used in a children's book: " + string.Join("; ", problems));
        }

        var book = await LoadAsync(bookId, cancellationToken);
        StoryReviewer.EnsureNotBusy(book);
        var current = book.CurrentVersion ?? throw new InvalidOperationException("The book has no stories.");
        if (book.Type != BookType.StoryCollection || book.Status != BookStatus.Generating
            || current.StoryParts.FirstOrDefault(p => p.Number == number) is not { State: StoryPartState.Waiting } part)
        {
            throw new InvalidOperationException("Only a story that hasn't started yet can get a new idea.");
        }

        if (part.Concept == concept)
        {
            return;
        }

        var next = Next(book, current, $"Story {number}: new idea from the owner");
        Record(book, next, null, $"Story {number} idea", part.Concept, concept, by, 0);
        var changed = next.StoryParts.First(p => p.Number == number);
        changed.Concept = concept;
        // A history story's facts were about the old idea: new ones are looked up and ticked when its turn comes.
        changed.HistoryJson = null;
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Locks the current story and starts the next one (or the cover and layout after the last story).</summary>
    public async Task ApprovePicturesAsync(Guid bookId, int number, string by, CancellationToken cancellationToken = default)
    {
        var (book, version, part) = await CurrentAsync(bookId, number, StoryPartState.PicturesReady, cancellationToken);
        if (version.UnsafeReason(number) is { } unsafeReason)
        {
            throw new InvalidOperationException(unsafeReason);
        }

        StoryPartRules.MoveTo(part, StoryPartState.Approved);
        part.ApprovedBy = by;
        part.ApprovedAt = clock.GetUtcNow();
        var last = number == version.StoryParts.Max(p => p.Number);
        book.StatusNote = last ? "Every story approved: painting the cover and laying out the book" : $"Writing story {number + 1} of {version.StoryParts.Count}";
        Record(book, version, null, $"Story {number} pictures", "", "Approved", by, 0);
        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<BookJobs>(j => j.Generate(book.Id, CancellationToken.None));
    }

    /// <summary>At Gate 2, sends one story of a finished collection back for another look (the owner's Gate 2 redo,
    /// <c>DraftReady → Generating</c>): a new version where that story's words wait for the owner again, with its
    /// pictures kept. The owner then edits, rewrites or approves the words, redraws or approves the pictures, and the
    /// book is laid out and comes back to Gate 2. The other stories stay approved.</summary>
    public async Task ReopenStoryAsync(Guid bookId, int number, string? note, string by, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        var current = book.CurrentVersion;
        if (book.Type != BookType.StoryCollection || book.Status != BookStatus.DraftReady || current is null
            || current.StoryParts.FirstOrDefault(p => p.Number == number) is not { State: StoryPartState.Approved })
        {
            throw new InvalidOperationException($"Story {number} can only be opened again while the finished collection waits at Gate 2.");
        }

        var trimmed = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        var next = Next(book, current, $"Story {number} opened again at Gate 2" + (trimmed is null ? "" : $": {trimmed}"));
        var part = next.StoryParts.First(p => p.Number == number);
        StoryPartRules.MoveTo(part, StoryPartState.WordsReady);
        part.ApprovedBy = null;
        part.ApprovedAt = null;
        var approval = new Approval
        {
            BookId = book.Id,
            Gate = 2,
            Decision = ApprovalDecision.Redo,
            Note = $"Story {number}" + (trimmed is null ? "" : $": {trimmed}"),
            By = by,
            At = clock.GetUtcNow(),
            VersionNumber = next.Number,
        };
        db.Approvals.Add(approval);
        book.Approvals.Add(approval);
        Record(book, next, null, $"Story {number}", "Approved", "Opened again at Gate 2" + (trimmed is null ? "" : $": {trimmed}"), by, 0);
        book.MoveTo(BookStatus.Generating, StoryPartRules.WaitingNote(part));
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Redraws one picture of the story that waits for the owner, with their note.</summary>
    public async Task RedrawPictureAsync(Guid bookId, int pageNumber, string? note, string by, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        var current = book.CurrentVersion ?? throw new InvalidOperationException("The book has no stories.");
        var page = current.Pages.FirstOrDefault(p => p.Number == pageNumber) ?? throw new InvalidOperationException($"The book has no page {pageNumber}.");
        var part = Current(book, page.StoryNumber ?? 0, StoryPartState.PicturesReady);
        var max = (await settings.GetSpendLimitsAsync(cancellationToken)).RedosPerPage;
        if (!page.CanRedo(max))
        {
            throw new InvalidOperationException($"This picture was redrawn {page.RedoCount} times, the most allowed. Upload your own picture at Gate 2, or approve it.");
        }

        StoryPartRules.MoveTo(part, StoryPartState.DrawingPictures);
        book.StatusNote = $"Redrawing a picture of story {part.Number}";
        Record(book, current, page, $"Story {part.Number} picture (page {pageNumber}) redraw", "", string.IsNullOrWhiteSpace(note) ? "(no note)" : note.Trim(), by, 0);
        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<BookJobs>(j => j.RedrawCollectionPicture(book.Id, pageNumber, string.IsNullOrWhiteSpace(note) ? null : note.Trim(), CancellationToken.None));
    }

    private async Task<(Book Book, BookVersion Version, StoryPart Part)> CurrentAsync(Guid bookId, int number, StoryPartState state, CancellationToken cancellationToken)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        return (book, book.CurrentVersion!, Current(book, number, state));
    }

    /// <summary>The story that waits for the owner, when it is story <paramref name="number"/> in <paramref name="state"/>.</summary>
    private static StoryPart Current(Book book, int number, StoryPartState state)
    {
        StoryReviewer.EnsureNotBusy(book);
        if (book.Type != BookType.StoryCollection || book.Status != BookStatus.Generating || book.CurrentVersion is not { } version
            || version.StoryChartApprovedAt is null || StoryPartRules.Current(version.StoryParts) is not { } part || part.Number != number || part.State != state)
        {
            throw new InvalidOperationException(state == StoryPartState.WordsReady
                ? $"Story {number}'s words aren't waiting for you."
                : $"Story {number}'s pictures aren't waiting for you.");
        }

        return part;
    }

    private BookVersion Next(Book book, BookVersion current, string notes)
    {
        var next = current.CopyAsNext(notes);
        next.Number = book.Versions.Max(v => v.Number) + 1;
        foreach (var page in next.Pages)
        {
            page.Image = current.Pages.First(p => p.Number == page.Number).Image;
        }

        db.BookVersions.Add(next);
        book.Versions.Add(next);
        return next;
    }

    private void Record(Book book, BookVersion version, Page? page, string field, string before, string after, string by, int seconds) =>
        db.HumanEdits.Add(new HumanEdit
        {
            BookId = book.Id,
            BookVersionId = version.Id,
            PageId = page?.Id,
            Field = field,
            Before = before,
            After = after,
            Seconds = Math.Clamp(seconds, 0, 3600),
            By = by,
            At = clock.GetUtcNow(),
        });

    private Task<Book> LoadAsync(Guid bookId, CancellationToken cancellationToken) => stories.LoadAsync(bookId, cancellationToken);
}
