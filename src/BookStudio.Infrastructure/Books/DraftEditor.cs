using BookStudio.Core.Activities;
using BookStudio.Core.Books;
using BookStudio.Core.Comics;
using BookStudio.Core.Common;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Imaging;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Books;

/// <summary>The owner's edits to a draft at Gate 2: a new prompt for one page, their own drawing for a page,
/// and the cover (title, back text, colour, which picture). Changes to the contents make a new version, so
/// old versions are never overwritten, and every change is logged as a <see cref="HumanEdit"/>.</summary>
public sealed class DraftEditor(
    BookStudioDbContext db,
    BookWorkflow workflow,
    ColouringGenerator generator,
    BookStudio.Infrastructure.Stories.StoryGenerator stories,
    ContentSafety safety,
    IFileStore files,
    BookStudio.Infrastructure.Settings.BookDefaultsStore defaults,
    Hangfire.IBackgroundJobClient jobs,
    BookStudio.Infrastructure.Settings.AppSettings settings,
    TimeProvider clock)
{
    public const int MaxUploadBytes = 15 * 1024 * 1024;

    /// <summary>Asks for one page to be redrawn with the owner's prompt, and optionally a new description of
    /// what it shows. With <paramref name="now"/>, the redraw starts at once (with any other marked pages).</summary>
    public async Task RedrawPageAsync(Guid bookId, int pageNumber, string? subject, string prompt, bool now, string by, int seconds, CancellationToken cancellationToken = default)
    {
        var (book, version) = await LoadDraftAsync(bookId, cancellationToken);
        var page = PageOf(version, pageNumber);
        prompt = prompt.Trim();
        subject = string.IsNullOrWhiteSpace(subject) ? null : subject.Trim();
        if (subject == page.Subject)
        {
            subject = null;
        }

        if (prompt.Length == 0 && subject is null)
        {
            throw new InvalidOperationException("Write what should change on this page, so the redraw can follow it.");
        }

        var maxRedos = (await settings.GetSpendLimitsAsync(cancellationToken)).RedosPerPage;
        if (!page.CanRedo(maxRedos))
        {
            throw new InvalidOperationException(page.Locked
                ? "This page is locked. Unlock it to redraw it."
                : $"Page {page.Number} was already redrawn {maxRedos} times. Upload your own drawing, keep it, or reject the book.");
        }

        if (subject is not null && safety.Check(subject) is { Count: > 0 } problems)
        {
            throw new InvalidOperationException("That description can't be used in a children's book: " + string.Join("; ", problems));
        }

        if (prompt.Length > 0 && safety.Check(prompt) is { Count: > 0 } promptProblems)
        {
            throw new InvalidOperationException("That prompt can't be used in a children's book: " + string.Join("; ", promptProblems));
        }

        page.RedoRequested = true;
        page.RedoNote = prompt.Length > 0 ? Truncate(prompt, 1000) : "Draw the new description";
        page.RedoSubject = subject is null ? null : Truncate(subject, 500);
        if (subject is not null)
        {
            Edit(book, version, page, $"Page {page.Number} subject", page.Subject, subject, by, seconds);
        }

        if (prompt.Length > 0)
        {
            Edit(book, version, page, $"Page {page.Number} prompt", "", prompt, by, seconds);
        }

        await db.SaveChangesAsync(cancellationToken);
        if (now)
        {
            await workflow.RedoDraftAsync(bookId, by, cancellationToken);
        }
    }

    /// <summary>Asks for one small picture of a learning page to be drawn again (paid; it uses one of the page's redraws). It then goes on
    /// every page that shows it. <paramref name="word"/> is the picture's word.</summary>
    public async Task RedrawSmallPictureAsync(Guid bookId, int pageNumber, string word, string prompt, bool now, string by, int seconds, CancellationToken cancellationToken = default)
    {
        var (book, version) = await LoadDraftAsync(bookId, cancellationToken);
        var page = PageOf(version, pageNumber);
        PictureOf(version, page, word);
        var maxRedos = (await settings.GetSpendLimitsAsync(cancellationToken)).RedosPerPage;
        if (!page.CanRedo(maxRedos))
        {
            throw new InvalidOperationException(page.Locked
                ? "This page is locked. Unlock it to redraw its picture."
                : $"Page {page.Number} already used its {maxRedos} redraws. Upload your own picture, keep it, or reject the book.");
        }

        prompt = prompt.Trim();
        if (prompt.Length > 0 && safety.Check(prompt) is { Count: > 0 } problems)
        {
            throw new InvalidOperationException("That prompt can't be used in a children's book: " + string.Join("; ", problems));
        }

        page.RedoRequested = true;
        page.RedoNote = prompt.Length > 0 ? Truncate(prompt, 1000) : "Draw it again, clearer and simpler";
        page.RedoSubject = word;
        Edit(book, version, page, $"Page {page.Number} prompt", "", $"{word}: {page.RedoNote}", by, seconds);
        await db.SaveChangesAsync(cancellationToken);
        if (now)
        {
            await workflow.RedoDraftAsync(bookId, by, cancellationToken);
        }
    }

    /// <summary>Puts the owner's own small picture for one word on every page of a learning book that shows it, in a new version. Returns a
    /// sentence about the locked pages that keep the old picture, or null.</summary>
    public async Task<string?> ReplaceSmallPictureAsync(Guid bookId, int pageNumber, string word, byte[] image, string by, int seconds, CancellationToken cancellationToken = default)
    {
        if (image.Length == 0 || image.Length > MaxUploadBytes)
        {
            throw new InvalidOperationException("Use a PNG or JPEG of up to 15 MB.");
        }

        GreyBitmap cleaned;
        try
        {
            cleaned = LineArtProcessor.Clean(image);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not InvalidOperationException)
        {
            throw new InvalidOperationException("That file could not be read as a picture. Use a PNG or JPEG.");
        }

        var (book, current) = await LoadDraftAsync(bookId, cancellationToken);
        if (PageOf(current, pageNumber).Locked)
        {
            throw new InvalidOperationException("This page is locked. Unlock it to change its picture.");
        }

        PictureOf(current, PageOf(current, pageNumber), word);
        var version = NextVersion(book, current, $"The owner's own picture for \"{word}\"");
        var page = PageOf(version, pageNumber);
        var before = page.ImageAssetId?.ToString() ?? "";
        page.RedoRequested = false;
        page.RedoSubject = null;
        var locked = await generator.UseOwnSmallPictureAsync(book, version, PictureOf(version, page, word), image, cleaned, cancellationToken);
        Edit(book, version, page, $"Page {page.Number} drawing", before, $"Own picture for \"{word}\"", by, seconds);
        await db.SaveChangesAsync(cancellationToken);
        await LayoutAsync(book, version, cancellationToken);
        return ColouringGenerator.LockedNote(locked);
    }

    /// <summary>The place of a word's picture on a learning page.</summary>
    private static int PictureOf(BookVersion version, Page page, string word)
    {
        var words = ColouringGenerator.StickerNames(version);
        return (ActivitySpec.Parse(page.Text)?.Pictures ?? []).Where(p => p < words.Count && words[p] == word).Select(p => (int?)p).FirstOrDefault()
            ?? throw new InvalidOperationException($"Page {page.Number} has no picture for \"{word}\".");
    }

    /// <summary>The words whose small pictures are on a learning page, or none on other pages.</summary>
    public static IReadOnlyList<string> SmallPictureWords(BookVersion version, Page page)
    {
        var words = ColouringGenerator.StickerNames(version);
        return [.. (ActivitySpec.Parse(page.Text)?.Pictures ?? []).Where(p => p < words.Count).Select(p => words[p])];
    }

    /// <summary>Puts the owner's own drawing on a page. It is cleaned up like an AI drawing, checked, and
    /// saved in a new version; the print files are laid out again.</summary>
    public async Task ReplaceDrawingAsync(Guid bookId, int pageNumber, byte[] image, string by, int seconds, CancellationToken cancellationToken = default)
    {
        if (image.Length == 0 || image.Length > MaxUploadBytes)
        {
            throw new InvalidOperationException("Use a PNG or JPEG of up to 15 MB.");
        }

        if (await db.Books.AnyAsync(b => b.Id == bookId && (b.Type == BookType.PictureStory || b.Type == BookType.StoryCollection || b.Type == BookType.Comic), cancellationToken))
        {
            await ReplaceStoryPictureAsync(bookId, pageNumber, image, by, seconds, cancellationToken);
            return;
        }

        GreyBitmap cleaned;
        var example = false;
        try
        {
            example = await db.Books.AnyAsync(b => b.Id == bookId && b.Type == BookType.ColourByExample, cancellationToken);
            cleaned = example ? ColourTrace.Lines(image) : LineArtProcessor.Clean(image);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not InvalidOperationException)
        {
            throw new InvalidOperationException("That file could not be read as a picture. Use a PNG or JPEG.");
        }

        if (example && !ColourTrace.HasColour(image))
        {
            throw new InvalidOperationException("Upload the finished colour picture, with black outlines. The app makes the page to colour from it.");
        }

        var (book, current) = await LoadDraftAsync(bookId, cancellationToken);
        PageOf(current, pageNumber);
        var version = NextVersion(book, current, $"Page {pageNumber}: the owner's own drawing");
        var page = PageOf(version, pageNumber);
        var activity = book.Type == BookType.Activity ? ActivitySpec.Parse(page.Text) : null;

        var asset = new Asset
        {
            BookId = book.Id,
            Kind = AssetKind.LineArt,
            Prompt = "Drawing uploaded by the owner",
            Model = "owner upload",
            Origin = AssetOrigins.Upload,
            Width = cleaned.Width,
            Height = cleaned.Height,
            Dpi = PrintSpec.Dpi,
            CreatedAt = clock.GetUtcNow(),
        };
        await files.SaveAsync(BookFiles.Raw(book.Id, asset.Id), image, cancellationToken);
        asset.FilePath = BookFiles.Page(book.Id, asset.Id);
        await files.SaveAsync(asset.FilePath, cleaned.ToPng(PrintSpec.Dpi), cancellationToken);
        db.Assets.Add(asset);

        var before = page.ImageAssetId?.ToString() ?? "";
        page.RedoRequested = false;
        page.RedoSubject = null;
        var keep = page.Checks.Where(c => c.Name is "Safe subject" or "Not a repeat").Concat(example ? PageChecker.CheckExample(image, cleaned, book.AgeRange) : PageChecker.CheckImage(cleaned, book.AgeRange)).ToList();
        if (activity is not null && ActivityRules.NeedsPicture(activity.Kind))
        {
            // The owner's drawing becomes the picture the puzzle is built on (dots, differences, numbers…).
            await generator.RebuildActivityPageAsync(book, page, (asset, cleaned), newSeed: false, keep, AssetOrigins.Upload, cancellationToken);
        }
        else
        {
            page.Image = asset;
            page.ImageAssetId = asset.Id;
            page.Checks = keep;
            if (activity is not null)
            {
                // The owner's own puzzle page: the app's answer no longer fits it.
                page.Text = (activity with { AnswerAssetId = null, Works = true, Proof = "Your own page." }).ToJson();
                page.Checks = [.. page.Checks.Where(c => c.Name is "Safe subject" or "Not a repeat")];
            }
        }

        Edit(book, version, page, $"Page {page.Number} drawing", before, $"Own drawing {asset.Id}", by, seconds);
        await db.SaveChangesAsync(cancellationToken);

        await LayoutAsync(book, version, cancellationToken);
    }

    /// <summary>Changes the words printed with one drawing: its name (the page heading) and its "Did you know?"
    /// fact. Empty leaves it out. Saved in a new version, and the files are laid out again.</summary>
    public async Task SavePageWordsAsync(Guid bookId, int pageNumber, string? name, string? fact, string by, int seconds, CancellationToken cancellationToken = default)
    {
        name = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        fact = string.IsNullOrWhiteSpace(fact) ? null : fact.Trim();
        if (name?.Length > Page.MaxNameLength || fact?.Length > Page.MaxFactLength)
        {
            throw new InvalidOperationException($"The page name can be up to {Page.MaxNameLength} characters and the fact up to {Page.MaxFactLength}.");
        }

        if (safety.Check($"{name} {fact}") is { Count: > 0 } problems)
        {
            throw new InvalidOperationException("That text can't be used in a children's book: " + string.Join("; ", problems));
        }

        var (book, current) = await LoadDraftAsync(bookId, cancellationToken);
        var old = PageOf(current, pageNumber);
        if (old.Name == name && old.Fact == fact)
        {
            return;
        }

        var version = NextVersion(book, current, $"Page {pageNumber}: words changed by the owner");
        var page = PageOf(version, pageNumber);
        if (page.Name != name)
        {
            Edit(book, version, page, $"Page {page.Number} name", page.Name ?? "", name ?? "", by, seconds);
            page.Name = name;
        }

        if (page.Fact != fact)
        {
            Edit(book, version, page, $"Page {page.Number} fact", page.Fact ?? "", fact ?? "", by, seconds);
            page.Fact = fact;
        }

        page.Checks = [PageChecker.CheckSubject(safety, ColouringGenerator.PageWords(page)), .. page.Checks.Where(c => c.Name != "Safe subject")];
        await db.SaveChangesAsync(cancellationToken);
        await LayoutAsync(book, version, cancellationToken);
    }

    /// <summary>Asks for one more colour cover picture, with the owner's wish (may be empty). It is painted by
    /// the worker and offered in the cover editor; the cover only changes when the owner picks it.</summary>
    public async Task RequestCoverOptionAsync(Guid bookId, string? wish, string by, int seconds, CancellationToken cancellationToken = default)
    {
        wish = string.IsNullOrWhiteSpace(wish) ? null : wish.Trim();
        if (wish?.Length > 500)
        {
            throw new InvalidOperationException("Keep the wish for the cover to 500 characters.");
        }

        if (wish is not null && safety.Check(wish) is { Count: > 0 } problems)
        {
            throw new InvalidOperationException("That wish can't be used in a children's book: " + string.Join("; ", problems));
        }

        var (book, version) = await LoadDraftAsync(bookId, cancellationToken);
        var made = await db.Assets.CountAsync(a => a.BookId == book.Id && a.Kind == AssetKind.Cover, cancellationToken);
        if (made >= 1 + CoverRules.MaxExtraCoverPictures)
        {
            throw new InvalidOperationException($"This book already has {made} cover pictures, the most allowed. Pick one of them, or a page drawing.");
        }

        if (CoverOptionPending(book))
        {
            throw new InvalidOperationException("A cover picture is already being painted. Wait for it first.");
        }

        Edit(book, version, null, "Cover picture wish", "", wish ?? "(another option)", by, seconds);
        book.StatusNote = PaintingNote;
        await db.SaveChangesAsync(cancellationToken);
        Hangfire.BackgroundJobClientExtensions.Enqueue<BookStudio.Infrastructure.Jobs.BookJobs>(jobs, j => j.DrawCoverOption(bookId, wish));
    }

    public const string PaintingNote = "Painting a new cover option…";

    public static bool CoverOptionPending(Book book) => book.StatusNote == PaintingNote;

    /// <summary>Saves the owner's cover changes and lays the files out again. Title and subtitle belong to
    /// the book; the colour, cover picture and back text belong to a new version.</summary>
    public async Task SaveCoverAsync(Guid bookId, CoverEdit edit, string by, int seconds, CancellationToken cancellationToken = default)
    {
        var (book, current) = await LoadDraftAsync(bookId, cancellationToken);
        var title = edit.Title.Trim();
        var subtitle = string.IsNullOrWhiteSpace(edit.Subtitle) ? null : edit.Subtitle.Trim();
        var back = string.IsNullOrWhiteSpace(edit.BackCoverText) ? null : edit.BackCoverText.Trim();
        if (title.Length is 0 or > 200 || subtitle?.Length > 200 || back?.Length > 1000)
        {
            throw new InvalidOperationException("The title needs 1 to 200 characters, the subtitle up to 200 and the back text up to 1,000.");
        }

        string? helps = null;
        if (edit.HelpsKids is not null)
        {
            var lines = edit.HelpsKids.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length > 6 || lines.Any(l => l.Length > 80))
            {
                throw new InvalidOperationException("The back cover checklist can have up to 6 lines of up to 80 characters.");
            }

            helps = string.Join('\n', lines);
        }

        var printable = edit.Printable?.Clean();
        if (printable?.Problem() is { } tooLong)
        {
            throw new InvalidOperationException(tooLong);
        }

        if (safety.Check($"{title} {subtitle} {back} {helps} {(printable is null ? "" : string.Join(" ", printable.All.Select(w => w.Text)))}") is { Count: > 0 } problems)
        {
            throw new InvalidOperationException("That text can't be used in a children's book: " + string.Join("; ", problems));
        }

        Guid? art = null;
        if (edit.CoverPageNumber == BookVersion.CoverArtPage)
        {
            art = edit.CoverArtId ?? current.CoverArtAssetId;
            var asset = art is { } artId ? await db.Assets.AsNoTracking().FirstOrDefaultAsync(a => a.Id == artId && a.BookId == book.Id && a.Kind == AssetKind.Cover, cancellationToken) : null;
            if (asset is null)
            {
                throw new InvalidOperationException("Pick one of the book's cover pictures or pages.");
            }

            if (asset.CheckPassed == false)
            {
                throw new InvalidOperationException("That cover picture failed its check, so it can't go on the cover.");
            }
        }
        else if (current.Pages.All(p => p.Number != edit.CoverPageNumber))
        {
            throw new InvalidOperationException("Pick one of the book's pages for the cover.");
        }

        var colour = CoverColours.All.Any(c => c.Hex == edit.CoverColour) ? edit.CoverColour : null;
        var currentBack = current.BackCoverText ?? (await defaults.GetAsync(cancellationToken)).BackCoverText(current.Pages.Count, book.Theme, book.AgeRange);
        var artChanged = art is not null && art != current.CoverArtAssetId;
        var versionChanged = edit.CoverPageNumber != CoverNumber(current)
            || artChanged
            || colour != CoverColours.For(current.CoverColour, book.Title)
            || (back is not null && back != currentBack)
            || (helps is not null && helps != (current.HelpsKids ?? ""))
            || (printable is not null && printable != current.PrintableWords);

        var version = versionChanged ? NextVersion(book, current, "Cover changed by the owner") : current;
        if (title != book.Title)
        {
            Edit(book, version, null, "Title", book.Title, title, by, seconds);
            foreach (var listing in book.Listings.Where(l => l.Title == book.Title))
            {
                listing.Title = title; // An updated book keeps its listing, so the two must not drift apart.
            }

            book.Title = title;
        }

        if (subtitle != book.Subtitle)
        {
            Edit(book, version, null, "Subtitle", book.Subtitle ?? "", subtitle ?? "", by, seconds);
            book.Subtitle = subtitle;
        }

        if (versionChanged)
        {
            if (edit.CoverPageNumber != CoverNumber(current) || artChanged)
            {
                Edit(book, version, null, "Cover picture", $"page {CoverNumber(current)}", $"page {edit.CoverPageNumber}", by, seconds);
            }

            if (colour != CoverColours.For(current.CoverColour, book.Title))
            {
                Edit(book, version, null, "Cover colour", current.CoverColour ?? "", colour ?? "", by, seconds);
            }

            if (back is not null && back != currentBack)
            {
                Edit(book, version, null, "Back cover text", currentBack, back, by, seconds);
                version.BackCoverText = back;
            }

            if (helps is not null && helps != (current.HelpsKids ?? ""))
            {
                Edit(book, version, null, "Back cover checklist", current.HelpsKids ?? "", helps, by, seconds);
                version.HelpsKids = helps.Length == 0 ? null : helps;
            }

            if (printable is not null)
            {
                foreach (var ((name, before), (_, after)) in current.PrintableWords.All.Zip(printable.All).Where(w => w.First.Text != w.Second.Text))
                {
                    Edit(book, version, null, name, before ?? "", after ?? "", by, seconds);
                }

                version.PrintableWordsJson = printable.ToJson();
            }

            version.CoverPageNumber = edit.CoverPageNumber;
            if (art is not null)
            {
                version.CoverArtAssetId = art;
            }
            version.CoverColour = colour ?? version.CoverColour;
        }

        await db.SaveChangesAsync(cancellationToken);
        await LayoutAsync(book, version, cancellationToken);
    }

    /// <summary>Every drawing a page number has had in this book's versions, newest first, with why it was made.
    /// Can be read at any status; only Gate 2 can use one (<see cref="UseEarlierDrawingAsync"/>).</summary>
    public async Task<List<PageDrawing>> PageHistoryAsync(Guid bookId, int pageNumber, CancellationToken cancellationToken = default)
    {
        var pages = await db.Pages.AsNoTracking()
            .Where(p => p.Number == pageNumber && p.ImageAssetId != null && db.BookVersions.Any(v => v.Id == p.BookVersionId && v.BookId == bookId))
            .Include(p => p.Image)
            .ToListAsync(cancellationToken);
        var versions = await db.BookVersions.AsNoTracking().Where(v => v.BookId == bookId)
            .ToDictionaryAsync(v => v.Id, v => v.Number, cancellationToken);
        var current = versions.Count == 0 ? (Guid?)null : versions.MaxBy(v => v.Value).Key;
        var currentAsset = pages.FirstOrDefault(p => p.BookVersionId == current)?.ImageAssetId;
        var drawings = pages
            .Where(p => p.Image is not null)
            .GroupBy(p => p.ImageAssetId!.Value)
            .Select(g =>
            {
                var latest = g.MaxBy(p => versions.GetValueOrDefault(p.BookVersionId))!;
                return new PageDrawing(latest.Image!, AssetOrigins.Describe(latest.Image!), latest.Subject, latest.Checks, g.Key == currentAsset);
            })
            .ToList();

        // Pictures an automatic redraw replaced are on no page; the picture that replaced them remembers them.
        for (var i = 0; i < drawings.Count; i++)
        {
            if (drawings[i].Asset.Generation?.Replaced is { } replaced && drawings.All(d => d.Asset.Id != replaced.AssetId)
                && await db.Assets.AsNoTracking().FirstOrDefaultAsync(a => a.Id == replaced.AssetId && a.BookId == bookId, cancellationToken) is { } old)
            {
                drawings.Add(new PageDrawing(old, AssetOrigins.Describe(old), drawings[i].Subject, replaced.Checks, false, replaced.Text));
            }
        }

        return [.. drawings.OrderByDescending(d => d.Asset.CreatedAt)];
    }

    /// <summary>Puts an earlier drawing of the page back, free: no AI call, no redraw used. It makes a new version
    /// with the drawing's old check results, logs a <see cref="HumanEdit"/> and lays out the files again.</summary>
    public async Task UseEarlierDrawingAsync(Guid bookId, int pageNumber, Guid assetId, string by, int seconds, CancellationToken cancellationToken = default)
    {
        var history = await PageHistoryAsync(bookId, pageNumber, cancellationToken);
        var chosen = history.FirstOrDefault(d => d.Asset.Id == assetId)
            ?? throw new InvalidOperationException("That drawing doesn't belong to this page.");
        if (chosen.Current)
        {
            return;
        }

        var (book, current) = await LoadDraftAsync(bookId, cancellationToken);
        if (PageOf(current, pageNumber).Locked)
        {
            throw new InvalidOperationException("This page is locked. Unlock it to change its drawing.");
        }

        var version = NextVersion(book, current, $"Page {pageNumber}: an earlier drawing brought back");
        var page = PageOf(version, pageNumber);
        var before = page.ImageAssetId?.ToString() ?? "";
        var asset = await db.Assets.FirstAsync(a => a.Id == assetId, cancellationToken);
        if (book.Type == BookType.Activity)
        {
            // An activity page's answer and proof belong to its puzzle picture: bring them back with it.
            var earlierText = await db.Pages.AsNoTracking()
                .Where(p => p.ImageAssetId == assetId && db.BookVersions.Any(v => v.Id == p.BookVersionId && v.BookId == bookId))
                .Select(p => p.Text).FirstOrDefaultAsync(cancellationToken) ?? chosen.Text;
            if (earlierText is not null)
            {
                page.Text = earlierText;
            }
        }

        page.Image = asset;
        page.ImageAssetId = asset.Id;
        page.RedoRequested = false;
        page.RedoSubject = null;
        page.Checks = [.. page.Checks.Where(c => c.Name is "Safe subject" or "Not a repeat"),
            .. chosen.Checks.Where(c => c.Name is not ("Safe subject" or "Not a repeat" or BookStudio.Core.Stories.WordImprovement.PictureCheck or BookStudio.Core.Stories.WordImprovement.LinkCheck)).Select(c => c with { })];
        Edit(book, version, page, $"Page {page.Number} drawing", before, $"Earlier drawing {asset.Id}", by, seconds);
        await db.SaveChangesAsync(cancellationToken);
        await LayoutAsync(book, version, cancellationToken);
    }

    /// <summary>Makes a new puzzle on an activity page, free and at once: no AI call and no redraw used. A picture
    /// activity keeps its drawing and gets new changes or numbers where it has them. Saved in a new version.</summary>
    public async Task NewPuzzleAsync(Guid bookId, int pageNumber, string by, int seconds, CancellationToken cancellationToken = default)
    {
        var (book, current) = await LoadDraftAsync(bookId, cancellationToken);
        var old = PageOf(current, pageNumber);
        if (book.Type != BookType.Activity || ActivitySpec.Parse(old.Text) is not { } spec)
        {
            throw new InvalidOperationException("Only activity pages can get a new puzzle.");
        }

        if (old.Locked)
        {
            throw new InvalidOperationException("This page is locked. Unlock it to change its puzzle.");
        }

        var version = NextVersion(book, current, $"Page {pageNumber}: a new {ActivityRules.Label(spec.Kind).ToLowerInvariant()}");
        var page = PageOf(version, pageNumber);
        var before = page.ImageAssetId?.ToString() ?? "";
        await generator.RebuildActivityPageAsync(book, page, null, newSeed: true, page.Checks, AssetOrigins.Owner, cancellationToken);
        Edit(book, version, page, $"Page {page.Number} puzzle", before, $"New puzzle {page.ImageAssetId}", by, seconds);
        await db.SaveChangesAsync(cancellationToken);
        await LayoutAsync(book, version, cancellationToken);
    }

    /// <summary>Marks several pages for a redraw with one note and starts one redraw job. Locked pages and pages
    /// with no redraws left are skipped and named. A flagged page with no note uses its failed check as the note.</summary>
    public async Task<GroupRedraw> RedrawPagesAsync(Guid bookId, IReadOnlyCollection<int> pageNumbers, string? note, string by, int seconds, CancellationToken cancellationToken = default)
    {
        note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (note is not null && safety.Check(note) is { Count: > 0 } problems)
        {
            throw new InvalidOperationException("That note can't be used in a children's book: " + string.Join("; ", problems));
        }

        var (book, version) = await LoadDraftAsync(bookId, cancellationToken);
        var maxRedos = (await settings.GetSpendLimitsAsync(cancellationToken)).RedosPerPage;
        var marked = new List<int>();
        var skipped = new List<string>();
        foreach (var number in pageNumbers.Distinct().Order())
        {
            var page = PageOf(version, number);
            if (page.Locked)
            {
                skipped.Add($"page {number} (locked)");
                continue;
            }

            if (!page.CanRedo(maxRedos))
            {
                skipped.Add($"page {number} (no redraws left)");
                continue;
            }

            var failed = page.Checks.Where(c => !c.Passed).Select(c => c.Detail ?? c.Name).ToList();
            page.RedoRequested = true;
            page.RedoNote = Truncate(note ?? (failed.Count > 0 ? "Fix: " + string.Join("; ", failed) : "Draw it again, clearer and simpler"), 1000);
            Edit(book, version, page, $"Page {page.Number} prompt", "", page.RedoNote, by, seconds / Math.Max(1, pageNumbers.Count));
            marked.Add(number);
        }

        await db.SaveChangesAsync(cancellationToken);
        if (marked.Count > 0)
        {
            await workflow.RedoDraftAsync(bookId, by, cancellationToken);
        }

        return new GroupRedraw(marked, skipped);
    }

    /// <summary>Locks or unlocks several pages at once. Locking doesn't change the contents, so no new version.</summary>
    public async Task LockPagesAsync(Guid bookId, IReadOnlyCollection<int> pageNumbers, bool locked, CancellationToken cancellationToken = default)
    {
        var (_, version) = await LoadDraftAsync(bookId, cancellationToken);
        foreach (var number in pageNumbers.Distinct())
        {
            PageOf(version, number).Locked = locked;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>The owner accepts a failed automatic check on a page, with a note. The contents don't change, so no
    /// new version; the decision is logged as a <see cref="HumanEdit"/>. Children's-safety checks can't be accepted.</summary>
    public async Task OverrideCheckAsync(Guid bookId, int pageNumber, string checkName, string note, string by, int seconds, CancellationToken cancellationToken = default)
    {
        note = note.Trim();
        if (note.Length == 0)
        {
            throw new InvalidOperationException("Say in a few words why the page is fine as it is.");
        }

        var (book, version) = await LoadDraftAsync(bookId, cancellationToken);
        var page = PageOf(version, pageNumber);
        var check = page.Checks.FirstOrDefault(c => c.Name == checkName && !c.Passed)
            ?? throw new InvalidOperationException("That check didn't fail on this page.");
        if (!check.CanOverride)
        {
            throw new InvalidOperationException("Children's-safety checks can't be accepted. Redraw the page instead.");
        }

        if (check.Overridden)
        {
            return;
        }

        var checks = page.Checks.Select(c => c with { }).ToList();
        var copy = checks.First(c => c.Name == checkName && !c.Passed);
        copy.Overridden = true;
        copy.OverrideNote = Truncate(note, 300);
        page.Checks = checks;
        Edit(book, version, page, $"Check accepted: {checkName}", check.Detail ?? "Failed", copy.OverrideNote, by, seconds);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Lays out the current draft's files again, for example after a new logo was uploaded.</summary>
    public async Task RebuildFilesAsync(Guid bookId, CancellationToken cancellationToken = default)
    {
        var (book, version) = await LoadDraftAsync(bookId, cancellationToken);
        await LayoutAsync(book, version, cancellationToken);
    }

    /// <summary>Picture stories: changes the words printed on one page. A new version holds them, the change is a
    /// human edit, the words are checked again (safety, length for the age, heroes), and the files are laid out
    /// again. No AI call.</summary>
    public async Task EditStoryTextAsync(Guid bookId, int pageNumber, string text, string by, int seconds, CancellationToken cancellationToken = default)
    {
        text = (text ?? "").Replace("\r", "", StringComparison.Ordinal).Trim();
        var longest = await db.Books.AnyAsync(b => b.Id == bookId && b.Type == BookType.StoryCollection, cancellationToken) ? StoryCollectionWorkflow.MaxPageTextLength : 600;
        if (text.Length == 0 || text.Length > longest)
        {
            throw new InvalidOperationException($"A story page needs some words, up to {longest:N0} characters.");
        }

        if (safety.Check(text) is { Count: > 0 } problems)
        {
            throw new InvalidOperationException("Those words can't be used in a children's book: " + string.Join("; ", problems));
        }

        var (book, current) = await LoadDraftAsync(bookId, cancellationToken);
        EnsureStory(book);
        if (PageOf(current, pageNumber).Text == text)
        {
            return;
        }

        var version = NextVersion(book, current, $"Page {pageNumber}: words changed by the owner");
        var page = PageOf(version, pageNumber);
        Edit(book, version, page, $"Page {page.Number} words", page.Text, text, by, seconds);
        page.Text = text;
        stories.ApplyWordChecks(book, version, pageNumber);
        await db.SaveChangesAsync(cancellationToken);
        await LayoutAsync(book, version, cancellationToken);
    }

    /// <summary>Comics (Phase 22): saves the owner's changes to one page's lettering: the narration, each bubble's
    /// words, kind, speaker side and place, and the sound word. The scenes and pictures stay as they are. A new
    /// version holds the change, it counts as a human edit, the words are checked again and the page is lettered
    /// again. No AI call.</summary>
    public async Task EditComicAsync(Guid bookId, int pageNumber, ComicPageSpec edited, string by, int seconds, CancellationToken cancellationToken = default)
    {
        var (book, current) = await LoadDraftAsync(bookId, cancellationToken);
        if (book.Type != BookType.Comic || ComicPageSpec.Parse(PageOf(current, pageNumber).Text) is not { } before)
        {
            throw new InvalidOperationException("Only comic pages have bubbles to edit.");
        }

        if (edited.Panels.Count != before.Panels.Count)
        {
            throw new InvalidOperationException("The page's panels changed while you were editing. Open it again.");
        }

        var panels = before.Panels.Select((old, i) =>
        {
            var mine = edited.Panels[i];
            return old with
            {
                Narration = Clean(mine.Narration),
                Sound = Clean(mine.Sound),
                Bubbles = mine.Bubbles
                    .Where(b => !string.IsNullOrWhiteSpace(b.Words))
                    .Take(3)
                    .Select(b => b with
                    {
                        Speaker = Truncate((b.Speaker ?? "").Trim(), 60),
                        Words = Truncate(b.Words.Trim(), 200),
                        Side = ComicRules.Side(b.Side),
                        Place = ComicRules.Place(b.Place),
                    })
                    .ToList(),
            };
        }).ToList();
        var after = before with { Panels = panels, RedoPanel = null };
        if (safety.Check(string.Join(" ", after.AllWords())) is { Count: > 0 } problems)
        {
            throw new InvalidOperationException("Those words can't be used in a children's book: " + string.Join("; ", problems));
        }

        if (after.ToJson() == before.ToJson())
        {
            return;
        }

        var version = NextVersion(book, current, $"Page {pageNumber}: bubbles changed by the owner");
        var page = PageOf(version, pageNumber);
        Edit(book, version, page, $"Page {page.Number} bubbles", before.PlainText(), after.PlainText(), by, seconds);
        page.Text = after.ToJson();
        await stories.ApplyWordChecksAsync(book, version, cancellationToken, pageNumber);
        await db.SaveChangesAsync(cancellationToken);
        await LayoutAsync(book, version, cancellationToken);

        static string? Clean(string? words) => string.IsNullOrWhiteSpace(words) ? null : Truncate(words.Trim(), 200);
    }

    /// <summary>Comics: asks for one panel (or, with no panel, the whole page) to be redrawn with the owner's note.
    /// A panel is drawn alone in its frame's shape; the rest of the page stays. Counts towards the page's redraws.</summary>
    public async Task RedrawComicAsync(Guid bookId, int pageNumber, int? panel, string note, bool now, string by, int seconds, CancellationToken cancellationToken = default)
    {
        var (book, version) = await LoadDraftAsync(bookId, cancellationToken);
        var page = PageOf(version, pageNumber);
        if (book.Type != BookType.Comic || ComicPageSpec.Parse(page.Text) is not { } spec)
        {
            throw new InvalidOperationException("Only comic pages have panels.");
        }

        if (string.IsNullOrWhiteSpace(note))
        {
            throw new InvalidOperationException("Write what should change, so the redraw can follow it.");
        }

        if (panel is { } n && (n < 1 || n > spec.Panels.Count))
        {
            throw new InvalidOperationException($"Page {pageNumber} has {spec.Panels.Count} panels.");
        }

        page.Text = (spec with { RedoPanel = panel }).ToJson();
        await RedrawPageAsync(bookId, pageNumber, null, panel is null ? note : $"Panel {panel}: {note}", now, by, seconds, cancellationToken);
    }

    /// <summary>Comics: changes a page's panel layout to another with the same number of panels. With
    /// <paramref name="redraw"/>, the whole page is drawn again in the new layout (one AI picture, counts towards the
    /// page's redraws). Without it, the app cuts the current picture into its panels and fits each into its new
    /// frame: free, but a panel may be cropped differently.</summary>
    public async Task ChangeComicLayoutAsync(Guid bookId, int pageNumber, string layoutName, bool redraw, string? note, bool now, string by, int seconds, CancellationToken cancellationToken = default)
    {
        var (book, current) = await LoadDraftAsync(bookId, cancellationToken);
        var currentPage = PageOf(current, pageNumber);
        if (book.Type != BookType.Comic || ComicPageSpec.Parse(currentPage.Text) is not { } spec)
        {
            throw new InvalidOperationException("Only comic pages have panel layouts.");
        }

        var old = ComicLayouts.For(spec.Layout, spec.Panels.Count);
        var layout = ComicLayouts.Matching(spec.Panels.Count).FirstOrDefault(l => l.Name == layoutName?.Trim())
            ?? throw new InvalidOperationException($"That layout doesn't fit a page with {spec.Panels.Count} panels.");
        if (layout.Name == old.Name)
        {
            return;
        }

        if (currentPage.Locked)
        {
            throw new InvalidOperationException("This page is locked. Unlock it to change its layout.");
        }

        if (redraw)
        {
            currentPage.Text = (spec with { Layout = layout.Name, RedoPanel = null }).ToJson();
            var why = $"New layout: {layout.Label}." + (string.IsNullOrWhiteSpace(note) ? "" : " " + note.Trim());
            await RedrawPageAsync(bookId, pageNumber, null, why, now, by, seconds, cancellationToken);
            return;
        }

        var asset = currentPage.Image ?? (currentPage.ImageAssetId is { } id ? await db.Assets.FindAsync([id], cancellationToken) : null);
        if (asset is null || !files.Exists(asset.FilePath))
        {
            throw new InvalidOperationException("This page has no picture yet. Choose \"Redraw\" to draw it in the new layout.");
        }

        // Each panel keeps its own picture: a panel drawn alone stays, the others are cut from the page picture
        // along the old layout and saved, so the new frames crop them instead of cutting the page in new places.
        var cut = BookStudio.Infrastructure.Imaging.PanelCutter.Panels(await files.ReadAsync(asset.FilePath, cancellationToken), old).Panels;
        var panels = new List<ComicPanel>();
        for (var i = 0; i < spec.Panels.Count; i++)
        {
            var panel = spec.Panels[i];
            if (panel.PictureAssetId is null && i < cut.Count)
            {
                var (width, height) = ColourPicture.Size(cut[i].Png);
                var piece = new Asset
                {
                    BookId = book.Id,
                    Kind = AssetKind.ComicPanel,
                    Prompt = $"Panel {i + 1} cut from the page picture for the layout \"{layout.Label}\"",
                    PromptKey = asset.PromptKey,
                    PromptVersion = asset.PromptVersion,
                    Model = asset.Model,
                    Seed = asset.Seed,
                    Width = width,
                    Height = height,
                    Dpi = asset.Dpi,
                    ReferenceCharacterIds = asset.ReferenceCharacterIds,
                    Origin = AssetOrigins.Cut,
                    CreatedAt = clock.GetUtcNow(),
                };
                piece.FilePath = BookFiles.Page(book.Id, piece.Id);
                await files.SaveAsync(piece.FilePath, cut[i].Png, cancellationToken);
                db.Assets.Add(piece);
                panel = panel with { PictureAssetId = piece.Id };
            }

            panels.Add(panel);
        }

        var version = NextVersion(book, current, $"Page {pageNumber}: layout changed to {layout.Label}");
        var page = PageOf(version, pageNumber);
        Edit(book, version, page, $"Page {page.Number} layout", old.Label, layout.Label, by, seconds);
        page.Text = (spec with { Layout = layout.Name, Panels = panels, RedoPanel = null }).ToJson();
        await stories.ApplyWordChecksAsync(book, version, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await LayoutAsync(book, version, cancellationToken);
    }

    /// <summary>Picture stories: moves a page's words to the top or the bottom of its picture. Free.</summary>
    public async Task MoveStoryTextAsync(Guid bookId, int pageNumber, string placement, string by, CancellationToken cancellationToken = default)
    {
        placement = StoryRules.Placement(placement);
        var (book, current) = await LoadDraftAsync(bookId, cancellationToken);
        EnsureStory(book);
        if (StoryRules.Placement(PageOf(current, pageNumber).TextPlacement) == placement)
        {
            return;
        }

        var version = NextVersion(book, current, $"Page {pageNumber}: words moved to the {placement.ToLowerInvariant()}");
        var page = PageOf(version, pageNumber);
        Edit(book, version, page, $"Page {page.Number} words place", page.TextPlacement ?? "", placement, by, 0);
        page.TextPlacement = placement;
        await db.SaveChangesAsync(cancellationToken);
        await LayoutAsync(book, version, cancellationToken);
    }

    /// <summary>Picture stories: the owner's own colour picture for a page, kept in colour (not cleaned to line art).</summary>
    private async Task ReplaceStoryPictureAsync(Guid bookId, int pageNumber, byte[] image, string by, int seconds, CancellationToken cancellationToken)
    {
        var (width, height) = ColourPicture.Size(image);
        if (width <= 0 || height <= 0)
        {
            throw new InvalidOperationException("That file could not be read as a picture. Use a PNG or JPEG.");
        }

        var (book, current) = await LoadDraftAsync(bookId, cancellationToken);
        PageOf(current, pageNumber);
        var version = NextVersion(book, current, $"Page {pageNumber}: the owner's own picture");
        var page = PageOf(version, pageNumber);
        var asset = new Asset
        {
            BookId = book.Id,
            Kind = AssetKind.Illustration,
            Prompt = "Picture uploaded by the owner",
            Model = "owner upload",
            Origin = AssetOrigins.Upload,
            Width = width,
            Height = height,
            Dpi = (int)Math.Floor(width / StoryRules.PageWidthWithBleed),
            CreatedAt = clock.GetUtcNow(),
        };
        asset.FilePath = BookFiles.Page(book.Id, asset.Id);
        await files.SaveAsync(asset.FilePath, image, cancellationToken);
        db.Assets.Add(asset);

        var before = page.ImageAssetId?.ToString() ?? "";
        page.Image = asset;
        page.ImageAssetId = asset.Id;
        page.RedoRequested = false;
        page.RedoSubject = null;
        page.Checks = [.. page.Checks.Where(c => c.Name is "Safe subject" or "Words fit the age" or "Heroes in the story")];
        Edit(book, version, page, $"Page {page.Number} picture", before, $"Own picture {asset.Id}", by, seconds);
        await db.SaveChangesAsync(cancellationToken);
        await LayoutAsync(book, version, cancellationToken);
    }

    private static void EnsureStory(Book book)
    {
        if (book.Type is not (BookType.PictureStory or BookType.StoryCollection))
        {
            throw new InvalidOperationException("Only story pages have words to edit here.");
        }
    }

    /// <summary>Lays out the files the book type needs.</summary>
    private Task LayoutAsync(Book book, BookVersion version, CancellationToken cancellationToken) =>
        BookTypes.IsStory(book.Type) ? stories.LayoutAsync(book, version, cancellationToken) : generator.LayoutAsync(book, version, cancellationToken);

    private BookVersion NextVersion(Book book, BookVersion current, string notes)
    {
        var version = current.CopyAsNext(notes);
        version.Number = book.Versions.Max(v => v.Number) + 1;
        foreach (var page in version.Pages)
        {
            page.Image = current.Pages.First(p => p.Number == page.Number).Image;
        }

        db.BookVersions.Add(version);
        book.Versions.Add(version);
        return version;
    }

    private void Edit(Book book, BookVersion version, Page? page, string field, string before, string after, string by, int seconds) =>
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

    /// <summary>What the cover shows now: a page number, or <see cref="BookVersion.CoverArtPage"/> for the colour picture.</summary>
    public static int CoverNumber(BookVersion version) => version.UsesCoverArt ? BookVersion.CoverArtPage : version.CoverPageNumber ?? 1;

    private static Page PageOf(BookVersion version, int number) =>
        version.Pages.FirstOrDefault(p => p.Number == number) ?? throw new InvalidOperationException($"The book has no page {number}.");

    private async Task<(Book Book, BookVersion Version)> LoadDraftAsync(Guid bookId, CancellationToken cancellationToken)
    {
        var book = await db.Books
            .Include(b => b.Versions).ThenInclude(v => v.Pages).ThenInclude(p => p.Image)
            .Include(b => b.Listings)
            .AsSplitQuery()
            .FirstOrDefaultAsync(b => b.Id == bookId, cancellationToken)
            ?? throw new InvalidOperationException("The book was not found.");
        if (book.Status != BookStatus.DraftReady)
        {
            throw new InvalidOperationException("Pages can be changed while the draft is waiting for your review at Gate 2.");
        }

        BookStudio.Infrastructure.Stories.StoryReviewer.EnsureNotBusy(book);
        return (book, book.CurrentVersion ?? throw new InvalidOperationException("The book has no pages yet."));
    }

    private static string Truncate(string text, int length) => text.Length <= length ? text : text[..length];
}

/// <summary>The cover fields the owner can change at Gate 2.</summary>
/// <param name="CoverArtId">Which colour cover picture, when <paramref name="CoverPageNumber"/> is
/// <see cref="BookVersion.CoverArtPage"/>. Null keeps the current one.</param>
/// <param name="Printable">The printable's own words; null leaves them as they are.</param>
/// <param name="HelpsKids">The back cover checklist, one line each; null leaves it as it is, empty uses the one in Settings.</param>
public sealed record CoverEdit(string Title, string? Subtitle, string? BackCoverText, int CoverPageNumber, string CoverColour, Guid? CoverArtId = null, string? HelpsKids = null, PrintableWords? Printable = null);

/// <summary>One drawing a page has had: the picture, why it was made, the description it was drawn for, its check
/// results then, and whether it is on the page now.</summary>
public sealed record PageDrawing(Asset Asset, string Origin, string Subject, List<PageCheck> Checks, bool Current, string? Text = null);

/// <summary>The pages a group redraw marked, and the ones it skipped with the reason.</summary>
public sealed record GroupRedraw(List<int> Marked, List<string> Skipped);
