using System.Text.Json.Nodes;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Money;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Characters;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Jobs;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Publishing;
using BookStudio.Infrastructure.Settings;
using BookStudio.Infrastructure.Stories;
using Hangfire;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Books;

/// <summary>What updating one book would do, and what its paid parts cost.</summary>
/// <param name="OldLook">Its files were laid out before the newest look.</param>
/// <param name="NeedsWords">Its welcome page and certificate have only the general words.</param>
/// <param name="NeedsCover">Its cover picture is from before covers had their title painted in.</param>
/// <param name="CanPaintCover">It hasn't got the most cover pictures allowed yet.</param>
/// <param name="CanTakeBack">It is open for an update and nothing was changed by hand, so it can go back as it was.</param>
public sealed record BookUpdatePlan(bool OldLook, bool NeedsWords, decimal WordsInr, bool NeedsCover, bool CanPaintCover, decimal CoverInr, bool CanTakeBack);

/// <summary>Brings a book that is already made up to the newest look (spec 088). Its pictures, stories and facts are kept and laid
/// out again at no cost; new words for the welcome page and a new cover picture are paid, and only made when the owner ticks
/// them. An approved book goes back to Gate 2, so the owner approves what changed.</summary>
public sealed class BookUpdater(
    BookStudioDbContext db,
    AiGateway ai,
    PromptLibrary prompts,
    ColouringGenerator colouring,
    StoryGenerator stories,
    CharacterReferences characters,
    CostEstimator estimator,
    BookDefaultsStore defaults,
    Publisher publisher,
    ContentSafety safety,
    IBackgroundJobClient jobs,
    TimeProvider clock)
{
    public const string ReadyNote = "The newest look is on the book. Check the cover and the pages, then approve.";

    /// <summary>A book that is made and can be updated now.</summary>
    public static bool CanUpdate(Book book) =>
        book is { ArchivedAt: null, CurrentVersion.InteriorPdfPath: not null } && (book.Status == BookStatus.DraftReady || BookStatusRules.CanUpdate.Contains(book.Status));

    public async Task<BookUpdatePlan> PlanAsync(Guid bookId, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        var version = book.CurrentVersion ?? throw new InvalidOperationException("The book has no pages yet.");
        var settings = await defaults.GetAsync(cancellationToken);
        var prompt = version.UsesCoverArt ? await db.Assets.Where(a => a.Id == version.CoverArtAssetId).Select(a => a.Prompt).FirstOrDefaultAsync(cancellationToken) : null;
        return new(
            BookLook.IsOld(version),
            version.PrintableWords.Empty,
            estimator.EstimatePrintableWordsInr(),
            settings.FullPictureCover && settings.CoverWordsInPicture && !CoverLayoutPrompt.HasPaintedWords(prompt),
            await CoversAsync(bookId, cancellationToken) < 1 + CoverRules.MaxExtraCoverPictures,
            estimator.EstimateCoverInr(book, (await characters.CountAsync(book, cancellationToken)).Cover),
            await CanTakeBackAsync(book, cancellationToken));
    }

    /// <summary>The owner's "Update this book". The book goes to Gate 2 with a copy of its version, and the worker does the rest.</summary>
    /// <param name="words">Also write the welcome page, the certificate and the page names again (paid).</param>
    /// <param name="cover">Also paint a new cover picture (paid).</param>
    public async Task StartAsync(Guid bookId, bool words, bool cover, string by, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        StoryReviewer.EnsureNotBusy(book);
        if (!CanUpdate(book) || DraftEditor.CoverOptionPending(book))
        {
            throw new InvalidOperationException("This book can't be updated now. Wait until the app has finished its work on it.");
        }

        if (await publisher.IsUploadingAsync(bookId, cancellationToken))
        {
            throw new InvalidOperationException("The book is being uploaded to a store. Wait until that is done, then update it.");
        }

        if (cover && await CoversAsync(bookId, cancellationToken) >= 1 + CoverRules.MaxExtraCoverPictures)
        {
            throw new InvalidOperationException("This book already has the most cover pictures allowed. Pick one of them in the cover editor.");
        }

        if (book.Status == BookStatus.DraftReady)
        {
            book.StatusNote = BookLook.UpdatingNote;
        }
        else
        {
            Log(book, ApprovalDecision.Redo, by, "Update the book to the newest look");
            book.OpenForUpdate(BookLook.UpdatingNote);
        }

        var version = book.CurrentVersion!.CopyAsNext("Updated to the newest look");
        version.CreatedAt = clock.GetUtcNow();
        db.BookVersions.Add(version);
        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<BookJobs>(j => j.UpdateBook(bookId, words, cover, CancellationToken.None));
    }

    /// <summary>The worker's part. A paid part that fails leaves the rest of the update in place, and says so on the book.</summary>
    public async Task RunAsync(Guid bookId, bool words, bool cover, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        if (!BookLook.IsUpdating(book) || book.CurrentVersion is not { } version)
        {
            return;
        }

        try
        {
            string? problem = null;
            try
            {
                if (words && version.PrintableWords.Empty)
                {
                    problem = await WriteWordsAsync(book, version, cancellationToken);
                }

                if (cover)
                {
                    problem = await PaintCoverAsync(book, version, cancellationToken) ?? problem;
                }
            }
            catch (SpendLimitException ex)
            {
                problem = "Waiting: " + ex.Message;
            }
            catch (AiServiceException ex)
            {
                problem = $"The newest look is on, but a paid part couldn't be made: {ColouringGenerator.Truncate(ex.Message, 300)}";
            }

            await (BookTypes.IsStory(book.Type) ? stories.LayoutAsync(book, version, cancellationToken) : colouring.LayoutAsync(book, version, cancellationToken));
            book.StatusNote = problem ?? ReadyNote;
            db.Alerts.Add(new Alert { Level = problem is null ? AlertLevel.Info : AlertLevel.Warning, BookId = book.Id, At = clock.GetUtcNow(), Message = $"{book.Title}: {book.StatusNote}" });
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Never leave the book locked behind "updating".
            db.ChangeTracker.Clear();
            await db.Books.Where(b => b.Id == bookId).ExecuteUpdateAsync(s => s.SetProperty(b => b.StatusNote, "The update stopped halfway. Your pictures and words are safe: press Update again."), cancellationToken);
            throw;
        }
    }

    /// <summary>Ends an update that the owner doesn't want: the new copy goes, and the book is where it was, with the files that
    /// were approved.</summary>
    public async Task TakeBackAsync(Guid bookId, string by, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        if (!await CanTakeBackAsync(book, cancellationToken))
        {
            throw new InvalidOperationException("The book was changed since, so it can't go back by itself. Approve it when it is as you want it.");
        }

        var copy = book.CurrentVersion!;
        db.BookVersions.Remove(copy);
        book.Versions.Remove(copy);
        Log(book, ApprovalDecision.Approved, by, "Kept as it was, without the update");
        book.TakeBackUpdate();
        await db.SaveChangesAsync(cancellationToken);
        await publisher.MoveMissedSlotsAsync(bookId, cancellationToken);
    }

    private async Task<bool> CanTakeBackAsync(Book book, CancellationToken cancellationToken) =>
        BookLook.VersionBefore(book) is not null && !DraftEditor.CoverOptionPending(book)
        && book.CurrentVersion is { Id: var id } && !await db.HumanEdits.AnyAsync(e => e.BookVersionId == id, cancellationToken);

    private Task<int> CoversAsync(Guid bookId, CancellationToken cancellationToken) =>
        db.Assets.CountAsync(a => a.BookId == bookId && a.Kind == AssetKind.Cover, cancellationToken);

    /// <summary>Paints the cover and puts it on. When it fails its check, the earlier one stays. Returns the problem, if any.</summary>
    private async Task<string?> PaintCoverAsync(Book book, BookVersion version, CancellationToken cancellationToken)
    {
        // A job that runs again uses the picture that is already paid for.
        var art = await db.Assets.Where(a => a.BookId == book.Id && a.Kind == AssetKind.Cover && a.CreatedAt >= version.CreatedAt).OrderByDescending(a => a.CreatedAt).FirstOrDefaultAsync(cancellationToken)
            ?? await colouring.PaintAnotherCoverAsync(book, version, null, cancellationToken);
        if (art.CheckPassed == false)
        {
            return $"The newest look is on, but the new cover picture failed its check ({ColouringGenerator.Truncate(art.CheckNotes ?? "", 200)}), so the earlier cover stays.";
        }

        version.CoverArtAssetId = art.Id;
        version.CoverPageNumber = BookVersion.CoverArtPage;
        await db.SaveChangesAsync(cancellationToken);
        return null;
    }

    private async Task<string?> WriteWordsAsync(Book book, BookVersion version, CancellationToken cancellationToken)
    {
        var naming = await PagesToNameAsync(book, version, cancellationToken);
        var template = await prompts.GetAsync("book.printable-words", book, cancellationToken);
        var result = await ai.PromptJsonAsync(book.Id, "welcome page words", template, new Dictionary<string, string>
        {
            ["title"] = book.Title,
            ["theme"] = book.Theme,
            ["ageRange"] = book.AgeRange,
            ["pages"] = naming.Count == 0 ? "none" : string.Join("; ", naming.Select(p => $"{p.Number}: {p.Subject.Replace(';', ',')}")),
            // These pages of a story book are in English in every edition (spec 086).
            ["Language"] = BookTypes.IsStory(book.Type) ? BookLanguages.English : book.Language,
        }, cancellationToken: cancellationToken);
        var node = JsonNode.Parse(result.Text);
        var words = ColouringGenerator.Extras(node?["extras"]);
        var safe = !words.Empty && safety.Check(string.Join(" ", words.All.Select(w => w.Text))).Count == 0;
        if (safe)
        {
            version.PrintableWordsJson = words.ToJson();
        }

        foreach (var named in (node?["pages"] as JsonArray ?? []).OfType<JsonObject>())
        {
            if (named["number"] is JsonValue number && number.TryGetValue<int>(out var n) && naming.FirstOrDefault(p => p.Number == n) is { } page
                && named["name"] is JsonValue text && text.TryGetValue<string>(out var name) && name.Trim() is { Length: > 0 and <= Page.MaxNameLength } tidy
                && safety.Check(tidy).Count == 0)
            {
                page.Name = tidy;
                page.Checks = [PageChecker.CheckSubject(safety, ColouringGenerator.PageWords(page)), .. page.Checks.Where(c => c.Name != "Safe subject")];
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        return safe ? null : "The newest look is on, but the new words weren't safe to print, so the general ones are used.";
    }

    /// <summary>The pages of a drawing book that get a new name. Names the owner wrote or locked stay, and so do the names of
    /// things from the library, such as a flag's country.</summary>
    private async Task<List<Page>> PagesToNameAsync(Book book, BookVersion version, CancellationToken cancellationToken)
    {
        if (book.Type is not (BookType.Colouring or BookType.ColourByExample or BookType.HowToDraw) || book.LibraryThingIds is not null)
        {
            return [];
        }

        var byOwner = await db.HumanEdits.Where(e => e.BookId == book.Id && e.Field.EndsWith(" name")).Select(e => e.Field).ToListAsync(cancellationToken);
        return [.. version.Pages.Where(p => !p.Locked && !byOwner.Contains($"Page {p.Number} name")).OrderBy(p => p.Number)];
    }

    private void Log(Book book, ApprovalDecision decision, string by, string note)
    {
        var approval = new Approval { BookId = book.Id, Gate = 2, Decision = decision, Note = note, By = by, At = clock.GetUtcNow(), VersionNumber = book.CurrentVersion?.Number ?? 0 };
        db.Approvals.Add(approval);
        book.Approvals.Add(approval);
    }

    private async Task<Book> LoadAsync(Guid bookId, CancellationToken cancellationToken) =>
        await db.Books.Include(b => b.Versions).ThenInclude(v => v.Pages).ThenInclude(p => p.Image)
            .Include(b => b.Approvals).Include(b => b.Listings).Include(b => b.Series)
            .AsSplitQuery().FirstOrDefaultAsync(b => b.Id == bookId, cancellationToken)
        ?? throw new InvalidOperationException("The book was not found.");
}
