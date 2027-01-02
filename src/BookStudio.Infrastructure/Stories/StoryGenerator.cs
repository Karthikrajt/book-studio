using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Comics;
using BookStudio.Core.Common;
using BookStudio.Core.Money;
using BookStudio.Core.Prompts;
using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Characters;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Imaging;
using BookStudio.Infrastructure.Layout;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BookStudio.Infrastructure.Stories;

/// <summary>
/// Makes picture story books (Phase 14): the story for Gate 1 (text only, no picture is paid for before the owner
/// approves it), then the story picture chart, which waits for the owner's OK, then one full-colour picture per page
/// drawn with the chart and the heroes' pictures, the checks, the cover and the square colour print files.
/// It reuses the colouring generator's visual bible, cover painting and stop handling, and the same gateway, prompts,
/// character references and status rules.
/// </summary>
public sealed partial class StoryGenerator(
    BookStudioDbContext db,
    AiGateway ai,
    PromptLibrary prompts,
    IFileStore files,
    ContentSafety safety,
    Branding branding,
    BookDefaultsStore defaults,
    CharacterReferences characters,
    AppSettings settings,
    ColouringGenerator colouring,
    StoryEditor editor,
    HistoryGuide history,
    KiteSquadCast squad,
    LibraryCast library,
    StoryReviewer reviewer,
    TimeProvider clock,
    ILogger<StoryGenerator> logger)
{
    /// <summary>Story pages are square.</summary>
    public const int PictureSize = 1024;

    /// <summary>The chart is a wide sheet: characters on top, places and things below.</summary>
    public const int ChartWidth = 1536;
    public const int ChartHeight = 1024;

    /// <summary>The checks made on the words, kept when the picture checks run again.</summary>
    internal static readonly string[] WordChecks = ["Safe subject", "Words fit the age", "Heroes in the story", "Story length", KindCheck, BubblesCheck, WordImprovement.PictureCheck, WordImprovement.LinkCheck];

    /// <summary>A story collection's check that a story fits its kind (from <c>collection.story-check</c>).</summary>
    internal const string KindCheck = "Fits the kind";

    /// <summary>Gate 1 preparation: the whole story (words and a picture description per page) and the look of the
    /// book. No picture is drawn. The book stays an idea.</summary>
    public async Task PrepareIdeaAsync(Guid bookId, string? note, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        if (book.Status != BookStatus.Idea)
        {
            return;
        }

        if (StoryReviewer.IsChecking(book) && book.CurrentVersion is { } written)
        {
            // The job stopped after the story was saved: only the check is left.
            await CheckDraftAsync(book, written, cancellationToken);
            return;
        }

        try
        {
            if (book.Type == BookType.Comic)
            {
                await PrepareComicAsync(book, note, cancellationToken);
                return;
            }

            var count = StoryRules.ClampStoryPages(book.PageCount);
            var options = await defaults.GetAsync(cancellationToken);
            var heroes = options.HeroesFor(book);
            var idea = book.Idea + (string.IsNullOrWhiteSpace(note) ? "" : $" Owner's note for this try: {note}");
            var outline = await editor.PlanAsync(book, new StoryPlanRequest("picture story book", idea, heroes.Length > 0 ? heroes : "none",
                options.KindNamed(book.StoryKind), count, "Page", Extra: await library.StoryRulesAsync(book, cancellationToken)), cancellationToken);
            var template = await prompts.GetAsync("story.write", cancellationToken);
            var values = new Dictionary<string, string>
            {
                ["ageRange"] = book.AgeRange,
                ["idea"] = idea,
                ["theme"] = book.Theme,
                ["heroes"] = heroes.Length > 0 ? heroes : "none",
                ["count"] = count.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["maxWords"] = StoryRules.MaxWordsPerPage(book.AgeRange).ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["feelings"] = AgeProfile.Feelings(book.AgeRange),
                ["Language"] = book.Language,
            };
            var result = await editor.AskAsync(book, "story", template, values, outline.ForWriter, answer => StoryAnswer.Story(answer, count), cancellationToken);
            var story = ParseStory(result.Text, count);

            if (string.IsNullOrWhiteSpace(book.Title) && !string.IsNullOrWhiteSpace(story.Title))
            {
                book.Title = ColouringGenerator.Truncate(story.Title, 200);
            }

            if (string.IsNullOrWhiteSpace(book.Subtitle) && !string.IsNullOrWhiteSpace(story.Subtitle))
            {
                book.Subtitle = ColouringGenerator.Truncate(story.Subtitle, 200);
            }

            var plan = new ColouringGenerator.PlannedBook(book.Title, book.Subtitle, heroes, story.Blurb,
                story.Pages.Select(p => new ColouringGenerator.PlannedPage(p.Scene, null, null)).ToList());
            var bible = await colouring.VisualBibleForAsync(book, plan, heroes, note, cancellationToken, cast: WithKnown(library.Members(book), outline.Outline));

            var version = new BookVersion
            {
                BookId = book.Id,
                Number = (book.Versions.Count == 0 ? 0 : book.Versions.Max(v => v.Number)) + 1,
                VisualBibleJson = bible.ToJson(),
                Notes = string.IsNullOrWhiteSpace(note) ? "Story for Gate 1" : $"New story: {note}",
                ManuscriptJson = result.Text,
                Hero = heroes.Length > 0 ? ColouringGenerator.Truncate(heroes, BookVersion.MaxHeroLength) : null,
                HelpsKids = story.Helps.Count == 0 ? null : ColouringGenerator.Truncate(string.Join('\n', story.Helps), BookVersion.MaxHelpsKidsLength),
                BackCoverText = story.Blurb is null ? null : ColouringGenerator.Truncate(story.Blurb, 1000),
                Pages = story.Pages.Select((p, i) => new Page
                {
                    Number = i + 1,
                    Text = p.Text,
                    Subject = ColouringGenerator.Truncate(p.Scene, 500),
                    TextPlacement = StoryRules.Placement(p.Placement),
                }).ToList(),
            };
            version.RecordOutline(outline.Outline);
            version.RecordPrompt(outline.Prompt);
            version.RecordPrompt(new StoryPromptUse(template.Key, template.Version, result.Model));
            db.BookVersions.Add(version);
            book.Versions.Add(version);
            ApplyWordChecks(book, version);
            book.StatusNote = StoryReviewer.CheckingNote;
            await db.SaveChangesAsync(cancellationToken);
            await CheckDraftAsync(book, version, cancellationToken);
        }
        catch (SpendLimitException ex)
        {
            await colouring.NoteAsync(book, ex.Message, cancellationToken);
        }
        catch (AiServiceException ex)
        {
            await colouring.StopAsync(book, ex, cancellationToken);
        }
    }

    /// <summary>The checks of a new draft, after it is saved and before the owner decides at Gate 1.</summary>
    private async Task CheckDraftAsync(Book book, BookVersion version, CancellationToken cancellationToken)
    {
        await reviewer.CheckAsync(book, version, storyNumber: null, next => ApplyWordChecksAsync(book, next, cancellationToken), cancellationToken);
        await reviewer.FinishAsync(book, note: null, cancellationToken);
    }

    /// <summary>The owner asked for a check of the story that waits for them. Its words are not changed.</summary>
    public async Task CheckStoryAsync(Guid bookId, int? storyNumber, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        if (!StoryReviewer.IsChecking(book) || book.CurrentVersion is not { } version)
        {
            return;
        }

        await reviewer.CheckAsync(book, version, storyNumber, wordChecks: null, cancellationToken);
        await reviewer.FinishAsync(book, version.StoryParts.FirstOrDefault(p => p.Number == storyNumber) is { } part ? StoryPartRules.WaitingNote(part) : null, cancellationToken);
    }

    /// <summary>After Gate 1. First the story picture chart is drawn and the book waits for the owner to approve it.
    /// Once approved, every page is drawn with the chart, checked, failed pictures are redrawn once, the cover is
    /// painted, the files are laid out and the draft goes to Gate 2.</summary>
    public async Task GenerateAsync(Guid bookId, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        if (book.Status is BookStatus.IdeaApproved or BookStatus.ChecksFailed)
        {
            book.MoveTo(BookStatus.Generating, "Drawing the story picture chart");
            await db.SaveChangesAsync(cancellationToken);
        }

        if (book.Status != BookStatus.Generating)
        {
            return;
        }

        var version = book.CurrentVersion ?? throw new InvalidOperationException("The book has no story.");
        try
        {
            if (version.StoryChartAssetId is null)
            {
                await DrawChartAsync(book, version, note: null, cancellationToken);
                return;
            }

            if (version.StoryChartApprovedAt is null)
            {
                book.StatusNote = ChartWaitingNote;
                await db.SaveChangesAsync(cancellationToken);
                return;
            }

            var chart = await ChartAsync(version, cancellationToken);
            var waiting = 0;
            foreach (var page in ColouringGenerator.PagesToDraw(version))
            {
                try
                {
                    await DrawPageAsync(book, version, page, chart, note: null, AssetOrigins.First, cancellationToken);
                }
                catch (AiServiceException ex) when (ex.SafetyRefused)
                {
                    await colouring.RefusedAsync(book, page, ex, cancellationToken);
                    continue;
                }
                catch (PictureWaitingException)
                {
                    waiting++;
                    continue;
                }

                book.StatusNote = $"Drew page {page.Number} of {version.Pages.Count}";
                await db.SaveChangesAsync(cancellationToken);
            }

            if (waiting > 0)
            {
                await colouring.WaitForPicturesAsync(book, waiting, redrawing: false, cancellationToken);
                return;
            }

            if (await colouring.StoppedByRefusalsAsync(book, version, cancellationToken))
            {
                return;
            }

            if (version.CoverArtAssetId is null && (await defaults.GetAsync(cancellationToken)).ColourCover)
            {
                book.StatusNote = "Painting the cover picture";
                var art = await colouring.FirstCoverAsync(book, version, () => colouring.PaintCoverAsync(book, version, null, cancellationToken, book.Type == BookType.Comic ? "comic.cover-art" : "story.cover-art", chart is null ? null : [chart]));
                version.CoverArtAssetId = art?.Id;
                if (art?.CheckPassed == false)
                {
                    version.CoverPageNumber ??= 1;
                    db.Alerts.Add(new Alert
                    {
                        Level = AlertLevel.Warning,
                        BookId = book.Id,
                        At = clock.GetUtcNow(),
                        Message = $"The cover picture for \"{book.Title}\" failed its check ({art.CheckNotes}). Page 1 is on the cover for now; make another cover option in the cover editor.",
                    });
                }

                await db.SaveChangesAsync(cancellationToken);
            }

            await CheckAllAsync(book, version, cancellationToken);

            var maxRedos = (await settings.GetSpendLimitsAsync(cancellationToken)).RedosPerPage;
            var failed = version.Pages.Where(p => p.Flagged && p.CanAutoRedo(maxRedos) && PictureCheckFailed(p)).ToList();
            if (failed.Count > 0)
            {
                book.MoveTo(BookStatus.ChecksFailed, $"{failed.Count} page(s) failed checks; redrawing");
                await db.SaveChangesAsync(cancellationToken);
                book.MoveTo(BookStatus.Generating, "Redrawing pages that failed checks");
                foreach (var page in failed)
                {
                    // Doesn't use up the owner's redraws.
                    page.AutoRedoCount++;
                    var before = ReplacedPicture.Of(page);
                    try
                    {
                        await CorrectPageAsync(book, version, page, chart, cancellationToken);
                    }
                    catch (AiServiceException ex) when (ex.SafetyRefused)
                    {
                        // The first picture stays, with its failed check, and the owner decides at Gate 2.
                        await colouring.KeptPictureAsync(book, page, ex, cancellationToken);
                        continue;
                    }
                    catch (PictureWaitingException)
                    {
                        page.AutoRedoCount--;
                        waiting++;
                        continue;
                    }

                    ReplacedPicture.Remember(page, before);
                    await db.SaveChangesAsync(cancellationToken);
                }

                if (waiting > 0)
                {
                    await colouring.WaitForPicturesAsync(book, waiting, redrawing: true, cancellationToken);
                    return;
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
            await colouring.NoteAsync(book, ex.Message, cancellationToken);
        }
        catch (AiServiceException ex)
        {
            await colouring.StopAsync(book, ex, cancellationToken);
        }
    }

    /// <summary>The note on a book whose chart waits for the owner.</summary>
    public const string ChartWaitingNote = "Waiting for you: approve the story picture chart";

    /// <summary>The owner asked for a new chart with a note, before any page is drawn. A new version holds it; the
    /// old chart stays on file. At most <see cref="Page.MaxRedos"/> redraws.</summary>
    public async Task RedrawChartAsync(Guid bookId, string? note, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        if (book.Status != BookStatus.Generating || book.CurrentVersion is not { } current || current.StoryChartApprovedAt is not null)
        {
            return;
        }

        var made = await db.Assets.CountAsync(a => a.BookId == book.Id && a.Kind == AssetKind.StoryChart, cancellationToken);
        if (made > Page.MaxRedos)
        {
            book.StatusNote = "The chart was redrawn the most times allowed. Approve it, or reject the idea and start again.";
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        var next = current.CopyAsNext(string.IsNullOrWhiteSpace(note) ? "New story picture chart" : $"New story picture chart: {ColouringGenerator.Truncate(note.Trim(), 300)}");
        next.StoryChartAssetId = null;
        db.BookVersions.Add(next);
        book.Versions.Add(next);
        await db.SaveChangesAsync(cancellationToken);
        try
        {
            await DrawChartAsync(book, next, note, cancellationToken);
        }
        catch (SpendLimitException ex)
        {
            await colouring.NoteAsync(book, ex.Message, cancellationToken);
        }
        catch (AiServiceException ex)
        {
            await colouring.StopAsync(book, ex, cancellationToken);
        }
    }

    /// <summary>After a Gate 2 redo: a new version with the pages the owner asked for redrawn, using their notes.</summary>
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
            old.RedoRequested = false;
        }

        await db.SaveChangesAsync(cancellationToken);

        try
        {
            var chart = await ChartAsync(version, cancellationToken);
            var maxRedos = (await settings.GetSpendLimitsAsync(cancellationToken)).RedosPerPage;
            var kept = new List<int>();
            foreach (var page in version.Pages.Where(p => p.RedoRequested).ToList())
            {
                var subject = page.Subject;
                if (page.CanRedo(maxRedos))
                {
                    if (!string.IsNullOrWhiteSpace(page.RedoSubject))
                    {
                        page.Subject = ColouringGenerator.Truncate(page.RedoSubject.Trim(), 500);
                    }

                    page.RedoCount++;
                    try
                    {
                        await DrawPageAsync(book, version, page, chart, page.RedoNote, AssetOrigins.Owner, cancellationToken);
                    }
                    catch (AiServiceException ex) when (ex.SafetyRefused)
                    {
                        // The earlier picture stays with its own description, and the try isn't counted.
                        (page.Subject, page.RedoCount) = (subject, page.RedoCount - 1);
                        page.Text = ComicPageSpec.Parse(page.Text) is { RedoPanel: not null } comic ? (comic with { RedoPanel = null }).ToJson() : page.Text;
                        kept.Add(page.Number);
                        await colouring.KeptPictureAsync(book, page, ex, cancellationToken);
                    }
                }

                page.RedoRequested = false;
                page.RedoSubject = null;
                await db.SaveChangesAsync(cancellationToken);
            }

            await CheckAllAsync(book, version, cancellationToken);
            await LayoutAsync(book, version, cancellationToken);
            book.MoveTo(BookStatus.DraftReady, ColouringGenerator.RedrawnNote(kept));
            db.Alerts.Add(new Alert { Level = AlertLevel.Info, BookId = book.Id, At = clock.GetUtcNow(), Message = $"Redrawn pages ready: {book.Title}" });
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (SpendLimitException ex)
        {
            await colouring.NoteAsync(book, ex.Message, cancellationToken);
        }
        catch (AiServiceException ex)
        {
            await colouring.StopAsync(book, ex, cancellationToken);
        }
    }

    /// <summary>Lays out the square colour interior, the full cover (square front, premium-colour spine), the front
    /// cover picture and its preview. The Etsy file is the interior itself.</summary>
    public async Task LayoutAsync(Book book, BookVersion version, CancellationToken cancellationToken = default)
    {
        if (book.Type == BookType.Comic)
        {
            await LayoutComicAsync(book, version, cancellationToken);
            return;
        }

        var options = await defaults.GetAsync(cancellationToken);
        var collection = book.Type == BookType.StoryCollection;
        var pageAspect = StoryRules.PageWidthWithBleed / StoryRules.PageHeightWithBleed;
        var pages = new List<StoryLayoutPage>();
        var pictures = new List<byte[]>();
        var coverIndex = 0;
        foreach (var page in version.Pages.OrderBy(p => p.Number))
        {
            var asset = page.Image ?? (page.ImageAssetId is { } id ? await db.Assets.FindAsync([id], cancellationToken) : null);
            if (asset is null || !files.Exists(asset.FilePath))
            {
                continue;
            }

            if (page.Number == (version.CoverPageNumber ?? 1))
            {
                coverIndex = pictures.Count;
            }

            var picture = await files.ReadAsync(asset.FilePath, cancellationToken);
            pictures.Add(picture);
            pages.Add(new StoryLayoutPage(collection ? picture : ColourPicture.CropToAspect(picture, pageAspect, 0.5, CoverRules.PrintDpi), page.Text, StoryRules.Placement(page.TextPlacement)));
        }

        if (pages.Count == 0)
        {
            return;
        }

        byte[]? coverArt = null;
        var wordsInPicture = false;
        if (version.UsesCoverArt && await db.Assets.FindAsync([version.CoverArtAssetId!.Value], cancellationToken) is { } art && files.Exists(art.FilePath))
        {
            wordsInPicture = options.FullPictureCover && CoverLayoutPrompt.HasPaintedWords(art.Prompt);
            var raw = await files.ReadAsync(art.FilePath, cancellationToken);
            coverArt = ColouringGenerator.FullFrontArt(raw, (StoryRules.TrimSize + StoryRules.Bleed) / (StoryRules.TrimSize + 2 * StoryRules.Bleed), wordsInPicture);
        }

        var listing = book.Listings.FirstOrDefault();
        var logo = await branding.GetLogoAsync(cancellationToken);
        var penName = string.IsNullOrWhiteSpace(book.PenName) ? options.PenName : book.PenName;
        var disclosure = listing?.AiDisclosure ?? options.Disclosure;
        var helps = string.IsNullOrWhiteSpace(version.HelpsKids)
            ? options.BackBulletsFor(pages.Count, book.Theme, book.AgeRange)
            : [.. version.HelpsKids.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)];
        var chart = await ChartAsync(version, cancellationToken);
        var story = new StoryLayoutBook(book.Title, book.Subtitle, penName, book.AgeRange, clock.GetUtcNow().Year, disclosure, collection ? [] : pages)
        {
            Author = options.AuthorName.Length > 0 ? options.AuthorName : null,
            Logo = logo,
            Chart = chart,
            Talk = TalkQuestions(version.ManuscriptJson),
            Helps = helps.ToList(),
            Texts = (options.Story ?? new()).For(book.Language),
            CopyrightNote = "No part of this book may be copied or sold without permission.",
        };

        var storyTexts = options.Story ?? new();
        byte[] interior;
        int interiorPages;
        if (collection)
        {
            var stories = CollectionStories(version, pages, options.KindFor(book.StoryKind).Closing);
            interior = StoryBookLayout.CollectionInterior(story, stories);
            var counted = PdfInspector.Read(interior).PageCount;
            interiorPages = Math.Max(counted, PrintSpec.MinPages);
            interiorPages += interiorPages % 2;
            if (interiorPages > counted)
            {
                interior = StoryBookLayout.CollectionInterior(story, stories, interiorPages - counted);
            }
        }
        else
        {
            interior = StoryBookLayout.Interior(story);
            interiorPages = StoryRules.InteriorPages(pages.Count);
        }

        var cover = new LayoutBook(
            book.Title,
            book.Subtitle,
            penName,
            book.AgeRange,
            clock.GetUtcNow().Year,
            disclosure,
            pictures,
            string.IsNullOrWhiteSpace(version.BackCoverText) ? options.BackCoverText(pages.Count, book.Theme, book.AgeRange) : version.BackCoverText,
            CoverColours.For(version.CoverColour, book.Title),
            logo,
            coverIndex,
            storyTexts.On(options.Texts, collection ? storyTexts.CollectionLabel : storyTexts.CoverLabel, collection ? $"{version.StoryParts.Count(s => version.Pages.Any(p => p.StoryNumber == s.Number && p.ImageAssetId is not null))} stories" : "{count} story pages"))
        {
            Printable = version.PrintableWords,
            WithHeroes = !book.KiteSquad && options.HeroesFor(book).Length > 0,
            CoverArt = coverArt,
            BackBullets = helps.ToList(),
            FullPicture = options.FullPictureCover,
            WordsInPicture = wordsInPicture,
            Series = book.Series?.Name is { Length: > 0 } series ? series : null,
            Author = options.AuthorName.Length > 0 ? options.AuthorName : null,
            FollowHandle = options.FollowHandle.Length > 0 ? options.FollowHandle : null,
            FollowQr = options.FollowLink.Length > 0 ? QrCode.Png(options.FollowLink) : null,
            TrimWidth = StoryRules.TrimSize,
            TrimHeight = StoryRules.TrimSize,
            InteriorPageCount = interiorPages,
            SpinePerPage = StoryRules.SpinePerPagePremiumColour,
        };

        version.LookRevision = BookLook.Current;
        version.InteriorPdfPath = BookFiles.Interior(book.Id, version.Number);
        version.CoverPdfPath = BookFiles.Cover(book.Id, version.Number);
        version.PrintablePdfPath = BookFiles.Printable(book.Id, version.Number);
        var front = ColouringBookLayout.FrontCoverImage(cover);
        await files.SaveAsync(version.InteriorPdfPath, interior, cancellationToken);
        await files.SaveAsync(version.CoverPdfPath, ColouringBookLayout.Cover(cover), cancellationToken);
        await files.SaveAsync(BookFiles.FrontCover(book.Id, version.Number), front, cancellationToken);

        // The Etsy printable, once per home-printer paper size (US Letter, A4): the front cover, then the same pages
        // laid out on that paper.
        foreach (var size in PrintableSize.All)
        {
            var paper = story with { Paper = size, Cover = cover, FrontCover = front };
            var printable = collection
                ? StoryBookLayout.CollectionInterior(paper, CollectionStories(version, pages, options.KindFor(book.StoryKind).Closing))
                : StoryBookLayout.Interior(paper);
            await files.SaveAsync(BookFiles.Printable(book.Id, version.Number, size), printable, cancellationToken);
        }

        await files.SavePreviewsAsync(book.Id, version.Number, StoryBookLayout.PrintablePreviews(story, collection ? CollectionStories(version, pages, options.KindFor(book.StoryKind).Closing) : null, BookFiles.PreviewCount), cancellationToken);
        await files.SaveAsync(BookFiles.CoverPreview(book.Id, version.Number), ColouringBookLayout.FullCoverImage(cover), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>A story collection's stories for the layout, in order: each page is a picture and the paragraphs after
    /// it. <paramref name="pages"/> are the laid-out pages, in page order, one per page with a picture.</summary>
    private static List<CollectionLayoutStory> CollectionStories(BookVersion version, List<StoryLayoutPage> pages, string closing)
    {
        var withPictures = version.Pages.OrderBy(p => p.Number).Where(p => p.ImageAssetId is not null).ToList();
        var byPage = withPictures.Zip(pages).ToList();
        return version.StoryParts.OrderBy(s => s.Number)
            .Select(part => new CollectionLayoutStory(
                part.Title.Length > 0 ? part.Title : part.Concept,
                byPage.Where(x => x.First.StoryNumber == part.Number)
                    .Select(x => new CollectionLayoutPart(x.Second.Picture, Paragraphs(x.First.Text)))
                    .ToList(),
                closing) { Facts = [.. (part.History?.Ticked ?? []).Select(f => f.Text)] })
            .Where(s => s.Parts.Count > 0)
            .ToList();
    }

    /// <summary>A story page's words split into paragraphs (blank lines between them).</summary>
    internal static List<string> Paragraphs(string text) =>
        [.. System.Text.RegularExpressions.Regex.Split(text.Replace("\r", "", StringComparison.Ordinal), @"\n\s*\n").Select(p => p.Trim()).Where(p => p.Length > 0)];

    /// <summary>The story's words and pictures are checked again after the owner edits a page's words. A failed check
    /// the owner accepted stays accepted when the finding is the same, except on <paramref name="changedPage"/>,
    /// whose words are new.</summary>
    internal void ApplyWordChecks(Book book, BookVersion version, int? changedPage = null)
    {
        if (book.Type == BookType.Comic)
        {
            ApplyComicWordChecks(book, version, brandHeroNames, changedPage);
            return;
        }

        if (book.Type == BookType.StoryCollection)
        {
            ApplyCollectionWordChecks(book, version, changedPage);
            return;
        }

        var heroNames = StoryRules.HeroNames(version.Hero);
        foreach (var page in version.Pages.OrderBy(p => p.Number))
        {
            var others = page.Checks.Where(c => !WordChecks.Contains(c.Name));
            var checks = new List<PageCheck>
            {
                PageChecker.CheckSubject(safety, $"{page.Text} {page.Subject}"),
                StoryRules.CheckWords(page.Text, book.AgeRange),
            };
            if (page.Number == 1 && heroNames.Count > 0)
            {
                checks.Add(StoryRules.CheckHeroes(version.Pages, heroNames, book.Language));
            }

            page.Checks = [.. KeepAccepted(page, checks, page.Number == changedPage), .. ImprovementChecks(page, changedPage), .. others];
        }
    }

    /// <summary>What the AI said about improved words stays with them, until the words change again.</summary>
    private static List<PageCheck> ImprovementChecks(Page page, int? changedPage) =>
        page.Number == changedPage ? [] : [.. page.Checks.Where(c => c.Name is WordImprovement.PictureCheck or WordImprovement.LinkCheck)];

    /// <summary>A story collection's word checks, story by story: every page is checked for safety; each story's first
    /// page carries its length and heroes checks, and keeps its kind check.</summary>
    private void ApplyCollectionWordChecks(Book book, BookVersion version, int? changedPage)
    {
        var heroNames = StoryRules.HeroNames(version.Hero);
        foreach (var story in version.Pages.Where(p => p.StoryNumber is not null).GroupBy(p => p.StoryNumber!.Value))
        {
            var pages = story.OrderBy(p => p.Number).ToList();
            var text = string.Join("\n\n", pages.Select(p => p.Text));
            foreach (var page in pages)
            {
                var kind = page.Checks.Where(c => c.Name == KindCheck);
                var others = page.Checks.Where(c => !WordChecks.Contains(c.Name));
                var checks = new List<PageCheck> { PageChecker.CheckSubject(safety, $"{page.Text} {page.Subject}") };
                if (page == pages[0])
                {
                    // An edition keeps the original's length check: word counts differ between languages.
                    checks.AddRange(book.EditionOfId is null
                        ? [StoryPartRules.CheckLength(text, book.AgeRange)]
                        : page.Checks.Where(c => c.Name == StoryPartRules.LengthCheck));
                    if (heroNames.Count > 0)
                    {
                        checks.Add(StoryRules.CheckHeroes(pages, heroNames, book.Language));
                    }

                    checks.AddRange(kind);
                }

                page.Checks = [.. KeepAccepted(page, checks, page.Number == changedPage), .. ImprovementChecks(page, changedPage), .. others];
            }
        }
    }

    /// <summary>Fresh word checks that keep the owner's "accept anyway" on a page whose words did not change.</summary>
    private static List<PageCheck> KeepAccepted(Page page, IEnumerable<PageCheck> fresh, bool changed) =>
        PageCheck.KeepAccepted(changed ? [] : page.Checks, fresh);

    internal async Task DrawChartAsync(Book book, BookVersion version, string? note, CancellationToken cancellationToken)
    {
        book.StatusNote = "Drawing the story picture chart";
        await db.SaveChangesAsync(cancellationToken);

        var template = await prompts.GetAsync("story.chart", cancellationToken);
        var scenes = version.StoryParts.Count > 0
            ? string.Join(" ", version.StoryParts.OrderBy(s => s.Number).Select(s => s.Concept.TrimEnd('.') + "."))
            : string.Join(" ", version.Pages.OrderBy(p => p.Number).Select(p => p.Subject));
        var values = new Dictionary<string, string>
        {
            ["ageRange"] = book.AgeRange,
            ["characters"] = HistoryRules.IsHistory(book) ? version.Hero ?? "" : Characters(version) is { Length: > 0 } cast ? cast.TrimEnd('.') + ", and every other person or animal in the story" : "the story's main characters",
            ["places"] = HistoryRules.IsHistory(book) ? "the family's home: the room where stories are told, the veranda and the kitchen" : "the main places in the story",
            ["things"] = HistoryRules.IsHistory(book) ? HistoryRules.CoverScene : "the key things in the story. The story's scenes: " + ColouringGenerator.Truncate(scenes, 1500),
            ["note"] = string.IsNullOrWhiteSpace(note) ? "" : $"The owner asks for: {note.Trim()}",
            ["VisualBible"] = version.VisualBible?.PromptText(forCover: false) ?? "",
        };
        var references = await characters.ForBookAsync(book, forCover: true, cancellationToken);
        values["References"] = references.WhoIsWho;
        var request = new ImageRequest(template.Key, template.Render(values).Trim() + await library.AllowedAsync(book, cancellationToken), ChartWidth, ChartHeight, ImageQuality.Medium, References: references.ForRequest);
        var result = await ai.ImageAsync(book.Id, "story picture chart", request, cancellationToken);

        var size = ColourPicture.Size(result.Png);
        var asset = new Asset
        {
            BookId = book.Id,
            Kind = AssetKind.StoryChart,
            Prompt = request.Prompt,
            PromptKey = template.Key,
            PromptVersion = template.Version,
            Model = result.Model,
            Seed = result.Seed,
            Width = size.Width,
            Height = size.Height,
            Dpi = CoverRules.PrintDpi,
            ReferenceCharacterIds = references.CharacterIds,
            Origin = string.IsNullOrWhiteSpace(note) ? AssetOrigins.First : AssetOrigins.Owner,
            GenerationJson = PictureRecord.From(request, result, note, references.Shown).ToJson(),
            CreatedAt = clock.GetUtcNow(),
        };
        asset.FilePath = BookFiles.StoryChart(book.Id, asset.Id);
        await files.SaveAsync(asset.FilePath, result.Png, cancellationToken);
        db.Assets.Add(asset);

        var check = await prompts.GetAsync("colouring.cover-check", cancellationToken);
        var checkValues = new Dictionary<string, string> { ["ageRange"] = book.AgeRange, ["theme"] = book.Theme, ["TextRule"] = "no text or letters", ["CostumeRule"] = ColouringGenerator.CostumeRule(book) };
        var vision = await ai.VisionAsync(book.Id, "story chart check", new VisionRequest(check.Key, check.Render(checkValues) + await library.AllowedAsync(book, cancellationToken), result.Png), cancellationToken);
        asset.CheckPassed = vision.Passed;
        asset.CheckNotes = ColouringGenerator.Truncate(vision.Notes, 300);

        version.StoryChartAssetId = asset.Id;
        version.StoryChartApprovedAt = null;
        book.StatusNote = ChartWaitingNote;
        db.Alerts.Add(new Alert
        {
            Level = AlertLevel.Info,
            BookId = book.Id,
            At = clock.GetUtcNow(),
            Message = $"The story picture chart for \"{book.Title}\" is ready. Approve it (or redraw it with a note) before the pages are drawn.",
        });
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Drew the story chart of book {BookId}", book.Id);
    }

    /// <summary>The story's own characters from its plan. One whose words fail the safety word list is left out.</summary>
    internal List<BibleCharacter> SafeCast(StoryOutline outline) => [.. outline.Cast.Where(c => safety.Check(c.Describe()).Count == 0)];

    /// <summary>The characters whose looks are fixed before the plan (the team, or old-tale characters), then the plan's own.</summary>
    private List<BibleCharacter> WithKnown(IReadOnlyList<BibleCharacter> known, StoryOutline outline) =>
        [.. known, .. SafeCast(outline).Where(c => !known.Any(m => PageCast.Mentions(c.Name, m.Name)))];

    /// <summary>Every character's look, for the chart and for comic pages. The look of the book has them (and the owner's
    /// edits of them); the stories of a collection keep theirs in their plans, because they are written after it.</summary>
    private string Characters(BookVersion version)
    {
        var bible = version.VisualBible;
        var text = bible?.OwnCast.Count > 0 ? bible.CastText() : version.Hero?.Trim() ?? "";
        var planned = version.StoryParts.Count == 0 ? []
            : (version.StoryPlan?.Outlines ?? []).OrderBy(o => o.StoryNumber).SelectMany(SafeCast).DistinctBy(c => c.Name, StringComparer.OrdinalIgnoreCase).Take(VisualBible.MaxCharacters);
        return string.Join(" ", planned.Select(c => c.Describe()).Prepend(text)).Trim();
    }

    /// <summary>Who is in the picture, by name, and in a collection how this story's own characters look.</summary>
    private string OnThisPage(Book book, BookVersion version, Page page, string scene)
    {
        var own = page.StoryNumber is { } story && version.StoryPlan?.OutlineFor(story) is { } outline ? SafeCast(outline) : version.VisualBible?.OwnCast ?? [];
        var names = StoryRules.HeroNames(version.Hero).Concat(HistoryRules.IsHistory(book) ? HistoryRules.Grandparents : []).Concat(Friends.Names(book.FriendsLook)).Concat(own.Select(c => c.Name)).Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var looks = page.StoryNumber is null ? "" : string.Join(" ", own.Where(c => PageCast.Mentions(scene, c.Name)).Select(c => c.Describe()));
        var here = PageCast.On(names, scene) is { Count: > 0 } found ? $"Of the book's characters, this picture shows {string.Join(" and ", found)}, each once; leave out the others." : "";
        return $"{looks} {here}".Trim();
    }

    /// <summary>Who the plan puts on this page.</summary>
    private static IReadOnlyList<string>? Planned(BookVersion version, Page page)
    {
        var (story, outline) = Story(version, page);
        var index = story.FindIndex(p => p.Number == page.Number);
        return outline is not null && index >= 0 && index < outline.Pages.Count ? outline.Pages[index].Characters : null;
    }

    /// <summary>The page's place, time, feeling and view, planned together with the pages around it.</summary>
    private static ScenePlan Scene(BookVersion version, Page page)
    {
        var (story, outline) = Story(version, page);
        var index = story.FindIndex(p => p.Number == page.Number);
        return index < 0 ? new ScenePlan("", "", "", "") : ScenePlan.For([.. story.Select(p => p.Subject)], outline?.Pages)[index];
    }

    /// <summary>The pages of the page's own story, in order, and that story's plan: one entry for each picture. A plan
    /// that no longer fits the pages is not used.</summary>
    private static (List<Page> Pages, StoryOutline? Outline) Story(BookVersion version, Page page)
    {
        var pages = version.Pages.Where(p => p.StoryNumber == page.StoryNumber).OrderBy(p => p.Number).ToList();
        var outline = version.StoryPlan?.OutlineFor(page.StoryNumber);
        return (pages, outline?.Pages.Count == pages.Count ? outline : null);
    }

    private static List<string> Shown(BookReferences references, byte[]? chart) => chart is null ? [.. references.Shown] : [.. references.Shown, "story picture chart"];

    /// <summary>The approved pictures a page is compared with: the characters on it and the story chart. The words name
    /// them for the question. Nothing is sent with a check prompt that has no place for them (one the owner wrote).</summary>
    private async Task<(IReadOnlyList<byte[]>? Pictures, string Words)> ApprovedAsync(Book book, BookVersion version, string scene, IReadOnlyList<string>? planned, PromptTemplate template, CancellationToken cancellationToken)
    {
        if (!PromptTemplate.Placeholders(template.Text).Contains("References", StringComparer.OrdinalIgnoreCase))
        {
            return (null, "");
        }

        var references = await characters.ForBookAsync(book, forCover: false, cancellationToken, scene, planned);
        var chart = version.StoryChartApprovedAt is null ? null : await ChartAsync(version, cancellationToken);
        var shown = Shown(references, chart);
        if (shown.Count == 0)
        {
            return (null, "");
        }

        var words = $"Picture 1 is the one to check. The others are approved: {string.Join("; ", shown.Select((s, i) => $"picture {i + 2} is {s}"))}."
            + (references.EverydayOnly.Count == 0 ? "" : $" The pictures of {string.Join(" and ", references.EverydayOnly)} show everyday clothes: compare only the face, hair and size.");
        return (chart is null ? references.Pictures : [.. references.Pictures, chart], words);
    }

    /// <summary>The one automatic redraw of a page whose picture failed its checks. It says what was wrong and how to
    /// correct it. When the fault is small, the failed picture goes along, so the rest of it can stay.</summary>
    internal async Task CorrectPageAsync(Book book, BookVersion version, Page page, byte[]? chart, CancellationToken cancellationToken)
    {
        var always = (await prompts.GetAsync(book.Type == BookType.Comic ? "comic.auto-redraw" : "story.auto-redraw", cancellationToken)).Text;
        var fixes = (await prompts.GetAsync("picture.fixes", cancellationToken)).Text;
        var correction = PictureCorrection.For([.. page.Checks.Where(c => c.Failed && !c.Unanswered && !WordChecks.Contains(c.Name)).Select(c => (c, Kinds(c)))], fixes, always);
        var asset = page.Image ?? (page.ImageAssetId is { } id ? await db.Assets.FindAsync([id], cancellationToken) : null);
        // Characters, chart and last try together: never more than the drawing model takes.
        var lastTry = correction.KeepTheRest && ai.ImageCapabilities(book.DrawingService).MaxReferences >= CharacterReferences.MaxFor(book) + 2 && asset is not null && files.Exists(asset.FilePath) ? await files.ReadAsync(asset.FilePath, cancellationToken) : null;
        await DrawPageAsync(book, version, page, chart, correction.Note, AssetOrigins.Automatic, cancellationToken, correction, lastTry);
    }

    private static IReadOnlyList<string> Kinds(PageCheck check) => check.Name switch
    {
        PictureInspector.EdgesCheck => [PictureCorrection.Edges],
        PictureInspector.FileCheck => [PictureCorrection.Empty],
        PanelsCheck => [PictureIssues.Panels],
        _ => check.Issues ?? [],
    };

    /// <summary>Adds the story chart and the last try to the characters' pictures, with the words that say what each is
    /// for and the names kept on the drawing.</summary>
    private static (List<byte[]> Pictures, string Words, List<string> Shown) WithOthers(BookReferences references, byte[]? chart, byte[]? lastTry)
    {
        var pictures = references.Pictures.ToList();
        var words = references.WhoIsWho;
        var shown = Shown(references, chart);
        if (chart is not null)
        {
            pictures.Add(chart);
            words += $" Picture {pictures.Count} is the story chart: draw every character, place and thing exactly as it shows them.";
        }

        if (lastTry is not null)
        {
            pictures.Add(lastTry);
            shown.Add("the last try");
            words += $" Picture {pictures.Count} is the last try at this picture: keep its composition, places and poses, and change only what was wrong. Where it differs from the other pictures, the other pictures are right.";
        }

        return (pictures, words.Trim(), shown);
    }

    internal async Task DrawPageAsync(Book book, BookVersion version, Page page, byte[]? chart, string? note, string origin, CancellationToken cancellationToken,
        PictureCorrection? correction = null, byte[]? lastTry = null)
    {
        if (book.Type == BookType.Comic)
        {
            await DrawComicPageAsync(book, version, page, chart, note, origin, cancellationToken, correction, lastTry);
            return;
        }

        var template = await prompts.GetAsync("story.picture", cancellationToken);
        var placement = StoryRules.Placement(page.TextPlacement);
        var plan = Scene(version, page);
        // The owner's note may bring somebody in; the app's own correction is not about who is there.
        var scene = correction is null ? $"{page.Subject} {note}" : page.Subject;
        var values = new Dictionary<string, string>
        {
            ["ageRange"] = book.AgeRange,
            ["scene"] = page.Subject,
            ["mood"] = plan.Mood,
            ["place"] = plan.Place,
            ["time"] = plan.Time,
            ["view"] = plan.View,
            ["character"] = $"{ColouringGenerator.HeroLine(version.Hero)} {OnThisPage(book, version, page, scene)}".Trim(),
            ["placement"] = placement.ToLowerInvariant(),
            ["note"] = string.IsNullOrWhiteSpace(note) ? "" : $"Change from the last try: {note}",
            ["VisualBible"] = version.VisualBible?.PromptText(forCover: false) ?? "",
        };
        var references = await characters.ForBookAsync(book, forCover: false, cancellationToken, scene, Planned(version, page));
        var (pictures, whoIsWho, shown) = WithOthers(references, chart, lastTry);
        values["References"] = whoIsWho;
        var request = new ImageRequest(template.Key, template.RenderSections(values) + await history.PictureTextAsync(book, version, page.StoryNumber, cancellationToken), PictureSize, PictureSize, ImageQuality.Medium, References: pictures.Count == 0 ? null : pictures);
        var result = await ai.ImageAsync(book.Id, $"story picture page {page.Number}" + CostReport.RedrawMark(origin), request, cancellationToken, mayWait: origin != AssetOrigins.Owner);

        var size = ColourPicture.Size(result.Png);
        var asset = new Asset
        {
            BookId = book.Id,
            Kind = AssetKind.Illustration,
            Prompt = request.Prompt,
            PromptKey = template.Key,
            PromptVersion = template.Version,
            Model = result.Model,
            Seed = result.Seed,
            Width = size.Width,
            Height = size.Height,
            Dpi = size.Width <= 0 ? 0 : (int)Math.Floor(size.Width / StoryRules.PageWidthWithBleed),
            ReferenceCharacterIds = references.CharacterIds,
            Origin = origin,
            GenerationJson = PictureRecord.From(request, result, correction?.Reason ?? note, shown).ToJson(),
            CreatedAt = clock.GetUtcNow(),
        };
        asset.FilePath = BookFiles.Page(book.Id, asset.Id);
        await files.SaveAsync(asset.FilePath, result.Png, cancellationToken);
        db.Assets.Add(asset);
        page.Image = asset;
        page.ImageAssetId = asset.Id;
        page.Checks = [.. page.Checks.Where(c => WordChecks.Contains(c.Name) && c.Name != WordImprovement.PictureCheck)];
        logger.LogInformation("Drew story page {Page} of book {BookId}", page.Number, book.Id);
    }

    /// <summary>Checks the words of every page, and the pictures the AI has not judged yet. Each paid answer is saved
    /// at once, so a stop never pays for it twice.</summary>
    internal async Task CheckAllAsync(Book book, BookVersion version, CancellationToken cancellationToken, int? storyNumber = null)
    {
        await ApplyWordChecksAsync(book, version, cancellationToken);
        var template = await prompts.GetAsync("story.vision-check", cancellationToken);
        foreach (var page in version.Pages.Where(p => p.ImageAssetId is not null && (storyNumber is null || p.StoryNumber == storyNumber)))
        {
            var asset = page.Image ?? await db.Assets.FindAsync([page.ImageAssetId!.Value], cancellationToken);
            var words = page.Checks.Where(c => WordChecks.Contains(c.Name)).ToList();
            if (asset is null || !files.Exists(asset.FilePath))
            {
                page.Checks = [.. words, new PageCheck { Name = "Picture", Passed = false, Detail = "The picture file is missing" }];
                continue;
            }

            if (page.PictureChecked)
            {
                continue;
            }

            var picture = await files.ReadAsync(asset.FilePath, cancellationToken);
            var comic = book.Type == BookType.Comic;
            var file = PictureInspector.Check(picture, comic ? ComicWidth : PictureSize, comic ? ComicHeight : PictureSize, fillsPage: !comic);
            if (PictureInspector.Unusable(file))
            {
                page.Checks = [.. words, .. file];
                await db.SaveChangesAsync(cancellationToken);
                continue;
            }

            if (comic)
            {
                await CheckComicPageAsync(book, version, page, picture, file, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
                continue;
            }

            var approved = await ApprovedAsync(book, version, page.Subject, Planned(version, page), template, cancellationToken);
            var values = new Dictionary<string, string>
            {
                ["ageRange"] = book.AgeRange,
                ["scene"] = page.Subject,
                ["heroes"] = Characters(version) is { Length: > 0 } cast ? cast : "no fixed description",
                ["References"] = approved.Words,
                ["placement"] = StoryRules.Placement(page.TextPlacement).ToLowerInvariant(),
                ["wordsPercent"] = StoryBookLayout.WordsPercent(page.Text).ToString(CultureInfo.InvariantCulture),
            };
            var vision = await ai.VisionAsync(book.Id, $"story picture check page {page.Number}", new VisionRequest(template.Key, template.RenderSections(values) + Superheroes.CheckLine(book) + await history.PictureTextAsync(book, version, page.StoryNumber, cancellationToken), picture, approved.Pictures, PictureIssues.All), cancellationToken);
            page.Checks = [.. words, .. file, ColouringGenerator.Verdict(vision)];
            await db.SaveChangesAsync(cancellationToken);
        }

        var titleProblems = safety.Check($"{book.Title} {book.Subtitle} {version.BackCoverText} {version.HelpsKids}");
        if (titleProblems.Count > 0)
        {
            db.Alerts.Add(new Alert { Level = AlertLevel.Warning, BookId = book.Id, At = clock.GetUtcNow(), Message = $"Check the title of \"{book.Title}\": {string.Join("; ", titleProblems)}" });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    internal static bool PictureCheckFailed(Page page) => page.Checks.Any(c => !c.Passed && !c.Unanswered && !WordChecks.Contains(c.Name));

    /// <summary>The approved chart picture, or null when the version has none (or its file is gone).</summary>
    internal async Task<byte[]?> ChartAsync(BookVersion version, CancellationToken cancellationToken)
    {
        if (version.StoryChartAssetId is not { } id || await db.Assets.FindAsync([id], cancellationToken) is not { } asset || !files.Exists(asset.FilePath))
        {
            return null;
        }

        return await files.ReadAsync(asset.FilePath, cancellationToken);
    }

    internal async Task<Book> LoadAsync(Guid bookId, CancellationToken cancellationToken) =>
        await db.Books
            .Include(b => b.Versions).ThenInclude(v => v.Pages).ThenInclude(p => p.Image)
            .Include(b => b.Versions).ThenInclude(v => v.StoryParts)
            .Include(b => b.Listings)
            .Include(b => b.Series)
            .AsSplitQuery()
            .FirstOrDefaultAsync(b => b.Id == bookId, cancellationToken)
        ?? throw new InvalidOperationException($"Book {bookId} not found.");

    /// <summary>The talk questions written with the story, for the page after "The End".</summary>
    internal static IReadOnlyList<string> TalkQuestions(string? manuscriptJson)
    {
        try
        {
            return string.IsNullOrWhiteSpace(manuscriptJson) || JsonNode.Parse(manuscriptJson)?["talk"] is not JsonArray talk
                ? []
                : talk.Select(Text).OfType<string>().Where(q => q.Length <= 200).Take(4).ToList();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    internal static WrittenStory ParseStory(string json, int count)
    {
        var node = JsonNode.Parse(json) ?? throw new AiServiceException("The story came back empty.", badAnswer: true);
        var pages = (node["pages"] as JsonArray ?? [])
            .OfType<JsonObject>()
            .Select(o => new WrittenPage(Text(o["text"]) ?? "", Text(o["scene"]) ?? "", Text(o["textPlacement"])))
            .Where(p => p.Text.Length > 0 && p.Scene.Length > 0)
            .Take(count)
            .ToList();
        if (pages.Count == 0)
        {
            throw new AiServiceException("The story has no pages.", badAnswer: true);
        }

        var helps = (node["helps"] as JsonArray ?? []).Select(Text).OfType<string>().Where(h => h.Length <= 80).Take(6).ToList();
        return new WrittenStory(Text(node["title"]), Text(node["subtitle"]), Text(node["blurb"]), helps, pages);
    }

    private static string? Text(JsonNode? node) =>
        node is JsonValue v && v.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s) ? s.Trim() : null;

    internal sealed record WrittenPage(string Text, string Scene, string? Placement);

    internal sealed record WrittenStory(string? Title, string? Subtitle, string? Blurb, List<string> Helps, List<WrittenPage> Pages);
}
