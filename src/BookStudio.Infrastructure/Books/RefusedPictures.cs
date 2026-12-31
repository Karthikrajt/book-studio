using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Comics;
using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Stories;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Books;

/// <summary>The owner's new descriptions for pages that the drawing service refused to draw. Saving them is free: they go
/// into a new version, and the book goes on from where it stopped.</summary>
public sealed class RefusedPictures(BookStudioDbContext db, BookWorkflow workflow, ContentSafety safety, TimeProvider clock)
{
    /// <param name="bookId">The book.</param>
    /// <param name="scenes">For each changed page: what its picture shows, one text for each panel of a comic page.</param>
    /// <param name="by">Who changed it.</param>
    /// <param name="seconds">How long the owner worked on it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task ChangeAsync(Guid bookId, IReadOnlyDictionary<int, IReadOnlyList<string>> scenes, string by, int seconds = 0, CancellationToken cancellationToken = default)
    {
        var book = await db.Books.Include(b => b.Versions).ThenInclude(v => v.Pages).Include(b => b.Versions).ThenInclude(v => v.StoryParts)
            .AsSplitQuery().FirstOrDefaultAsync(b => b.Id == bookId, cancellationToken) ?? throw new InvalidOperationException("Book not found.");
        var refused = PictureRefusal.Pages(book.CurrentVersion);
        if (book.Status != BookStatus.Generating || !BookJourney.IsStopped(book.StatusNote) || scenes.Keys.Any(n => refused.All(p => p.Number != n)))
        {
            throw new InvalidOperationException("These pages are not waiting for a new description any more. Open the book again.");
        }

        var next = book.CurrentVersion!.CopyAsNext($"New picture description after a refusal: {PictureRefusal.PageList([.. scenes.Keys.Order().DefaultIfEmpty(0)])}");
        next.Number = book.Versions.Max(v => v.Number) + 1;
        var changes = 0;
        foreach (var (number, texts) in scenes.OrderBy(s => s.Key))
        {
            var page = next.Pages.First(p => p.Number == number);
            var before = StoryWords.Scenes(page);
            List<string> after = [.. texts.Select(t => (t ?? "").ReplaceLineEndings(" ").Trim())];
            if (after.Count != before.Count || after.Any(t => t.Length is 0 or > StoryImprover.MaxSceneLength))
            {
                throw new InvalidOperationException($"Page {number}: each picture needs a description, up to {StoryImprover.MaxSceneLength} characters.");
            }

            if (safety.Check(string.Join(" ", after)) is { Count: > 0 } problems)
            {
                throw new InvalidOperationException($"Page {number} can't be used in a children's book: " + string.Join("; ", problems));
            }

            if (after.SequenceEqual(before))
            {
                continue;
            }

            if (ComicPageSpec.Parse(page.Text) is { } comic)
            {
                comic = comic with { Panels = comic.Panels.Select((p, i) => p with { Scene = after[i] }).ToList() };
                page.Text = comic.ToJson();
                page.Subject = ColouringGenerator.Truncate(comic.Scenes(), StoryImprover.MaxSceneLength);
            }
            else
            {
                page.Subject = after[0];
            }

            changes++;
            db.HumanEdits.Add(new HumanEdit
            {
                BookId = book.Id,
                BookVersionId = next.Id,
                PageId = page.Id,
                Field = $"Page {number} picture",
                Before = string.Join("\n", before),
                After = string.Join("\n", after),
                Seconds = Math.Max(0, seconds),
                By = by,
                At = clock.GetUtcNow(),
            });
        }

        if (changes == 0)
        {
            throw new InvalidOperationException("Change at least one description first.");
        }

        db.BookVersions.Add(next);
        book.Versions.Add(next);
        await db.SaveChangesAsync(cancellationToken);
        await workflow.ResumeAsync(bookId, cancellationToken);
    }
}
