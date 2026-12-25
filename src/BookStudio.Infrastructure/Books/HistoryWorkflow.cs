using BookStudio.Core.Books;
using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Jobs;
using BookStudio.Infrastructure.Stories;
using Hangfire;

namespace BookStudio.Infrastructure.Books;

/// <summary>What the owner does with a history book's facts: approve each name, tick the facts a story may use, look them
/// up again, or change a story's idea. At Gate 1 for every story; later only for a story whose idea was changed. Each
/// decision is recorded as a <see cref="HumanEdit"/>.</summary>
public sealed class HistoryWorkflow(BookStudioDbContext db, IBackgroundJobClient jobs, StoryGenerator stories, HistoryResearcher researcher, ContentSafety safety, TimeProvider clock)
{
    /// <summary>Approves or un-approves a real person's name for one story.</summary>
    public Task SetPersonAsync(Guid bookId, int story, string name, bool approved, string by, CancellationToken cancellationToken = default) =>
        ChangeAsync(bookId, story, s => s with { People = [.. s.People.Select(p => p.Name == name ? p with { Approved = approved } : p)] },
            $"{name}: {(approved ? "approved" : "not approved")}", by, cancellationToken);

    /// <summary>Ticks or unticks one fact.</summary>
    public Task SetFactAsync(Guid bookId, int story, string text, bool approved, string by, CancellationToken cancellationToken = default) =>
        ChangeAsync(bookId, story, s => s with { Facts = [.. s.Facts.Select(f => f.Text == text ? f with { Approved = approved } : f)] },
            $"{(approved ? "Ticked" : "Unticked")}: {text}", by, cancellationToken);

    /// <summary>Approves every name and fact of one story, after the owner read them.</summary>
    public Task ApproveAllAsync(Guid bookId, int story, string by, CancellationToken cancellationToken = default) =>
        ChangeAsync(bookId, story, s => s with { People = [.. s.People.Select(p => p with { Approved = true })], Facts = [.. s.Facts.Select(f => f with { Approved = true })] },
            "Every name and fact ticked", by, cancellationToken);

    /// <summary>Looks up one story's facts again (one paid call), or every story's that has none.</summary>
    public async Task LookUpAsync(Guid bookId, int? story, string? note, CancellationToken cancellationToken = default)
    {
        var (book, version) = await OpenAsync(bookId, cancellationToken);
        if (story is { } number)
        {
            Part(book, version, number);
        }

        await StartLookUpAsync(book, version, story, note, cancellationToken);
    }

    /// <summary>At Gate 1: another idea for one story, in a new version, and its facts are looked up. The owner's list of ideas
    /// changes too, so a new plan keeps it.</summary>
    public async Task ChangeIdeaAsync(Guid bookId, int story, string concept, string by, CancellationToken cancellationToken = default)
    {
        concept = (concept ?? "").ReplaceLineEndings(" ").Trim();
        if (concept.Length is 0 or > StoryPart.MaxConceptLength)
        {
            throw new InvalidOperationException($"A story's idea needs 1 to {StoryPart.MaxConceptLength} characters.");
        }

        if (safety.Check(concept) is { Count: > 0 } problems)
        {
            throw new InvalidOperationException("That idea can't be used in a children's book: " + string.Join("; ", problems));
        }

        var (book, current) = await OpenAsync(bookId, cancellationToken);
        var part = Part(book, current, story);
        if (part.Concept == concept)
        {
            return;
        }

        var next = current.CopyAsNext($"Story {story}: new idea from the owner");
        next.Number = book.Versions.Max(v => v.Number) + 1;
        var changed = next.StoryParts.First(p => p.Number == story);
        Record(book, next, $"Story {story} idea", changed.Concept, concept, by);
        changed.Concept = concept;
        changed.HistoryJson = null;
        if (book.Status == BookStatus.Idea)
        {
            var ideas = StoryPartRules.SplitConcepts(book.StoryConcepts, book.PageCount);
            ideas[story - 1] = concept;
            var text = string.Join('\n', ideas);
            book.StoryConcepts = text.Length <= Book.MaxStoryConceptsLength ? text : book.StoryConcepts;
        }

        db.BookVersions.Add(next);
        book.Versions.Add(next);
        await StartLookUpAsync(book, next, story, null, cancellationToken);
    }

    /// <summary>After Gate 1: the new facts are ticked, so the story is written.</summary>
    public async Task StartStoryAsync(Guid bookId, int story, CancellationToken cancellationToken = default)
    {
        var (book, version) = await OpenAsync(bookId, cancellationToken);
        var part = Part(book, version, story);
        if (book.Status != BookStatus.Generating)
        {
            throw new InvalidOperationException("Approve the idea first.");
        }

        if (researcher.NotReady(part) is { } missing)
        {
            throw new InvalidOperationException(missing);
        }

        book.StatusNote = $"Writing story {story} of {version.StoryParts.Count}";
        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<BookJobs>(j => j.Generate(book.Id, CancellationToken.None));
    }

    private async Task StartLookUpAsync(Book book, BookVersion version, int? story, string? note, CancellationToken cancellationToken)
    {
        if ((story ?? version.StoryParts.Where(p => p.HistoryJson is null).Select(p => (int?)p.Number).Min()) is not { } first)
        {
            return;
        }

        book.StatusNote = HistoryRules.LookingUpNote(first);
        await db.SaveChangesAsync(cancellationToken);
        var asked = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        jobs.Enqueue<BookJobs>(j => j.LookUpHistory(book.Id, story, asked, CancellationToken.None));
    }

    private async Task ChangeAsync(Guid bookId, int story, Func<HistorySheet, HistorySheet> change, string what, string by, CancellationToken cancellationToken)
    {
        var (book, version) = await OpenAsync(bookId, cancellationToken);
        var part = Part(book, version, story);
        var sheet = part.History ?? throw new InvalidOperationException($"Story {story} has no facts yet.");
        var after = change(sheet).ToJson();
        if (after == part.HistoryJson)
        {
            return;
        }

        part.HistoryJson = after;
        Record(book, version, $"Story {story} facts", "", what, by);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<(Book Book, BookVersion Version)> OpenAsync(Guid bookId, CancellationToken cancellationToken)
    {
        var book = await stories.LoadAsync(bookId, cancellationToken);
        StoryReviewer.EnsureNotBusy(book);
        return HistoryRules.IsHistory(book) && book.CurrentVersion is { } version
            ? (book, version)
            : throw new InvalidOperationException("Only a history book has facts to approve.");
    }

    /// <summary>A story whose facts can still change: any story at Gate 1, or the one that waits for its facts.</summary>
    private static StoryPart Part(Book book, BookVersion version, int story)
    {
        var part = version.StoryParts.FirstOrDefault(p => p.Number == story);
        return part is { State: StoryPartState.Waiting }
            && (book.Status == BookStatus.Idea || (book.Status == BookStatus.Generating && book.StatusNote == HistoryRules.FactsWaitingNote(story)))
            ? part
            : throw new InvalidOperationException($"Story {story}'s facts can't be changed now.");
    }

    private void Record(Book book, BookVersion version, string field, string before, string after, string by) =>
        db.HumanEdits.Add(new HumanEdit
        {
            BookId = book.Id,
            BookVersionId = version.Id,
            Field = field,
            Before = before,
            After = after,
            By = by,
            At = clock.GetUtcNow(),
        });
}
