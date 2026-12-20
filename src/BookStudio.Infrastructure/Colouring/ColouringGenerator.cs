using System.Text.Json;
using System.Text.Json.Nodes;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Money;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Imaging;
using BookStudio.Infrastructure.Layout;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BookStudio.Infrastructure.Colouring;

/// <summary>
/// Makes colouring books: the page list and a sample page for Gate 1, every drawing after Gate 1,
/// redrawn pages after Gate 2, the automatic checks, and the print files.
/// </summary>
public sealed class ColouringGenerator(
    BookStudioDbContext db,
    AiGateway ai,
    PromptLibrary prompts,
    IFileStore files,
    ContentSafety safety,
    Branding branding,
    IOptions<BookStudioOptions> options,
    TimeProvider clock,
    ILogger<ColouringGenerator> logger)
{
    private const int ImageWidth = 1024;
    private const int ImageHeight = 1536;

    /// <summary>Gate 1 preparation: the page list and one sample drawing. The book stays an idea.</summary>
    public async Task PrepareIdeaAsync(Guid bookId, string? note, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        if (book.Status != BookStatus.Idea)
        {
            return;
        }

        try
        {
            var template = await prompts.GetAsync("colouring.page-list", cancellationToken);
            var values = new Dictionary<string, string>
            {
                ["theme"] = book.Theme,
                ["idea"] = book.Idea + (string.IsNullOrWhiteSpace(note) ? "" : $" Owner's note for this try: {note}"),
                ["ageRange"] = book.AgeRange,
                ["count"] = book.PageCount.ToString(),
            };
            var result = await ai.TextAsync(book.Id, "page list", new TextRequest(template.Key, template.Render(values), values), cancellationToken);
            var plan = ParsePageList(result.Text, book.PageCount);

            if (string.IsNullOrWhiteSpace(book.Title) && !string.IsNullOrWhiteSpace(plan.Title))
            {
                book.Title = Truncate(plan.Title, 200);
            }

            if (string.IsNullOrWhiteSpace(book.Subtitle) && !string.IsNullOrWhiteSpace(plan.Subtitle))
            {
                book.Subtitle = Truncate(plan.Subtitle, 200);
            }

            var version = new BookVersion
            {
                BookId = book.Id,
                Number = (book.Versions.Count == 0 ? 0 : book.Versions.Max(v => v.Number)) + 1,
                Notes = string.IsNullOrWhiteSpace(note) ? "Page list for Gate 1" : $"New page list: {note}",
                ManuscriptJson = result.Text,
                Pages = plan.Subjects.Select((s, i) => new Page { Number = i + 1, Subject = Truncate(s, 500) }).ToList(),
            };
            db.BookVersions.Add(version);
            book.Versions.Add(version);
            ApplySubjectChecks(version);
            await db.SaveChangesAsync(cancellationToken);

            // One sample drawing so the owner can judge the style before paying for the rest.
            await DrawPageAsync(book, version.Pages[0], note: null, cancellationToken);
            version.Pages[0].Checks = [.. version.Pages[0].Checks.Where(c => c.Name is "Safe subject" or "Not a repeat"), .. await CheckImageAsync(book, version.Pages[0], cancellationToken)];
            book.StatusNote = null;
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (SpendLimitException ex)
        {
            await NoteAsync(book, ex.Message, cancellationToken);
        }
    }

    /// <summary>After Gate 1: draws every page, checks them, redraws failures once, lays out the files,
    /// and hands the draft to Gate 2.</summary>
    public async Task GenerateAsync(Guid bookId, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        if (book.Status is BookStatus.IdeaApproved or BookStatus.ChecksFailed)
        {
            book.MoveTo(BookStatus.Generating, "Drawing the pages");
            await db.SaveChangesAsync(cancellationToken);
        }

        if (book.Status != BookStatus.Generating)
        {
            return;
        }

        var version = book.CurrentVersion ?? throw new InvalidOperationException("The book has no page list.");
        try
        {
            foreach (var page in version.Pages.OrderBy(p => p.Number).Where(p => p.ImageAssetId is null))
            {
                await DrawPageAsync(book, page, note: null, cancellationToken);
                book.StatusNote = $"Drew page {page.Number} of {version.Pages.Count}";
                await db.SaveChangesAsync(cancellationToken);
            }

            await CheckAllAsync(book, version, cancellationToken);

            // Automatic checks failed on some pages: redraw them once without bothering the owner.
            var failed = version.Pages.Where(p => p.Flagged && p.CanRedo && ImageCheckFailed(p)).ToList();
            if (failed.Count > 0)
            {
                book.MoveTo(BookStatus.ChecksFailed, $"{failed.Count} page(s) failed checks; redrawing");
                await db.SaveChangesAsync(cancellationToken);
                book.MoveTo(BookStatus.Generating, "Redrawing pages that failed checks");
                foreach (var page in failed)
                {
                    page.RedoCount++;
                    await DrawPageAsync(book, page, "Keep it simpler, with thick closed outlines and plenty of white space.", cancellationToken);
                }

                await CheckAllAsync(book, version, cancellationToken);
            }

            await LayoutAsync(book, version, cancellationToken);
            var flagged = version.Pages.Count(p => p.Flagged);
            book.MoveTo(BookStatus.DraftReady, flagged == 0 ? null : $"{flagged} page(s) flagged by the checks");
            db.Alerts.Add(new Alert { Level = AlertLevel.Info, BookId = book.Id, At = clock.GetUtcNow(), Message = $"Draft ready for review: {book.Title}" });
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (SpendLimitException ex)
        {
            await NoteAsync(book, ex.Message, cancellationToken);
        }
    }

    /// <summary>After a Gate 2 redo: makes a new version and redraws the pages the owner asked for, using their notes.</summary>
    public async Task RedoPagesAsync(Guid bookId, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        if (book.Status != BookStatus.Generating)
        {
            return;
        }

        var current = book.CurrentVersion ?? throw new InvalidOperationException("The book has no pages.");
        var requested = current.Pages.Where(p => p.RedoRequested).OrderBy(p => p.Number).ToList();
        var version = current.CopyAsNext("Redo: " + string.Join("; ", requested.Select(p => $"page {p.Number}" + (string.IsNullOrWhiteSpace(p.RedoNote) ? "" : $" ({p.RedoNote})"))));
        db.BookVersions.Add(version);
        book.Versions.Add(version);
        foreach (var old in requested)
        {
            // The old version keeps its request as a record; the new version carries the work.
            old.RedoRequested = false;
        }

        await db.SaveChangesAsync(cancellationToken);

        try
        {
            foreach (var page in version.Pages.Where(p => p.RedoRequested).ToList())
            {
                if (page.CanRedo)
                {
                    if (!string.IsNullOrWhiteSpace(page.RedoSubject))
                    {
                        page.Subject = Truncate(page.RedoSubject.Trim(), 500);
                    }

                    page.RedoCount++;
                    await DrawPageAsync(book, page, page.RedoNote, cancellationToken);
                }

                page.RedoRequested = false;
                page.RedoSubject = null;
                await db.SaveChangesAsync(cancellationToken);
            }

            await CheckAllAsync(book, version, cancellationToken);
            await LayoutAsync(book, version, cancellationToken);
            book.MoveTo(BookStatus.DraftReady, "Redrawn pages are ready");
            db.Alerts.Add(new Alert { Level = AlertLevel.Info, BookId = book.Id, At = clock.GetUtcNow(), Message = $"Redrawn pages ready: {book.Title}" });
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (SpendLimitException ex)
        {
            await NoteAsync(book, ex.Message, cancellationToken);
        }
    }

    /// <summary>Lays out the print interior, full cover, front-cover image and printable PDF for a version.</summary>
    public async Task LayoutAsync(Book book, BookVersion version, CancellationToken cancellationToken = default)
    {
        var drawings = new List<byte[]>();
        foreach (var page in version.Pages.OrderBy(p => p.Number))
        {
            var asset = page.Image ?? (page.ImageAssetId is { } id ? await db.Assets.FindAsync([id], cancellationToken) : null);
            if (asset is not null && files.Exists(asset.FilePath))
            {
                drawings.Add(await files.ReadAsync(asset.FilePath, cancellationToken));
            }
        }

        if (drawings.Count == 0)
        {
            return;
        }

        var listing = book.Listings.FirstOrDefault();
        var ordered = version.Pages.OrderBy(p => p.Number).Where(p => p.ImageAssetId is not null).ToList();
        var coverIndex = Math.Max(0, ordered.FindIndex(p => p.Number == (version.CoverPageNumber ?? 1)));
        var layoutBook = new LayoutBook(
            book.Title,
            book.Subtitle,
            string.IsNullOrWhiteSpace(book.PenName) ? options.Value.DefaultPenName : book.PenName,
            book.AgeRange,
            clock.GetUtcNow().Year,
            listing?.AiDisclosure ?? options.Value.DefaultDisclosure,
            drawings,
            string.IsNullOrWhiteSpace(version.BackCoverText) ? BackCoverText(book, drawings.Count) : version.BackCoverText,
            CoverColours.For(version.CoverColour, book.Title),
            await branding.GetLogoAsync(cancellationToken),
            Math.Min(coverIndex, drawings.Count - 1));

        var interior = ColouringBookLayout.Interior(layoutBook);
        var cover = ColouringBookLayout.Cover(layoutBook);
        var front = ColouringBookLayout.FrontCoverImage(layoutBook);
        var printable = ColouringBookLayout.Printable(layoutBook, front);

        version.InteriorPdfPath = BookFiles.Interior(book.Id, version.Number);
        version.CoverPdfPath = BookFiles.Cover(book.Id, version.Number);
        version.PrintablePdfPath = BookFiles.Printable(book.Id, version.Number);
        await files.SaveAsync(version.InteriorPdfPath, interior, cancellationToken);
        await files.SaveAsync(version.CoverPdfPath, cover, cancellationToken);
        await files.SaveAsync(BookFiles.FrontCover(book.Id, version.Number), front, cancellationToken);
        await files.SaveAsync(version.PrintablePdfPath, printable, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    public static string BackCoverText(Book book, int drawings) =>
        $"{drawings} original pictures about {book.Theme}, each on its own page with a blank back. " +
        "Thick, clear outlines and big spaces make colouring easy and fun.";

    private async Task DrawPageAsync(Book book, Page page, string? note, CancellationToken cancellationToken)
    {
        var template = await prompts.GetAsync("colouring.line-art", cancellationToken);
        var values = new Dictionary<string, string>
        {
            ["ageRange"] = book.AgeRange,
            ["subject"] = page.Subject,
            ["note"] = string.IsNullOrWhiteSpace(note) ? "" : $"Change from the last try: {note}",
        };
        var request = new ImageRequest(template.Key, template.Render(values).Trim(), ImageWidth, ImageHeight, ImageQuality.Medium);
        var result = await ai.ImageAsync(book.Id, $"line art page {page.Number}", request, cancellationToken);

        var asset = new Asset
        {
            BookId = book.Id,
            Kind = AssetKind.LineArt,
            Prompt = request.Prompt,
            PromptKey = template.Key,
            PromptVersion = template.Version,
            Model = result.Model,
            Seed = result.Seed,
            Dpi = PrintSpec.Dpi,
            CreatedAt = clock.GetUtcNow(),
        };
        await files.SaveAsync(BookFiles.Raw(book.Id, asset.Id), result.Png, cancellationToken);
        var cleaned = LineArtProcessor.Clean(result.Png);
        asset.Width = cleaned.Width;
        asset.Height = cleaned.Height;
        asset.FilePath = BookFiles.Page(book.Id, asset.Id);
        await files.SaveAsync(asset.FilePath, cleaned.ToPng(PrintSpec.Dpi), cancellationToken);

        db.Assets.Add(asset);
        page.Image = asset;
        page.ImageAssetId = asset.Id;
        page.Checks = [];
        logger.LogInformation("Drew page {Page} of book {BookId}", page.Number, book.Id);
    }

    private async Task CheckAllAsync(Book book, BookVersion version, CancellationToken cancellationToken)
    {
        ApplySubjectChecks(version);
        foreach (var page in version.Pages.Where(p => p.ImageAssetId is not null))
        {
            var subjectChecks = page.Checks.Where(c => c.Name is "Safe subject" or "Not a repeat").ToList();
            page.Checks = [.. subjectChecks, .. await CheckImageAsync(book, page, cancellationToken)];
        }

        // Book-level text: the title and subtitle must be safe too.
        var titleProblems = safety.Check($"{book.Title} {book.Subtitle}");
        if (titleProblems.Count > 0)
        {
            db.Alerts.Add(new Alert { Level = AlertLevel.Warning, BookId = book.Id, At = clock.GetUtcNow(), Message = $"Check the title of \"{book.Title}\": {string.Join("; ", titleProblems)}" });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<List<PageCheck>> CheckImageAsync(Book book, Page page, CancellationToken cancellationToken)
    {
        var asset = page.Image ?? await db.Assets.FindAsync([page.ImageAssetId!.Value], cancellationToken);
        if (asset is null || !files.Exists(asset.FilePath))
        {
            return [new PageCheck { Name = "Drawing", Passed = false, Detail = "The drawing file is missing" }];
        }

        var bytes = await files.ReadAsync(asset.FilePath, cancellationToken);
        var checks = PageChecker.CheckImage(GreyBitmap.FromImageBytes(bytes), book.AgeRange);

        var template = await prompts.GetAsync("colouring.vision-check", cancellationToken);
        var values = new Dictionary<string, string> { ["ageRange"] = book.AgeRange, ["subject"] = page.Subject };
        // The vision model gets a smaller copy: cheaper, and enough to judge the picture.
        var preview = GreyBitmap.FromImageBytes(bytes);
        var small = preview.Resize(preview.Width / 3, preview.Height / 3).ToPng(100);
        var vision = await ai.VisionAsync(book.Id, $"vision check page {page.Number}", new VisionRequest(template.Key, template.Render(values), small), cancellationToken);
        checks.Add(new PageCheck { Name = "Vision check", Passed = vision.Passed, Detail = Truncate(vision.Notes, 300) });
        return checks;
    }

    private void ApplySubjectChecks(BookVersion version)
    {
        var pages = version.Pages.OrderBy(p => p.Number).ToList();
        var duplicates = ContentSafety.DuplicateIndexes(pages.Select(p => p.Subject).ToList()).ToHashSet();
        for (var i = 0; i < pages.Count; i++)
        {
            var others = pages[i].Checks.Where(c => c.Name is not ("Safe subject" or "Not a repeat"));
            pages[i].Checks =
            [
                PageChecker.CheckSubject(safety, pages[i].Subject),
                new PageCheck { Name = "Not a repeat", Passed = !duplicates.Contains(i), Detail = duplicates.Contains(i) ? "Same subject as an earlier page" : "Different from other pages" },
                .. others,
            ];
        }
    }

    private static bool ImageCheckFailed(Page page) =>
        page.Checks.Any(c => !c.Passed && c.Name is not ("Safe subject" or "Not a repeat"));

    private async Task NoteAsync(Book book, string message, CancellationToken cancellationToken)
    {
        // The spending guard stopped a call. Nothing more is spent; the owner sees why on the book.
        db.ChangeTracker.Clear();
        var fresh = await db.Books.FirstAsync(b => b.Id == book.Id, cancellationToken);
        fresh.StatusNote = "Waiting: " + message;
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<Book> LoadAsync(Guid bookId, CancellationToken cancellationToken) =>
        await db.Books
            .Include(b => b.Versions).ThenInclude(v => v.Pages).ThenInclude(p => p.Image)
            .Include(b => b.Listings)
            .AsSplitQuery()
            .FirstOrDefaultAsync(b => b.Id == bookId, cancellationToken)
        ?? throw new InvalidOperationException($"Book {bookId} not found.");

    internal static (string? Title, string? Subtitle, List<string> Subjects) ParsePageList(string json, int count)
    {
        var node = JsonNode.Parse(json) ?? throw new JsonException("Empty page list.");
        var subjects = (node["pages"] as JsonArray ?? [])
            .Select(p => p is JsonObject o ? o["subject"]?.GetValue<string>() : p?.GetValue<string>())
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s!.Trim())
            .Take(count)
            .ToList();
        if (subjects.Count == 0)
        {
            throw new JsonException("The page list has no pages.");
        }

        return (node["title"]?.GetValue<string>(), node["subtitle"]?.GetValue<string>(), subjects);
    }

    private static string Truncate(string text, int length) => text.Length <= length ? text : text[..length];
}
