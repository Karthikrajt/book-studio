using System.Text.Json;
using System.Text.Json.Nodes;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Comics;
using BookStudio.Core.Money;
using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Jobs;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Settings;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BookStudio.Infrastructure.Stories;

/// <summary>Improves the words of one page at the owner's request (Phase 23): at Gate 1, at Gate 2, and while a
/// collection story's words wait. The new words go into a new version; every other page, every scene and every picture
/// stays. New words are used only after their safety check, and are compared with the picture and the pages around them.
/// These are the AI's words, so they are not recorded as a <see cref="HumanEdit"/>.</summary>
public sealed class StoryImprover(
    BookStudioDbContext db,
    IBackgroundJobClient jobs,
    StoryGenerator stories,
    StoryReviewer reviewer,
    StoryEditor editor,
    HistoryGuide history,
    PromptLibrary prompts,
    ContentSafety safety,
    AppSettings settings,
    TimeProvider clock,
    ILogger<StoryImprover> logger)
{
    /// <summary>The most AI rewrites of one page's words: the redraw limit in Settings, never more than three.</summary>
    public async Task<int> MaxRewritesAsync(CancellationToken cancellationToken = default) =>
        Math.Clamp((await settings.GetSpendLimitsAsync(cancellationToken)).RedosPerPage, 0, WordImprovement.MaxRewrites);

    /// <summary>Starts an improvement. The words are written in the background.</summary>
    public async Task RequestAsync(Guid bookId, ImproveRequest request, CancellationToken cancellationToken = default)
    {
        var note = request.Note?.ReplaceLineEndings(" ").Trim() ?? "";
        if (note.Length > WordImprovement.MaxNoteLength)
        {
            throw new InvalidOperationException($"Keep your note under {WordImprovement.MaxNoteLength} characters.");
        }

        if (safety.Check(note) is { Count: > 0 } problems)
        {
            throw new InvalidOperationException("That note can't be used in a children's book: " + string.Join("; ", problems));
        }

        var (book, version, page) = await LoadAsync(bookId, request.Page, cancellationToken);
        if (!WordImprovement.KindsFor(version, page).Contains(request.Kind)
            || (request.Kind == ImproveKind.Paragraph && (request.Line is not { } line || line < 1 || line > StoryWords.Lines(page).Count)))
        {
            throw new InvalidOperationException($"\"{WordImprovement.Label(request.Kind)}\" can't be used on this page.");
        }

        var max = await MaxRewritesAsync(cancellationToken);
        if ((version.StoryPlan?.RewriteOf(page.Number).Count ?? 0) >= max)
        {
            throw new InvalidOperationException($"The AI already rewrote page {page.Number} {max} times, the most allowed. Change the words yourself (free), or use earlier words.");
        }

        book.StatusNote = WordImprovement.WorkingNote(page.Number);
        await db.SaveChangesAsync(cancellationToken);
        var line1 = request.Kind == ImproveKind.Paragraph ? request.Line : null;
        jobs.Enqueue<BookJobs>(j => j.ImproveWords(book.Id, request.Page, request.Kind, line1, note.Length == 0 ? null : note, CancellationToken.None));
    }

    /// <summary>The background step. Whatever happens, the book is given back to the owner: with the new words, or with
    /// the reason they were not used.</summary>
    public async Task ImproveAsync(Guid bookId, ImproveRequest request, CancellationToken cancellationToken = default)
    {
        var book = await stories.LoadAsync(bookId, cancellationToken);
        if (!WordImprovement.IsWorkingOn(book, request.Page) || book.CurrentVersion is not { } version
            || version.Pages.FirstOrDefault(p => p.Number == request.Page) is not { } page)
        {
            return;
        }

        try
        {
            await ImproveAsync(book, version, page, request, cancellationToken);
        }
        catch (Exception ex) when (ex is AiServiceException or SpendLimitException)
        {
            // An answer that was already paid for is kept, so the same request later goes on from there.
            logger.LogWarning("Page {Page} of book {BookId} was not improved: {Reason}", request.Page, bookId, ex.Message);
            await GiveBackAsync(bookId, request.Page, ex.Message, paid: false, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Never leave the owner waiting for a step that has died.
            await GiveBackAsync(bookId, request.Page, "Something went wrong. Try again.", paid: false, cancellationToken);
            throw;
        }
    }

    private async Task ImproveAsync(Book book, BookVersion version, Page page, ImproveRequest request, CancellationToken cancellationToken)
    {
        if (WordImprovement.NotAllowed(book, version, page) is { } reason)
        {
            await GiveBackAsync(book.Id, page.Number, reason, paid: false, cancellationToken);
            return;
        }

        var (template, model, lines) = await reviewer.RewriteAsync(book, version, page, request, cancellationToken);
        var next = version.CopyAsNext($"Page {page.Number}: words improved by the AI ({WordImprovement.Label(request.Kind).ToLowerInvariant()})");
        var changed = next.Pages.First(p => p.Number == page.Number);
        changed.Text = StoryWords.Replace(page, WordImprovement.Take(page, request, lines));
        await stories.ApplyWordChecksAsync(book, next, cancellationToken, page.Number);
        var unsafeWords = changed.SafetyFailed
            ? changed.Checks.First(c => c is { Name: "Safe subject", Failed: true }).Detail
            : await UnsafeAsync(book, next, changed, cancellationToken);
        if (unsafeWords is not null)
        {
            await GiveBackAsync(book.Id, page.Number, $"The new words failed the children's safety check ({unsafeWords}), so they were not used.", paid: true, cancellationToken);
            return;
        }

        if (HistoryRules.IsHistory(book))
        {
            var checkedFacts = await reviewer.CheckFactsAsync(book, next, page.StoryNumber, next.StoryReviews.For(page.StoryNumber) ?? new StoryReview { StoryNumber = page.StoryNumber }, cancellationToken);
            if (checkedFacts.FactsOk != true && checkedFacts.FactProblems.Where(p => p.Page is null || p.Page == page.Number).ToList() is var untrue && (untrue.Count > 0 || checkedFacts.FactProblems.Count == 0))
            {
                await GiveBackAsync(book.Id, page.Number, $"The new words say something that is not in the facts ({string.Join("; ", untrue.Select(p => p.Text).DefaultIfEmpty("the check gave no reason"))}), so they were not used.", paid: true, cancellationToken);
                return;
            }

            next.StoryReviewJson = next.StoryReviews.With(checkedFacts).ToJson();
        }

        await CompareAsync(book, next, changed, cancellationToken);

        // The owner may have rejected the book or locked the page while the AI was writing.
        await db.Entry(book).ReloadAsync(cancellationToken);
        await db.Entry(page).ReloadAsync(cancellationToken);
        if (!WordImprovement.IsWorkingOn(book, page.Number))
        {
            return;
        }

        if (page.Locked)
        {
            await GiveBackAsync(book.Id, page.Number, "The page was locked meanwhile, so its words stayed.", paid: true, cancellationToken);
            return;
        }

        next.RecordPrompt(new StoryPromptUse(template.Key, template.Version, model, page.StoryNumber));
        next.RecordRewrite(new WordRewrite(page.Number, (version.StoryPlan?.RewriteOf(page.Number).Count ?? 0) + 1));
        await SaveAsync(book, version, next, cancellationToken);
        editor.Finish(book.Id);
    }

    /// <summary>Puts words this page had earlier back on it. Free, and the owner's choice, so it counts as a human edit.</summary>
    public async Task UseEarlierAsync(Guid bookId, int pageNumber, int versionNumber, string by, CancellationToken cancellationToken = default)
    {
        var (book, version, page) = await LoadAsync(bookId, pageNumber, cancellationToken);
        var earlier = WordImprovement.Earlier(book, pageNumber).FirstOrDefault(e => e.Version == versionNumber)
            ?? throw new InvalidOperationException("Those words don't belong to this page.");
        var next = version.CopyAsNext($"Page {pageNumber}: the words of version {versionNumber} brought back");
        var changed = next.Pages.First(p => p.Number == pageNumber);
        changed.Text = StoryWords.WithWordsOf(page, earlier.Text)!;
        if (safety.Check(StoryWords.Plain(changed)) is { Count: > 0 } problems)
        {
            throw new InvalidOperationException("Those words can't be used in a children's book: " + string.Join("; ", problems));
        }

        await stories.ApplyWordChecksAsync(book, next, cancellationToken, pageNumber);
        db.HumanEdits.Add(new HumanEdit
        {
            BookId = book.Id,
            BookVersionId = next.Id,
            PageId = changed.Id,
            Field = $"Page {pageNumber} words",
            Before = StoryWords.Plain(page),
            After = StoryWords.Plain(changed),
            By = by,
            At = clock.GetUtcNow(),
        });
        await SaveAsync(book, version, next, cancellationToken);
    }

    /// <summary>The longest picture description the owner can write (a page's subject holds as much).</summary>
    public const int MaxSceneLength = 500;

    /// <summary>Gate 1: the owner's own picture descriptions for one page (one for each panel of a comic). Nothing is
    /// drawn yet and no AI is asked, so it is free. The words stay. A story that was checked must be checked again: a
    /// safety problem holds it until a new check finds nothing.</summary>
    public async Task ChangeScenesAsync(Guid bookId, int pageNumber, IReadOnlyList<string> scenes, string by, int seconds = 0, CancellationToken cancellationToken = default)
    {
        var (book, version, page) = await LoadAsync(bookId, pageNumber, cancellationToken);
        if (book.Status != BookStatus.Idea)
        {
            throw new InvalidOperationException("Picture descriptions can be changed here only while the idea waits at Gate 1.");
        }

        var before = StoryWords.Scenes(page);
        List<string> after = [.. scenes.Select(s => (s ?? "").ReplaceLineEndings(" ").Trim())];
        if (after.Count != before.Count)
        {
            throw new InvalidOperationException("The page changed while you were editing. Open it again.");
        }

        if (after.Any(s => s.Length is 0 or > MaxSceneLength))
        {
            throw new InvalidOperationException($"Each picture needs a description, up to {MaxSceneLength} characters.");
        }

        if (safety.Check(string.Join(" ", after)) is { Count: > 0 } problems)
        {
            throw new InvalidOperationException("That picture can't be used in a children's book: " + string.Join("; ", problems));
        }

        if (after.SequenceEqual(before))
        {
            return;
        }

        var next = version.CopyAsNext($"Page {pageNumber}: picture description changed by the owner");
        var changed = next.Pages.First(p => p.Number == pageNumber);
        if (ComicPageSpec.Parse(changed.Text) is { } comic)
        {
            comic = comic with { Panels = comic.Panels.Select((p, i) => p with { Scene = after[i] }).ToList() };
            changed.Text = comic.ToJson();
            changed.Subject = ColouringGenerator.Truncate(comic.Scenes(), MaxSceneLength);
        }
        else
        {
            changed.Subject = after[0];
        }

        if (next.StoryReviews.For(null) is { } review)
        {
            next.StoryReviewJson = next.StoryReviews.With(review with { PicturesChanged = true }).ToJson();
        }

        await stories.ApplyWordChecksAsync(book, next, cancellationToken, pageNumber);
        db.HumanEdits.Add(new HumanEdit
        {
            BookId = book.Id,
            BookVersionId = next.Id,
            PageId = changed.Id,
            Field = $"Page {pageNumber} picture",
            Before = string.Join("\n", before),
            After = string.Join("\n", after),
            Seconds = Math.Max(0, seconds),
            By = by,
            At = clock.GetUtcNow(),
        });
        await SaveAsync(book, version, next, cancellationToken);
    }

    /// <summary>Saves the next version, gives the book back, and lays the files out again at Gate 2.</summary>
    private async Task SaveAsync(Book book, BookVersion current, BookVersion next, CancellationToken cancellationToken)
    {
        next.Number = book.Versions.Max(v => v.Number) + 1;
        foreach (var page in next.Pages)
        {
            page.Image = current.Pages.First(p => p.Number == page.Number).Image;
        }

        db.BookVersions.Add(next);
        book.Versions.Add(next);
        var drafted = book.Status == BookStatus.DraftReady;
        if (!drafted)
        {
            book.StatusNote = RestingNote(book, next);
        }

        await db.SaveChangesAsync(cancellationToken);
        if (drafted)
        {
            // The draft stays busy until its files have the new words: nobody approves the old ones.
            await stories.LayoutAsync(book, next, cancellationToken);
            book.StatusNote = RestingNote(book, next);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>The words were not changed: says why beside the page, and lets the owner go on.</summary>
    private async Task GiveBackAsync(Guid bookId, int pageNumber, string problem, bool paid, CancellationToken cancellationToken)
    {
        db.ChangeTracker.Clear();
        var book = await stories.LoadAsync(bookId, cancellationToken);
        if (!WordImprovement.IsWorkingOn(book, pageNumber) || book.CurrentVersion is not { } version)
        {
            return;
        }

        var count = version.StoryPlan?.RewriteOf(pageNumber).Count ?? 0;
        version.RecordRewrite(new WordRewrite(pageNumber, paid ? count + 1 : count, problem));
        book.StatusNote = RestingNote(book, version);
        await db.SaveChangesAsync(cancellationToken);
        if (paid)
        {
            editor.Finish(bookId);
        }
    }

    /// <summary>The note a book has while it waits for the owner.</summary>
    private static string? RestingNote(Book book, BookVersion version) =>
        book.Status == BookStatus.Generating && StoryPartRules.Current(version.StoryParts) is { } part ? StoryPartRules.WaitingNote(part)
        : book.Status == BookStatus.DraftReady && version.Pages.Count(p => p.Flagged) is > 0 and var flagged ? $"{flagged} page(s) flagged by the checks"
        : null;

    /// <summary>What the AI safety check found in the new words, or null when they are safe.</summary>
    private async Task<string?> UnsafeAsync(Book book, BookVersion version, Page page, CancellationToken cancellationToken)
    {
        var template = await prompts.GetAsync("check.text-safety", cancellationToken);
        var answer = await editor.AskAsync(book, $"page {page.Number} words safety check", template, new Dictionary<string, string>
        {
            ["ageRange"] = book.AgeRange,
            ["text"] = StoryWords.Describe(page),
        }, await history.PeopleTextAsync(book, version, page.StoryNumber, cancellationToken), _ => [], cancellationToken);
        var review = new StoryReview().WithSafety(answer.Text, [page.Number]);
        return review.Safe == true ? null : string.Join("; ", review.SafetyIssues.DefaultIfEmpty("not safe for children"));
    }

    /// <summary>Compares the new words with the page's scene and the pages around it. What doesn't fit is a warning on
    /// the page; the scene stays, and drawing it again is the owner's own, paid choice.</summary>
    private async Task CompareAsync(Book book, BookVersion next, Page page, CancellationToken cancellationToken)
    {
        var pages = next.StoryPages(page.StoryNumber);
        var i = pages.IndexOf(page);
        var template = await prompts.GetAsync("story.page-check", cancellationToken);
        var answer = await editor.AskAsync(book, $"page {page.Number} words fit check", template, new Dictionary<string, string>
        {
            ["ageRange"] = book.AgeRange,
            ["scene"] = ComicPageSpec.Parse(page.Text)?.Scenes() ?? page.Subject,
            ["words"] = StoryWords.Describe(page),
            ["before"] = i > 0 ? StoryWords.Describe(pages[i - 1]) : "none: this is the first page",
            ["after"] = i < pages.Count - 1 ? StoryWords.Describe(pages[i + 1]) : "none: this is the last page",
        }, extra: null, _ => [], cancellationToken);
        var node = JsonNode.Parse(answer.Text) as JsonObject ?? [];
        page.Checks =
        [
            .. page.Checks,
            Result(WordImprovement.PictureCheck, node["matchesPicture"], node["pictureProblem"], "The words say what the picture shows"),
            Result(WordImprovement.LinkCheck, node["fitsAround"], node["fitProblem"], "Follows the page before and leads to the page after"),
        ];

        // The pages next to it were read again with the new words, so an older remark about them is settled.
        foreach (var neighbour in pages.Where((_, n) => Math.Abs(n - i) == 1))
        {
            neighbour.Checks = [.. neighbour.Checks.Where(c => c.Name != WordImprovement.LinkCheck)];
        }

        static PageCheck Result(string name, JsonNode? fits, JsonNode? problem, string fine)
        {
            var ok = fits is JsonValue v && v.GetValueKind() == JsonValueKind.True;
            var why = problem is JsonValue p && p.TryGetValue<string>(out var text) ? text.ReplaceLineEndings(" ").Trim() : "";
            return new PageCheck { Name = name, Passed = ok, Detail = ok ? fine : why.Length == 0 ? "Read this page with care" : why.Length > 300 ? why[..300] : why };
        }
    }

    private async Task<(Book Book, BookVersion Version, Page Page)> LoadAsync(Guid bookId, int pageNumber, CancellationToken cancellationToken)
    {
        var book = await stories.LoadAsync(bookId, cancellationToken);
        StoryReviewer.EnsureNotBusy(book);
        if (book.CurrentVersion is not { } version || version.Pages.FirstOrDefault(p => p.Number == pageNumber) is not { } page)
        {
            throw new InvalidOperationException($"The book has no page {pageNumber}.");
        }

        if (WordImprovement.NotAllowed(book, version, page) is { } reason)
        {
            throw new InvalidOperationException(reason);
        }

        // Another step (a new story, a new look, a cover picture) holds the note until it ends.
        if (book.StatusNote is BookWorkflow.NewStoryNote or BookWorkflow.NewLookNote or DraftEditor.PaintingNote)
        {
            throw new InvalidOperationException("The book is still being worked on. Wait a moment, then try again.");
        }

        return (book, version, page);
    }
}
