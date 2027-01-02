using System.Text.Json;
using System.Text.Json.Nodes;
using BookStudio.Core.Activities;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Characters;
using BookStudio.Core.Stories;
using BookStudio.Core.Things;
using BookStudio.Infrastructure.Things;
using BookStudio.Core.Prompts;
using BookStudio.Core.Common;
using BookStudio.Core.Money;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Characters;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Imaging;
using BookStudio.Infrastructure.Layout;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BookStudio.Infrastructure.Colouring;

/// <summary>
/// Makes colouring books: the page list and a sample page for Gate 1, every drawing after Gate 1,
/// redrawn pages after Gate 2, the automatic checks, and the print files.
/// </summary>
public sealed partial class ColouringGenerator(
    BookStudioDbContext db,
    AiGateway ai,
    PromptLibrary prompts,
    IFileStore files,
    ContentSafety safety,
    Branding branding,
    BookDefaultsStore defaults,
    CharacterReferences characters,
    KiteSquadCast squad,
    LibraryCast library,
    AppSettings settings,
    TimeProvider clock,
    ILogger<ColouringGenerator> logger)
{
    /// <summary>The portrait size every drawing is asked for (the Settings test uses it too).</summary>
    public const int ImageWidth = 1024;
    public const int ImageHeight = 1536;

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
            if (book.Type == BookType.Activity)
            {
                // Activity books (Phase 21): the app picks each page's activity, then one text call plans the rest.
                await PlanActivityBookAsync(book, note, cancellationToken);
                return;
            }

            var template = await prompts.GetAsync("colouring.page-list", book, cancellationToken);
            var settings = await defaults.GetAsync(cancellationToken);
            // The brand's heroes, with their superhero outfits in a superhero book.
            var brandHeroes = settings.HeroesFor(book);
            var team = book.KiteSquad ? await squad.MembersAsync(cancellationToken) : [];
            var stars = team.Count > 0 ? KiteSquadCast.Describe(team) : brandHeroes;
            var values = new Dictionary<string, string>
            {
                ["heroes"] = stars.Length > 0 ? stars : "none",
                ["theme"] = book.Theme,
                ["idea"] = book.Idea + (string.IsNullOrWhiteSpace(note) ? "" : $" Owner's note for this try: {note}"),
                ["ageRange"] = book.AgeRange,
                ["count"] = book.PageCount.ToString(),
                ["Language"] = book.Language,
                ["HeroPlan"] = HeroPresenceRules.PlanText(book.HeroPresence, book.PageCount),
                ["Superheroes"] = book.Superheroes && brandHeroes.Length > 0 ? settings.SuperheroRules : "",
                ["BookKind"] = "",
            };
            if (book.Type == BookType.ColourByExample)
            {
                values["BookKind"] = (await prompts.GetAsync("example.page-plan", book, cancellationToken)).Text.Trim();
                values["HeroPlan"] = ColourExample.PlanText(book.HeroPresence, book.PageCount);
            }

            var grownUp = await GrownUpAsync(book, book.Type == BookType.HowToDraw ? "grownup.steps-plan" : "grownup.plan", cancellationToken);

            if (book.KiteSquad)
            {
                values["HeroPlan"] = await squad.PagePlanAsync(cancellationToken);
            }

            var fromLibrary = LibraryStars.HasOwnPages(book.Type) ? library.Members(book) : [];
            if (fromLibrary.Count > 0)
            {
                values["BookKind"] = await library.DrawingPlanAsync(book, cancellationToken);
                values["HeroPlan"] = book.LibraryThingIds is null ? LibraryStars.HeroPlan : ThingRules.HeroPlan;
            }
            else if (book.Type == BookType.HowToDraw)
            {
                // What each subject of a "how to draw" book must be: one simple thing, drawn in steps.
                var rule = await prompts.GetAsync("howtodraw.page-plan", book, cancellationToken);
                values["BookKind"] = rule.Render(new Dictionary<string, string> { ["steps"] = HowToDraw.Steps(book.AgeRange).ToString() }).Trim();
            }

            if (book.Type == BookType.ColourByExample)
            {
                // The app gives every page its own view and colours; the AI finds a scene that fits them.
                var looks = new List<string>();
                for (var number = 1; number <= book.PageCount; number++)
                {
                    var look = await PageLookAsync(number, cancellationToken);
                    looks.Add($"Page {number}: {look.View}; {look.Colours}.");
                }

                values["BookKind"] += " " + (await prompts.GetAsync("example.variety-plan", book, cancellationToken)).Render(new Dictionary<string, string> { ["looks"] = string.Join(" ", looks) }).Trim();
            }

            // A story of the story library: its scenes are the pages.
            values["BookKind"] = (values["BookKind"] + await library.RetellingAsync(book, null, cancellationToken) + grownUp).Trim();

            var result = await ai.PromptJsonAsync(book.Id, "page list", template, values, cancellationToken: cancellationToken);
            var plan = WithoutRepeatedFacts(ParsePageList(result.Text, book.PageCount));
            if (fromLibrary.Count > 0)
            {
                // The app, not the AI, decides who gets a page, so nobody the owner chose is left out.
                plan = plan with { Hero = null, Pages = library.WithFacts(book, PagesOf(fromLibrary, plan.Pages, book.PageCount, library.OnePageOnly(book))) };
            }

            // Without brand heroes every page is a "hero" page (an invented hero, or none at all, is planned by the AI).
            // A page of the team shows the members its subject names; one that names nobody shows only the theme.
            var withHeroes = book.KiteSquad
                ? plan.Pages.Select(p => KiteSquad.On(team, p.Subject).Count > 0).ToList()
                : brandHeroes.Length > 0
                ? HeroPresenceRules.Assign(book.HeroPresence, plan.Pages.Count, plan.Pages.Select(p => p.WithHeroes).ToList())
                // Without the brothers by choice (a book for adults), a page of these books has its own character.
                : Enumerable.Repeat(book.HeroPresence != HeroPresence.None || (fromLibrary.Count == 0 && book.Type == BookType.Colouring), plan.Pages.Count).ToList();

            if (string.IsNullOrWhiteSpace(book.Title) && !string.IsNullOrWhiteSpace(plan.Title))
            {
                book.Title = Truncate(plan.Title, 200);
            }

            if (string.IsNullOrWhiteSpace(book.Subtitle) && !string.IsNullOrWhiteSpace(plan.Subtitle))
            {
                book.Subtitle = Truncate(plan.Subtitle, 200);
            }

            // The look of the book, made before anything is saved, so a bad answer leaves nothing half-made.
            var bible = await VisualBibleForAsync(book, plan, brandHeroes, note, cancellationToken, cast: team.Count > 0 ? team : null);

            var version = new BookVersion
            {
                BookId = book.Id,
                Number = (book.Versions.Count == 0 ? 0 : book.Versions.Max(v => v.Number)) + 1,
                VisualBibleJson = bible.ToJson(),
                Notes = string.IsNullOrWhiteSpace(note) ? "Page list for Gate 1" : $"New page list: {note}",
                ManuscriptJson = result.Text,
                // The brand's own heroes, word for word, so every picture is drawn from the same description.
                Hero = stars.Length > 0 ? Truncate(stars, BookVersion.MaxHeroLength) : plan.Hero is null ? null : Truncate(plan.Hero, BookVersion.MaxHeroLength),
                HelpsKids = plan.Helps.Count == 0 ? null : Truncate(string.Join('\n', plan.Helps), BookVersion.MaxHelpsKidsLength),
                PrintableWordsJson = safety.Check(string.Join(" ", plan.Printable.All.Select(w => w.Text))).Count == 0 ? plan.Printable.ToJson() : null,
                BackCoverText = plan.Blurb is null ? null : Truncate(plan.Blurb, 1000),
                Pages = plan.Pages.Select((p, i) => new Page
                {
                    Number = i + 1,
                    Subject = Truncate(p.Subject, 500),
                    Name = p.Name is null ? null : Truncate(p.Name, Page.MaxNameLength),
                    Fact = p.Fact is null ? null : Truncate(p.Fact, Page.MaxFactLength),
                    WithHeroes = withHeroes[i],
                }).ToList(),
            };
            db.BookVersions.Add(version);
            book.Versions.Add(version);
            ApplySubjectChecks(version);
            await db.SaveChangesAsync(cancellationToken);

            // Optionally one sample drawing so the owner can judge the style before paying for the rest.
            // Off by default (Settings → Page style): then nothing is drawn until the idea is approved.
            // A colouring book with examples always shows one real pair: the page to colour is only as good as the outlines.
            if (book.Type == BookType.ColourByExample || (await defaults.GetAsync(cancellationToken)).SampleAtGate1)
            {
                await DrawSampleAsync(book, version.Pages[0], cancellationToken);
            }

            book.StatusNote = null;
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (SpendLimitException ex)
        {
            await NoteAsync(book, ex.Message, cancellationToken);
        }
        catch (AiServiceException ex)
        {
            await StopAsync(book, ex, cancellationToken);
        }
    }

    private async Task DrawSampleAsync(Book book, Page page, CancellationToken cancellationToken)
    {
        await DrawPageAsync(book, page, note: null, cancellationToken, AssetOrigins.First);
        page.Checks = [.. page.Checks.Where(c => c.Name is "Safe subject" or "Not a repeat"), .. await CheckImageAsync(book, page, cancellationToken)];
    }

    /// <summary>Gate 1: draws only the missing sample page of a book whose page list is there.</summary>
    public async Task DrawSampleAsync(Guid bookId, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        if (book.Status != BookStatus.Idea || book.CurrentVersion?.Pages.OrderBy(p => p.Number).FirstOrDefault() is not { ImageAssetId: null } page)
        {
            return;
        }

        try
        {
            await DrawSampleAsync(book, page, cancellationToken);
            book.StatusNote = null;
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (SpendLimitException ex)
        {
            await NoteAsync(book, ex.Message, cancellationToken);
        }
        catch (AiServiceException ex)
        {
            await StopAsync(book, ex, cancellationToken);
        }
    }

    /// <summary>The book's visual bible: a series book starts from the bible of the series' latest book approved at
    /// Gate 1 (no AI call); any other book gets one from <c>book.visual-bible</c>. The brand's heroes always replace
    /// the characters, word for word.</summary>
    internal async Task<VisualBible> VisualBibleForAsync(Book book, PlannedBook plan, string brandHeroes, string? note, CancellationToken cancellationToken, bool alwaysNew = false, IReadOnlyList<BibleCharacter>? cast = null)
    {
        var style = book.KiteSquad ? await squad.StyleAsync(cancellationToken)
            : book.AnimeStyle ? (await prompts.GetAsync("anime.style", cancellationToken)).Text.Trim() : "";
        if (!alwaysNew && string.IsNullOrWhiteSpace(note) && await SeriesBibleAsync(book, cancellationToken) is { } copied)
        {
            return KiteSquad.InStyle(copied, style).WithCast(brandHeroes, cast) with { PageColours = ColourPages(book.Type) };
        }

        var template = await prompts.GetAsync("book.visual-bible", book, cancellationToken);
        var values = new Dictionary<string, string>
        {
            ["type"] = book.TypeLabel.ToLowerInvariant(),
            ["pictures"] = book.Type == BookType.Comic ? ComicPictures : BookTypes.IsStory(book.Type) ? StoryPictures : book.Type == BookType.ColourByExample ? GrownUps.Are(book.AgeRange) ? ExamplePictures.Replace("cartoon", "picture", StringComparison.Ordinal) : ExamplePictures : LineArtPictures,
            ["ageRange"] = book.AgeRange,
            ["theme"] = book.Theme,
            ["idea"] = book.Idea,
            ["title"] = string.IsNullOrWhiteSpace(book.Title) ? plan.Title ?? "" : book.Title,
            ["heroes"] = MainCharacters(brandHeroes, plan.Hero, cast),
            ["subjects"] = string.Join("; ", plan.Pages.Take(12).Select(p => p.Subject)),
            ["note"] = $"{(style.Length == 0 ? "" : $"The book's art style is fixed, and everything you write must fit it: {style}")} {(string.IsNullOrWhiteSpace(note) ? "" : $"Owner's note for this try: {note}")}{await GrownUpAsync(book, "grownup.style", cancellationToken)}".Trim(),
        };
        var result = await ai.PromptJsonAsync(book.Id, "visual bible", template, values, cancellationToken: cancellationToken);
        var bible = VisualBible.Parse(result.Text)
            ?? throw new AiServiceException("The AI's look of the book couldn't be read.", badAnswer: true);
        return KiteSquad.InStyle(bible, style).WithCast(brandHeroes, cast) with { PageColours = ColourPages(book.Type) };
    }

    private static bool ColourPages(BookType type) => BookTypes.IsStory(type) || type == BookType.ColourByExample;

    private static string MainCharacters(string brandHeroes, string? planned, IReadOnlyList<BibleCharacter>? cast)
    {
        var text = $"{brandHeroes} {string.Join(" ", (cast ?? []).Select(c => c.Describe()))}".Trim();
        return text.Length > 0 ? text : string.IsNullOrWhiteSpace(planned) ? "none" : planned;
    }

    /// <summary>What the pages of each kind of book look like, for the visual bible's prompt.</summary>
    private const string StoryPictures = "every page and the cover are full-colour illustrations, one scene each, with a calm area for the printed words";
    private const string ComicPictures = "every page is a full-colour comic page of a few panels, and the cover is in full colour";
    private const string ExamplePictures = "every page is a flat-colour cartoon with bold black outlines around every shape and no shading, because the same picture is printed small in colour and large as outlines to colour; every page has its own view, time of day, weather and colours, chosen by the app, so no rule, background or world entry may fix those; the cover is in full colour";
    private const string LineArtPictures = "the pages are black outlines on white with no colour or shading; only the cover is in colour";

    /// <summary>Gate 1 "New look": writes only a new visual bible (one guarded text call) into a new version. The
    /// page list, the sample page and everything else stay as they are.</summary>
    public async Task RedoVisualBibleAsync(Guid bookId, string? note, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        if (book.Status != BookStatus.Idea || book.CurrentVersion is not { } current)
        {
            return;
        }

        try
        {
            var brandHeroes = (await defaults.GetAsync(cancellationToken)).HeroesFor(book);
            var plan = new PlannedBook(book.Title, book.Subtitle, current.Hero, null,
                current.Pages.OrderBy(p => p.Number).Select(p => new PlannedPage(p.Subject, p.Name, p.Fact, p.WithHeroes)).ToList());
            var bible = await VisualBibleForAsync(book, plan, brandHeroes, note, cancellationToken, alwaysNew: true,
                cast: BookTypes.IsStory(book.Type) || book.KiteSquad ? current.VisualBible?.OwnCast : null);
            var next = current.CopyAsNext(string.IsNullOrWhiteSpace(note) ? "New look of the book" : $"New look of the book: {Truncate(note.Trim(), 300)}");
            next.VisualBibleJson = bible.ToJson();
            db.BookVersions.Add(next);
            book.Versions.Add(next);
            book.StatusNote = null;
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (SpendLimitException ex)
        {
            await NoteAsync(book, ex.Message, cancellationToken);
        }
        catch (AiServiceException ex)
        {
            await StopAsync(book, ex, cancellationToken);
        }
    }

    /// <summary>The bible of the latest other book in the same series that the owner approved at Gate 1, as
    /// approved. Null when the book is in no series or no such book has a bible.</summary>
    private async Task<VisualBible?> SeriesBibleAsync(Book book, CancellationToken cancellationToken)
    {
        if (book.SeriesId is not { } seriesId)
        {
            return null;
        }

        // Only from books with the same kind of pictures: the look of a black-and-white colouring book would spoil a
        // colour story in the same series, and a comic is not painted like a picture story. The anime style stays in its own books.
        BookType[] alike = book.Type switch
        {
            BookType.PictureStory or BookType.StoryCollection => [BookType.PictureStory, BookType.StoryCollection],
            BookType.Comic => [BookType.Comic],
            BookType.ColourByExample => [BookType.ColourByExample],
            _ => [BookType.Colouring, BookType.HowToDraw, BookType.Activity],
        };
        var approved = await db.Approvals.AsNoTracking()
            .Where(a => a.Gate == 1 && a.Decision == ApprovalDecision.Approved && a.BookId != book.Id)
            .Join(db.Books.Where(b => b.SeriesId == seriesId && b.AnimeStyle == book.AnimeStyle && alike.Contains(b.Type)), a => a.BookId, b => b.Id, (a, b) => a)
            .OrderByDescending(a => a.At)
            .Select(a => new { a.BookId, a.VersionNumber })
            .Take(10)
            .ToListAsync(cancellationToken);
        foreach (var a in approved)
        {
            var json = await db.BookVersions.AsNoTracking()
                .Where(v => v.BookId == a.BookId && v.Number == a.VersionNumber)
                .Select(v => v.VisualBibleJson)
                .FirstOrDefaultAsync(cancellationToken);
            if (VisualBible.Parse(json) is { } bible)
            {
                return bible;
            }
        }

        return null;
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
            if (MadeBook.Of(book) == MadeBookKind.Learning)
            {
                await EnsureLearningSheetsAsync(book, version, cancellationToken);
            }
            else if (book.Type == BookType.Activity)
            {
                // One sticker sheet for the whole book, before any page that uses its stickers.
                await EnsureStickerSheetAsync(book, version, cancellationToken);
            }

            var waiting = 0;
            foreach (var page in PagesToDraw(version))
            {
                try
                {
                    await DrawPageAsync(book, page, note: null, cancellationToken, AssetOrigins.First);
                }
                catch (AiServiceException ex) when (ex.SafetyRefused)
                {
                    await RefusedAsync(book, page, ex, cancellationToken);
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
                await WaitForPicturesAsync(book, waiting, redrawing: false, cancellationToken);
                return;
            }

            if (await StoppedByRefusalsAsync(book, version, cancellationToken))
            {
                return;
            }

            if (version.CoverArtAssetId is null && (await defaults.GetAsync(cancellationToken)).ColourCover)
            {
                book.StatusNote = "Painting the colour cover picture";
                var art = await FirstCoverAsync(book, version, () => PaintCoverAsync(book, version, null, cancellationToken));
                version.CoverArtAssetId = art?.Id;
                if (art?.CheckPassed == false)
                {
                    version.CoverPageNumber ??= 1;
                    db.Alerts.Add(new Alert
                    {
                        Level = AlertLevel.Warning,
                        BookId = book.Id,
                        At = clock.GetUtcNow(),
                        Message = $"The colour cover picture for \"{book.Title}\" failed its check ({art.CheckNotes}). Page 1 is on the cover for now; make another cover option in the cover editor.",
                    });
                }

                await db.SaveChangesAsync(cancellationToken);
            }

            await CheckAllAsync(book, version, cancellationToken);

            // Automatic checks failed on some pages: redraw them once without bothering the owner. (The small pictures of a learning
            // book were drawn again with their sheet.)
            var maxRedos = (await settings.GetSpendLimitsAsync(cancellationToken)).RedosPerPage;
            var failed = version.Pages.Where(p => p.Flagged && p.CanAutoRedo(maxRedos) && ImageCheckFailed(p) && ActivitySpec.Parse(p.Text)?.Pictures is null).ToList();
            if (failed.Count > 0)
            {
                book.MoveTo(BookStatus.ChecksFailed, $"{failed.Count} page(s) failed checks; redrawing");
                await db.SaveChangesAsync(cancellationToken);
                book.MoveTo(BookStatus.Generating, "Redrawing pages that failed checks");
                var always = (await prompts.GetAsync(book.Type == BookType.ColourByExample ? "example.auto-redraw" : "colouring.auto-redraw", book, cancellationToken)).Text;
                var fixes = (await prompts.GetAsync("picture.fixes", book, cancellationToken)).Text;
                foreach (var page in failed)
                {
                    var before = ReplacedPicture.Of(page);
                    var correction = PictureCorrection.For([.. page.Checks.Where(c => c.Failed && !c.Unanswered && !SubjectChecks.Contains(c.Name)).Select(c => (c, (IReadOnlyList<string>)(c.Issues ?? [])))], fixes, always);
                    // An automatic redraw doesn't use up the owner's redraws (RedoCount); it has its own small cap.
                    page.AutoRedoCount += RedoCost(book, page);
                    try
                    {
                        await DrawPageAsync(book, page, correction.Note, cancellationToken, AssetOrigins.Automatic, correction.Reason);
                    }
                    catch (AiServiceException ex) when (ex.SafetyRefused)
                    {
                        // The first picture stays, with its failed check, and the owner decides at Gate 2.
                        await KeptPictureAsync(book, page, ex, cancellationToken);
                        continue;
                    }
                    catch (PictureWaitingException)
                    {
                        page.AutoRedoCount -= RedoCost(book, page);
                        waiting++;
                        continue;
                    }

                    ReplacedPicture.Remember(page, before);
                    await db.SaveChangesAsync(cancellationToken);
                }

                if (waiting > 0)
                {
                    await WaitForPicturesAsync(book, waiting, redrawing: true, cancellationToken);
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
            await NoteAsync(book, ex.Message, cancellationToken);
        }
        catch (AiServiceException ex)
        {
            await StopAsync(book, ex, cancellationToken);
        }
    }

    /// <summary>The book's half-price pictures are ordered but not all ready: <c>PictureOrders</c> starts the work again
    /// when they are. The note must not start with "Waiting:", which means that the book needs the owner.</summary>
    internal async Task WaitForPicturesAsync(Book book, int count, bool redrawing, CancellationToken cancellationToken)
    {
        book.StatusNote = $"{(redrawing ? "Redrawing" : "Drawing")} {count} {(count == 1 ? "picture" : "pictures")}{PictureOrder.WaitingWords} This can take up to 24 hours, and the book goes on by itself";
        await db.SaveChangesAsync(cancellationToken);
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
            var maxRedos = (await settings.GetSpendLimitsAsync(cancellationToken)).RedosPerPage;
            var kept = new List<int>();
            var (redrawn, locked) = (new HashSet<int>(), new HashSet<int>());
            foreach (var page in version.Pages.Where(p => p.RedoRequested).ToList())
            {
                if (await PictureToRedrawAsync(book, page, cancellationToken) is { } place)
                {
                    // A learning page: one of its small pictures is drawn again, once for all the pages that show it.
                    if (page.CanRedo(maxRedos) && !redrawn.Contains(place))
                    {
                        page.RedoCount++;
                        try
                        {
                            locked.UnionWith(await RedrawSmallPictureAsync(book, version, place, page.RedoNote, cancellationToken));
                            redrawn.Add(place);
                        }
                        catch (AiServiceException ex) when (ex.SafetyRefused)
                        {
                            page.RedoCount--;
                            kept.Add(page.Number);
                            await KeptPictureAsync(book, page, ex, cancellationToken);
                        }
                    }

                    page.RedoRequested = false;
                    page.RedoSubject = null;
                    await db.SaveChangesAsync(cancellationToken);
                    continue;
                }

                var subject = page.Subject;
                if (page.CanRedo(maxRedos) || (RedoCost(book, page) == 0 && !page.Locked))
                {
                    if (!string.IsNullOrWhiteSpace(page.RedoSubject))
                    {
                        page.Subject = Truncate(page.RedoSubject.Trim(), 500);
                    }

                    page.RedoCount += RedoCost(book, page);
                    try
                    {
                        await DrawPageAsync(book, page, page.RedoNote, cancellationToken, AssetOrigins.Owner);
                    }
                    catch (AiServiceException ex) when (ex.SafetyRefused)
                    {
                        // The earlier picture stays with its own description, and the try isn't counted.
                        (page.Subject, page.RedoCount) = (subject, page.RedoCount - RedoCost(book, page));
                        kept.Add(page.Number);
                        await KeptPictureAsync(book, page, ex, cancellationToken);
                    }
                }

                page.RedoRequested = false;
                page.RedoSubject = null;
                await db.SaveChangesAsync(cancellationToken);
            }

            await CheckAllAsync(book, version, cancellationToken);
            await LayoutAsync(book, version, cancellationToken);
            book.MoveTo(BookStatus.DraftReady, $"{RedrawnNote(kept)} {LockedNote(locked)}".Trim() is { Length: > 0 } after ? after : null);
            db.Alerts.Add(new Alert { Level = AlertLevel.Info, BookId = book.Id, At = clock.GetUtcNow(), Message = $"Redrawn pages ready: {book.Title}" });
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (SpendLimitException ex)
        {
            await NoteAsync(book, ex.Message, cancellationToken);
        }
        catch (AiServiceException ex)
        {
            await StopAsync(book, ex, cancellationToken);
        }
    }

    /// <summary>Lays out the print interior, full cover, front-cover image and printable PDF for a version.</summary>
    public async Task LayoutAsync(Book book, BookVersion version, CancellationToken cancellationToken = default)
    {
        var drawings = new List<byte[]>();
        var words = new List<LayoutPage>();
        var settings = await defaults.GetAsync(cancellationToken);
        byte[]? coverArt = null;
        byte[]? rawCoverArt = null;
        var wordsInPicture = false;
        if (version.UsesCoverArt && await db.Assets.FindAsync([version.CoverArtAssetId!.Value], cancellationToken) is { } art && files.Exists(art.FilePath))
        {
            // Only a picture that was asked to paint the words gets them left off the print; older pictures
            // (and pictures made with the switch off) keep the printed words.
            wordsInPicture = settings.FullPictureCover && CoverLayoutPrompt.HasPaintedWords(art.Prompt);
            // KDP wants 300 DPI: a smaller picture is enlarged smoothly for print.
            coverArt = await files.ReadAsync(art.FilePath, cancellationToken);
            rawCoverArt = coverArt;
            if (settings.FullPictureCover)
            {
                // Cut to the front's shape mostly from the bottom, so the scene sits lower and the printed header
                // stays over the open sky at the top, then enlarge.
                coverArt = FullFrontArt(coverArt, CoverRules.FullFrontWidth / CoverRules.FullFrontHeight, wordsInPicture);
            }
            else
            {
                var (w, h) = ColourPicture.Size(coverArt);
                coverArt = ColourPicture.Enlarge(coverArt, CoverRules.UpscaleFactor(w, h), CoverRules.PrintDpi);
            }
        }

        var coverIndex = 0;
        var examples = book.Type == BookType.ColourByExample ? new List<LayoutExample>() : null;
        var texts = settings.Texts.For(book).ForReaders(book.AgeRange);
        var activityBook = book.Type == BookType.Activity;
        var answers = new List<LayoutAnswer>();
        foreach (var page in version.Pages.OrderBy(p => p.Number))
        {
            var asset = page.Image ?? (page.ImageAssetId is { } id ? await db.Assets.FindAsync([id], cancellationToken) : null);
            if (asset is not null && files.Exists(asset.FilePath))
            {
                if (page.Number == (version.CoverPageNumber ?? 1))
                {
                    coverIndex = drawings.Count;
                }

                drawings.Add(await files.ReadAsync(asset.FilePath, cancellationToken));
                if (activityBook)
                {
                    // An activity page always has its title and its instruction (kept in the page's fact).
                    words.Add(new LayoutPage(
                        string.IsNullOrWhiteSpace(page.Name) ? null : texts.HeadingFor(page.Name.Trim()),
                        string.IsNullOrWhiteSpace(page.Fact) ? null : page.Fact.Trim()));
                    if (ActivitySpec.Parse(page.Text)?.AnswerAssetId is { } answerId && await db.Assets.FindAsync([answerId], cancellationToken) is { } answer && files.Exists(answer.FilePath))
                    {
                        answers.Add(new LayoutAnswer(drawings.Count, await files.ReadAsync(answer.FilePath, cancellationToken)));
                    }

                    continue;
                }

                if (examples is not null)
                {
                    var coloured = await files.ReadAsync(BookFiles.Coloured(asset.FilePath), cancellationToken);
                    examples.Add(new LayoutExample(coloured, ColourGuide.From(coloured, texts.GuideNames())));
                    // Also for pages traced before outlines were bold.
                    var bold = GreyBitmap.FromImageBytes(drawings[^1]);
                    ColourTrace.Embolden(bold);
                    drawings[^1] = bold.ToPng(PrintSpec.Dpi);
                }

                words.Add(new LayoutPage(
                    settings.ShowPageNames && !string.IsNullOrWhiteSpace(page.Name) ? texts.HeadingFor(page.Name.Trim()) : null,
                    settings.ShowFacts && !string.IsNullOrWhiteSpace(page.Fact) ? page.Fact.Trim() : null));
            }
        }

        if (drawings.Count == 0)
        {
            return;
        }

        var listing = book.Listings.FirstOrDefault();
        var layoutBook = new LayoutBook(
            book.Title,
            book.Subtitle,
            string.IsNullOrWhiteSpace(book.PenName) ? settings.PenName : book.PenName,
            book.AgeRange,
            clock.GetUtcNow().Year,
            listing?.AiDisclosure ?? settings.Disclosure,
            drawings,
            string.IsNullOrWhiteSpace(version.BackCoverText) ? settings.BackCoverText(drawings.Count, book.Theme, book.AgeRange, book.Type) : version.BackCoverText,
            CoverColours.For(version.CoverColour, book.Title),
            await branding.GetLogoAsync(cancellationToken),
            coverIndex,
            texts)
        {
            Pages = words,
            Printable = version.PrintableWords,
            WithHeroes = !book.KiteSquad && settings.HeroesFor(book).Length > 0,
            Activity = activityBook,
            Answers = answers,
            Steps = book.Type == BookType.HowToDraw
                ? new StepLayout(HowToDraw.Steps(book.AgeRange), settings.TraceForYoung && HowToDraw.ForYoungChildren(book.AgeRange))
                : null,
            Examples = examples ?? [],
            InteriorPageCount = examples is null ? null : ColourExample.InteriorPages(drawings.Count),
            SpinePerPage = examples is null ? null : ColourExample.SpinePerPage(ColourExample.InteriorPages(drawings.Count)),
            BlankBacks = MadeBook.BlankBacks(book.Type, book.StoryKind, settings.BlankBacks) || examples is not null,
            CoverArt = coverArt,
            BackBullets = string.IsNullOrWhiteSpace(version.HelpsKids)
                ? settings.BackBulletsFor(drawings.Count, book.Theme, book.AgeRange)
                : version.HelpsKids.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries),
            FullPicture = settings.FullPictureCover,
            WordsInPicture = wordsInPicture,
            Series = book.Series?.Name is { Length: > 0 } series ? series : null,
            Author = settings.AuthorName.Length > 0 ? settings.AuthorName : null,
            Paper = settings.Paper,
            FollowHandle = settings.FollowHandle.Length > 0 ? settings.FollowHandle : null,
            FollowQr = settings.FollowLink.Length > 0 ? QrCode.Png(settings.FollowLink) : null,
        };

        // The three long files hold every page. Two at a time: a learning book has 100 pages, and the server has two processors.
        byte[] interior = [], printable = [];
        var others = new System.Collections.Concurrent.ConcurrentDictionary<PrintableSize, byte[]>();
        List<Action> longFiles =
        [
            () => interior = ColouringBookLayout.Interior(layoutBook),
            () => printable = ColouringBookLayout.Printable(layoutBook, PrintableSize.Letter),
            .. PrintableSize.All.Where(s => s != PrintableSize.Letter).Select(size => (Action)(() =>
            {
                // Laid out for this paper, with a full-picture cover cut to its shape from the original picture.
                var sized = settings.FullPictureCover && rawCoverArt is not null
                    ? layoutBook with { CoverArt = FullFrontArt(rawCoverArt, size.Aspect, wordsInPicture) }
                    : layoutBook;
                others[size] = ColouringBookLayout.Printable(sized, size);
            })),
        ];
        await Parallel.ForEachAsync(longFiles, new ParallelOptions { MaxDegreeOfParallelism = 2, CancellationToken = cancellationToken }, (make, _) =>
        {
            make();
            return ValueTask.CompletedTask;
        });
        var cover = ColouringBookLayout.Cover(layoutBook);
        var front = ColouringBookLayout.FrontCoverImage(layoutBook);
        var preview = ColouringBookLayout.FullCoverImage(layoutBook);

        version.LookRevision = BookLook.Current;
        version.InteriorPdfPath = BookFiles.Interior(book.Id, version.Number);
        version.CoverPdfPath = BookFiles.Cover(book.Id, version.Number);
        version.PrintablePdfPath = BookFiles.Printable(book.Id, version.Number);
        await files.SaveAsync(version.InteriorPdfPath, interior, cancellationToken);
        await files.SaveAsync(version.CoverPdfPath, cover, cancellationToken);
        await files.SaveAsync(BookFiles.FrontCover(book.Id, version.Number), front, cancellationToken);
        await files.SaveAsync(version.PrintablePdfPath, printable, cancellationToken);
        foreach (var (size, file) in others)
        {
            await files.SaveAsync(BookFiles.Printable(book.Id, version.Number, size), file, cancellationToken);
        }

        await files.SavePreviewsAsync(book.Id, version.Number, ColouringBookLayout.PrintablePreviews(layoutBook, BookFiles.PreviewCount), cancellationToken);
        await files.SaveAsync(BookFiles.CoverPreview(book.Id, version.Number), preview, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>A full-picture cover's art cut to a front's shape (mostly from the bottom, so the scene sits
    /// lower and the words stay over the open sky at the top), then enlarged for print. Words painted in the picture
    /// are never cut: they get room above them instead.</summary>
    internal static byte[] FullFrontArt(byte[] art, double aspect, bool wordsInPicture)
    {
        var cut = CutToFront(art, aspect, wordsInPicture);
        var (w, h) = ColourPicture.Size(cut);
        return ColourPicture.Enlarge(cut, CoverRules.FullPictureUpscaleFactor(w, h), CoverRules.PrintDpi);
    }

    private static byte[] CutToFront(byte[] art, double aspect, bool wordsInPicture)
    {
        if (wordsInPicture)
        {
            var front = ColourPicture.Size(art).Width / aspect;
            art = ColourPicture.MakeRoomAboveWords(art, (int)Math.Ceiling(front * CoverRules.RoomAboveWords), CoverRules.PrintDpi);
        }

        return ColourPicture.CropToAspect(art, aspect, CoverRules.TopCropShare(wordsInPicture), CoverRules.PrintDpi);
    }

    /// <summary>The cover picture as the reader gets it: cut to the front's shape and without the bleed. The cover check
    /// looks at this one, because the owner's first book for adults lost the top of the brand name in the cutting.</summary>
    internal static byte[] FrontAsPrinted(byte[] art, BookType type, bool wordsInPicture)
    {
        var (width, height) = BookTypes.IsStory(type)
            ? (StoryRules.PageWidthWithBleed, StoryRules.PageHeightWithBleed)
            : (CoverRules.FullFrontWidth, CoverRules.FullFrontHeight);
        var cut = CutToFront(art, width / height, wordsInPicture);
        var (w, h) = ColourPicture.Size(cut);
        var bleed = (int)Math.Round(w * PrintSpec.Bleed / width);
        return ColourPicture.Cut(cut, 0, bleed, w - bleed, h - 2 * bleed, CoverRules.PrintDpi);
    }

    internal async Task DrawPageAsync(Book book, Page page, string? note, CancellationToken cancellationToken, string origin, string? reason = null)
    {
        var activity = book.Type == BookType.Activity ? ActivitySpec.Parse(page.Text) ?? new ActivitySpec { Seed = page.Number } : null;
        if (activity is not null && !ActivityRules.NeedsPicture(activity.Kind))
        {
            // An app-made puzzle: free, no AI call. A redo makes a new puzzle from the next seed.
            await BuildActivityPageAsync(book, page, activity, null, origin, newSeed: origin != AssetOrigins.First, cancellationToken);
            return;
        }

        if (library.FlagOn(book, page) is { Flag: { } code } flag)
        {
            await UseFlagPageAsync(book, page, flag.Name, code, origin, cancellationToken);
            return;
        }

        var howToDraw = book.Type == BookType.HowToDraw;
        var example = book.Type == BookType.ColourByExample;
        var template = await prompts.GetAsync(activity is not null ? "activity.picture" : howToDraw ? "howtodraw.steps" : example ? "example.picture" : "colouring.line-art", book, cancellationToken);
        var onPage = SquadOn(book, page);
        var withHeroes = HasHeroes(book, page);
        var tale = library.OnPage(book, page);
        var bible = book.CurrentVersion?.VisualBible;
        var look = example ? await PageLookAsync(page.Number, cancellationToken) : null;
        if (look is not null)
        {
            // Every page has its own view, light and colours, so the book's one set of them is for the cover only.
            bible = bible is null ? null : bible with { Composition = "", World = "", Palette = [], ColourUse = "", Lighting = "" };
        }

        var values = new Dictionary<string, string>(StepValues(book))
        {
            ["ageRange"] = book.AgeRange,
            ["subject"] = page.Subject,
            // A page without the heroes shows only the theme: no hero line, no hero pictures, no people.
            ["character"] = !withHeroes && ThingsOnly(book, page, tale) is { } about ? about
                : tale.Count > 0 ? HeroLine($"{(withHeroes ? Hero(book) : "")} {string.Join(" ", tale.Select(c => c.Describe()))}")
                : withHeroes ? HeroLine(book.KiteSquad ? KiteSquadCast.Describe(onPage) : Hero(book)) : example ? ColourExample.OwnCharacterLine : HeroPresenceRules.NoPeopleLine,
            ["note"] = string.IsNullOrWhiteSpace(note) ? "" : $"Change from the last try: {note}",
            // The look agreed at Gate 1. Empty for books made before the visual bible: their prompt is as before.
            ["VisualBible"] = (!withHeroes ? bible?.WithoutCharacters() : book.KiteSquad ? bible! with { Characters = [.. onPage] } : bible)?.PromptText(forCover: false) ?? "",
        };
        if (look is not null)
        {
            values["PageLook"] = (await prompts.GetAsync("example.page-look", book, cancellationToken)).Render(new Dictionary<string, string>
            {
                ["view"] = look.View,
                ["colours"] = look.Colours,
                ["clothes"] = ClothesOn(book, tale, withHeroes, look),
            }).Trim();
        }

        if (activity is not null)
        {
            values["Activity"] = ActivityRules.Label(activity.Kind);
            values["things"] = activity.Kind == ActivityKind.HiddenThings ? string.Join(", ", activity.Words) : "";
        }

        // The locked characters' pictures (none for a book without them: the request is then as before).
        var references = withHeroes ? await characters.ForBookAsync(book, forCover: false, cancellationToken, book.KiteSquad ? page.Subject : null) : BookReferences.None;
        values["References"] = references.WhoIsWho;
        var prompt = template.Render(values).Trim() + await library.AllowedAsync(book, tale, cancellationToken)
            + await GrownUpAsync(book, howToDraw ? "grownup.steps-style" : "grownup.style", cancellationToken) + await library.SacredStepsAsync(book, tale, "howtodraw.sacred", cancellationToken);
        var request = new ImageRequest(template.Key, prompt, example ? ColourExample.PictureSize : ImageWidth, example ? ColourExample.PictureSize : ImageHeight, ImageQuality.Medium, References: references.ForRequest);
        var result = await ai.ImageAsync(book.Id, $"line art page {page.Number}" + CostReport.RedrawMark(origin), request, cancellationToken, mayWait: origin != AssetOrigins.Owner);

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
            ReferenceCharacterIds = references.CharacterIds,
            Origin = origin,
            GenerationJson = PictureRecord.From(request, result, reason ?? note, references.Shown).ToJson(),
            CreatedAt = clock.GetUtcNow(),
        };
        await files.SaveAsync(BookFiles.Raw(book.Id, asset.Id), result.Png, cancellationToken);
        var cleaned = example ? ColourTrace.Lines(result.Png) : LineArtProcessor.Clean(result.Png);
        asset.Width = cleaned.Width;
        asset.Height = cleaned.Height;
        asset.FilePath = BookFiles.Page(book.Id, asset.Id);
        await files.SaveAsync(asset.FilePath, cleaned.ToPng(PrintSpec.Dpi), cancellationToken);

        db.Assets.Add(asset);
        if (activity is not null)
        {
            // The drawing is the puzzle's source; the page shows the puzzle the app builds on it.
            await BuildActivityPageAsync(book, page, activity, (asset, cleaned), origin, newSeed: false, cancellationToken);
            return;
        }

        page.Image = asset;
        page.ImageAssetId = asset.Id;
        page.Checks = [];
        logger.LogInformation("Drew page {Page} of book {BookId}", page.Number, book.Id);
    }

    /// <summary>The line about a page with things of the library and no character: what it shows, and that no people are on it
    /// when it is about nature. Null for other pages.</summary>
    private string? ThingsOnly(Book book, Page page, IReadOnlyList<BibleCharacter> onPage)
    {
        var things = library.ThingsOn(book, page);
        return things.Count == 0 || things.Count < onPage.Count ? null
            : $"The page is about {string.Join(" ", onPage.Select(m => m.Describe()))}{(things.All(ThingRules.NoPeople) ? " " + HeroPresenceRules.NoPeopleLine : "")}";
    }

    /// <summary>A flag's page: the app has it ready from the real design, because an AI often gets a flag wrong. Free, no AI call.</summary>
    private async Task UseFlagPageAsync(Book book, Page page, string name, string code, string origin, CancellationToken cancellationToken)
    {
        var picture = FlagPicture.For(code, square: book.Type == BookType.ColourByExample);
        var lines = LineArtProcessor.Clean(FlagPicture.Lines(picture));
        var asset = new Asset
        {
            BookId = book.Id,
            Kind = AssetKind.LineArt,
            Prompt = $"{name}: made by the app from the real flag, without AI",
            Model = "app",
            Width = lines.Width,
            Height = lines.Height,
            Dpi = PrintSpec.Dpi,
            Origin = origin,
            CreatedAt = clock.GetUtcNow(),
        };
        asset.FilePath = BookFiles.Page(book.Id, asset.Id);
        await files.SaveAsync(BookFiles.Raw(book.Id, asset.Id), picture, cancellationToken);
        await files.SaveAsync(asset.FilePath, lines.ToPng(PrintSpec.Dpi), cancellationToken);
        db.Assets.Add(asset);
        page.Image = asset;
        page.ImageAssetId = asset.Id;
        page.Checks = [];
    }

    /// <summary>At Gate 2, paints one more cover picture for the owner to choose from, following their wish.
    /// The book stays at Gate 2; the picture is only offered, never put on the cover by itself.</summary>
    public async Task DrawCoverOptionAsync(Guid bookId, string? note, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        var version = book.CurrentVersion;
        if (book.Status != BookStatus.DraftReady || version is null)
        {
            return;
        }

        var made = await db.Assets.CountAsync(a => a.BookId == book.Id && a.Kind == AssetKind.Cover, cancellationToken);
        if (made >= 1 + CoverRules.MaxExtraCoverPictures)
        {
            book.StatusNote = "This book already has the most cover pictures allowed.";
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        try
        {
            var art = await PaintAnotherCoverAsync(book, version, note, cancellationToken);
            book.StatusNote = art.CheckPassed == false
                ? $"The new cover picture failed its check ({art.CheckNotes}), so it can't be used."
                : "A new cover option is ready. Pick it under \"Picture on the front\" in the cover editor.";
            db.Alerts.Add(new Alert
            {
                Level = art.CheckPassed == false ? AlertLevel.Warning : AlertLevel.Info,
                BookId = book.Id,
                At = clock.GetUtcNow(),
                Message = $"{book.StatusNote} ({book.Title})",
            });
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (SpendLimitException ex)
        {
            await NoteAsync(book, ex.Message, cancellationToken);
        }
        catch (AiServiceException ex)
        {
            await StopAsync(book, ex, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not AiServiceException)
        {
            // Don't leave the cover editor waiting for ever; the job queue may still retry once.
            await NoteAsync(book, "the cover picture could not be painted. Try again.", cancellationToken);
            throw;
        }
    }

    /// <summary>One more cover picture of a finished draft. A picture story's cover is painted from its own prompt, with the
    /// story chart so it matches the pages.</summary>
    internal async Task<Asset> PaintAnotherCoverAsync(Book book, BookVersion version, string? note, CancellationToken cancellationToken) =>
        BookTypes.IsStory(book.Type)
            ? await PaintCoverAsync(book, version, note, cancellationToken, book.Type == BookType.Comic ? "comic.cover-art" : "story.cover-art", await StoryChartAsync(version, cancellationToken))
            : await PaintCoverAsync(book, version, note, cancellationToken);

    /// <summary>One page's own view and colours in a "colouring with example" book. <paramref name="Clothes"/> is the colour a
    /// library character wears there.</summary>
    internal sealed record PageLook(string View, string Colours, string Clothes);

    /// <summary>The look of a page, from the lists in the prompts <c>example.views</c> and <c>example.colours</c>. The lists have
    /// different lengths, so a view and a set of colours meet again only after many pages.</summary>
    internal async Task<PageLook> PageLookAsync(int number, CancellationToken cancellationToken)
    {
        var views = Lines((await prompts.GetAsync("example.views", cancellationToken)).Text);
        var colours = Lines((await prompts.GetAsync("example.colours", cancellationToken)).Text);
        var colour = colours.Count == 0 ? "" : colours[(number - 1) % colours.Count];
        var parts = colour.Split('|', StringSplitOptions.TrimEntries);
        return new(views.Count == 0 ? "" : views[(number - 1) % views.Count], parts[0], parts.Length > 1 ? parts[1] : "");

        static List<string> Lines(string text) => [.. text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)];
    }

    /// <summary>A library character with several pages wears another colour on each. The brand's heroes keep their clothes.</summary>
    private static string ClothesOn(Book book, IReadOnlyList<BibleCharacter> tale, bool withHeroes, PageLook look) =>
        tale.Count != 1 || withHeroes || look.Clothes.Length == 0 || LibraryStars.Ids(book.LibraryCharacterIds).Count >= book.PageCount || string.IsNullOrWhiteSpace(tale[0].Clothes)
            ? ""
            : $"On this page the cloth {tale[0].Name} wears is {look.Clothes}, in place of the clothes colour given above; everything else about {tale[0].Name} stays the same.";

    /// <summary>The extra words for a book for adults, with a space in front. Empty in children's books.</summary>
    private async Task<string> GrownUpAsync(Book book, string prompt, CancellationToken cancellationToken) =>
        GrownUps.Are(book.AgeRange) ? " " + (await prompts.GetAsync(prompt, cancellationToken)).Text.Trim() : "";

    /// <summary>A fact is printed once: a page that repeats an earlier page's fact goes without one.</summary>
    internal static PlannedBook WithoutRepeatedFacts(PlannedBook plan)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return plan with { Pages = [.. plan.Pages.Select(p => p.Fact is null || seen.Add(p.Fact.Trim().TrimEnd('.')) ? p : p with { Fact = null })] };
    }

    /// <summary>How many library characters stand on the cover of a drawing book.</summary>
    private const int CoverCharacters = 3;

    /// <summary>One colour cover picture: one paid picture and one check, with the result kept on the picture.</summary>
    internal async Task<Asset> PaintCoverAsync(Book book, BookVersion version, string? note, CancellationToken cancellationToken, string promptKey = "colouring.cover-art", IReadOnlyList<byte[]>? extraReferences = null, int width = ImageWidth, int height = ImageHeight)
    {
        var template = await prompts.GetAsync(promptKey, book, cancellationToken);
        // A cover for adults has only the book's own characters.
        var noBrothers = GrownUps.NewCoverWithoutBrothers(book);
        var hero = noBrothers ? "" : version.Hero;
        var bible = noBrothers && version.VisualBible is { } full ? full with { Characters = [.. full.OwnCast] } : version.VisualBible;
        // The cover of a drawing book shows some of its characters as they look inside.
        var tale = LibraryStars.HasOwnPages(book.Type) ? library.CoverMembers(book).Take(CoverCharacters).Select(c => c.Describe()).ToList() : [];
        // A flag or a real person is never on the cover.
        var things = tale.Count == 0 && library.Members(book).Count > 0 ? [ThingRules.CoverScene]
            : MadeBook.Of(book) == MadeBookKind.Learning ? StickerNames(version).Take(4)
            : version.Pages.OrderBy(p => p.Number).Take(4).Select(p => p.Name ?? p.Subject);
        if (string.IsNullOrWhiteSpace(hero) && tale.Count > 0)
        {
            hero = string.Join(" ", tale);
            tale = [];
        }

        var subjects = tale.Count > 0 ? tale : things;
        var values = new Dictionary<string, string>
        {
            ["ageRange"] = book.AgeRange,
            ["theme"] = book.Theme,
            ["title"] = book.Title,
            ["hero"] = string.IsNullOrWhiteSpace(hero) ? "a happy scene" : hero,
            ["subjects"] = HistoryRules.IsHistory(book) ? HistoryRules.CoverScene : string.Join(", ", subjects),
            ["note"] = string.IsNullOrWhiteSpace(note) ? "" : $"The owner asks for: {note.Trim()}",
            ["VisualBible"] = bible?.PromptText(forCover: true) ?? "",
        };
        var references = noBrothers ? BookReferences.None : await characters.ForBookAsync(book, forCover: true, cancellationToken);
        values["References"] = references.WhoIsWho;
        var pictures = references.Pictures.ToList();
        if (extraReferences is not null)
        {
            pictures.AddRange(extraReferences);
        }

        var settings = await defaults.GetAsync(cancellationToken);
        values["CoverLayout"] = "";
        values["CoverText"] = CoverLayoutPrompt.NoText;
        IReadOnlyList<string>? paintedWords = null;
        if (settings.FullPictureCover)
        {
            // The words and logo are printed over the picture: tell the model where, so it leaves that part open
            // and keeps the characters below it. The logo goes last, for colours only; it is never redrawn.
            var logo = await branding.GetLogoAsync(cancellationToken);
            if (logo is not null)
            {
                pictures.Add(logo);
            }

            var series = book.SeriesId is { } seriesId ? await db.Series.Where(x => x.Id == seriesId).Select(x => x.Name).FirstOrDefaultAsync(cancellationToken) : null;
            var brand = string.IsNullOrWhiteSpace(book.PenName) ? settings.PenName : book.PenName;
            if (settings.CoverWordsInPicture)
            {
                // The owner's choice (Settings): the AI paints the words as in their sample covers, and the
                // cover check below reads them back so a spelling mistake is flagged.
                var ribbon = string.IsNullOrWhiteSpace(series) ? settings.Texts.ForReaders(book.AgeRange).BrandTagline : series;
                paintedWords = CoverLayoutPrompt.PaintedWords(brand, ribbon, book.Title, book.Subtitle);
                values["CoverLayout"] = CoverLayoutPrompt.ForPaintedWords(brand, ribbon, book.Title, book.Subtitle, book.AgeRange, logo is not null,
                    !string.IsNullOrWhiteSpace(settings.AuthorName),
                    // A story's square front is cut differently.
                    BookTypes.IsStory(book.Type) ? 0 : (int)Math.Round(100 * (1 - width / (CoverRules.FullFrontWidth / CoverRules.FullFrontHeight) / height)));
                values["CoverText"] = CoverLayoutPrompt.OnlyListedWords;
            }
            else
            {
                values["CoverLayout"] = CoverLayoutPrompt.For(brand, series, book.Title, book.Subtitle, book.AgeRange, logo is not null);
            }
        }

        var request = new ImageRequest(template.Key, template.Render(values).Trim() + await library.CoverAllowedAsync(book, cancellationToken) + await GrownUpAsync(book, "grownup.style", cancellationToken), width, height, ImageQuality.Medium, References: pictures.Count == 0 ? null : pictures);
        var result = await ai.ImageAsync(book.Id, "colour cover picture", request, cancellationToken);

        var size = ColourPicture.Size(result.Png);
        var asset = new Asset
        {
            BookId = book.Id,
            Kind = AssetKind.Cover,
            Prompt = request.Prompt,
            PromptKey = template.Key,
            PromptVersion = template.Version,
            Model = result.Model,
            Seed = result.Seed,
            Width = size.Width,
            Height = size.Height,
            Dpi = CoverRules.EffectiveDpi(size.Width, size.Height),
            ReferenceCharacterIds = references.CharacterIds,
            GenerationJson = PictureRecord.From(request, result).ToJson(),
            CreatedAt = clock.GetUtcNow(),
        };
        asset.FilePath = BookFiles.CoverArt(book.Id, asset.Id);
        await files.SaveAsync(asset.FilePath, result.Png, cancellationToken);
        db.Assets.Add(asset);

        await CheckCoverAsync(book, asset, result.Png, paintedWords, cancellationToken);
        return asset;
    }

    /// <summary>The cover check (one small vision call): safe for children, the painted words spelled right, sharp
    /// enough to print. The result and its reason are kept on the picture.</summary>
    private async Task CheckCoverAsync(Book book, Asset asset, byte[] png, IReadOnlyList<string>? paintedWords, CancellationToken cancellationToken)
    {
        var check = await prompts.GetAsync("colouring.cover-check", book, cancellationToken);
        var checkValues = new Dictionary<string, string>
        {
            ["ageRange"] = book.AgeRange,
            ["theme"] = book.Theme,
            ["TextRule"] = CoverLayoutPrompt.TextRule(paintedWords),
            ["CostumeRule"] = CostumeRule(book),
        };
        // The AI judges the front as it is printed, after the app's cutting, not the whole painted picture.
        var seen = (await defaults.GetAsync(cancellationToken)).FullPictureCover ? FrontAsPrinted(png, book.Type, paintedWords is { Count: > 0 }) : png;
        var vision = await ai.VisionAsync(book.Id, "cover picture check", new VisionRequest(check.Key, check.Render(checkValues) + await library.CoverAllowedAsync(book, cancellationToken) + await GrownUpAsync(book, "grownup.check", cancellationToken), seen), cancellationToken);
        var size = ColourPicture.Size(png);
        var sharpEnough = CoverRules.EffectiveDpi(size.Width, size.Height) >= CoverRules.MinPictureDpi;
        asset.CheckPassed = vision.Passed && sharpEnough;
        asset.CheckNotes = vision.Passed && !sharpEnough ? "the picture is too small to print sharply" : Truncate(vision.Notes, 300);
    }

    /// <summary>At Gate 2, checks a cover picture again (one small vision call, no new picture), for example after
    /// the check's wording was improved. A picture that now passes can be picked in the cover editor.</summary>
    public async Task RecheckCoverAsync(Guid bookId, Guid assetId, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        var asset = await db.Assets.FirstOrDefaultAsync(a => a.Id == assetId && a.BookId == bookId && a.Kind == AssetKind.Cover, cancellationToken)
            ?? throw new InvalidOperationException("Cover picture not found.");
        if (book.Status != BookStatus.DraftReady)
        {
            throw new InvalidOperationException("Cover pictures can only be checked again while the draft waits at Gate 2.");
        }

        // The words this picture was asked to paint (none when it was painted without words).
        var paintedWords = CoverLayoutPrompt.HasPaintedWords(asset.Prompt) ? await CoverWordsAsync(book, cancellationToken) : null;
        await CheckCoverAsync(book, asset, await files.ReadAsync(asset.FilePath, cancellationToken), paintedWords, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>The words painted on this book's cover: brand, series or tagline, title, subtitle.</summary>
    private async Task<IReadOnlyList<string>> CoverWordsAsync(Book book, CancellationToken cancellationToken)
    {
        var settings = await defaults.GetAsync(cancellationToken);
        var series = book.SeriesId is { } seriesId ? await db.Series.Where(x => x.Id == seriesId).Select(x => x.Name).FirstOrDefaultAsync(cancellationToken) : null;
        var brand = string.IsNullOrWhiteSpace(book.PenName) ? settings.PenName : book.PenName;
        var ribbon = string.IsNullOrWhiteSpace(series) ? settings.Texts.ForReaders(book.AgeRange).BrandTagline : series;
        return CoverLayoutPrompt.PaintedWords(brand, ribbon, book.Title, book.Subtitle);
    }

    /// <summary>A picture story's chart picture as a reference list, or null when it has none.</summary>
    private async Task<IReadOnlyList<byte[]>?> StoryChartAsync(BookVersion version, CancellationToken cancellationToken) =>
        version.StoryChartAssetId is { } id && await db.Assets.FindAsync([id], cancellationToken) is { } chart && files.Exists(chart.FilePath)
            ? [await files.ReadAsync(chart.FilePath, cancellationToken)]
            : null;

    /// <summary>In a book with the anime-style team: the members the page names, with their looks. The page's words
    /// decide, so a subject changed at Gate 2 brings the right children along.</summary>
    private static IReadOnlyList<BibleCharacter> SquadOn(Book book, Page page) =>
        book.KiteSquad ? KiteSquad.On(book.CurrentVersion?.VisualBible?.OwnCast ?? [], page.Subject) : [];

    private static bool HasHeroes(Book book, Page page) => book.KiteSquad ? SquadOn(book, page).Count > 0 : page.WithHeroes;

    private string? Hero(Book book) => book.CurrentVersion?.Hero;

    /// <summary>The step-sheet grid of a "how to draw" book, for its drawing and check prompts (none otherwise).</summary>
    internal static Dictionary<string, string> StepValues(Book book)
    {
        if (book.Type != BookType.HowToDraw)
        {
            return [];
        }

        var steps = HowToDraw.Steps(book.AgeRange);
        var (columns, rows) = HowToDraw.Grid(steps);
        return new() { ["Steps"] = steps.ToString(), ["Columns"] = columns.ToString(), ["Rows"] = rows.ToString() };
    }

    /// <summary>For the picture checks: a superhero book must not look like a known superhero, nor the anime-style team
    /// or an anime-style tale like a known anime.</summary>
    internal static string CostumeRule(Book book) => book.Superheroes ? ", " + Superheroes.CheckRule : book.KiteSquad ? ", " + KiteSquad.CheckRule : book.AnimeStyle ? ", " + AnimeStyle.CheckRule : "";

    /// <summary>The line-art prompt's character line: the same look on every page, so the children recognise
    /// the heroes from page to page (the owner saw one boy's hair change between pages).</summary>
    internal static string HeroLine(string? hero) => string.IsNullOrWhiteSpace(hero)
        ? ""
        : $"Whenever the book's main characters are in the scene, draw them exactly like this, the same on every page of the book: {hero.Trim().TrimEnd('.')}. Keep each one's hairstyle, face, height and clothes exactly as described, and never give one of them the other's hair.";

    /// <summary>Checks the words of every page, and the pictures the AI has not judged yet. Each paid answer is saved
    /// at once, so a stop never pays for it twice.</summary>
    internal async Task CheckAllAsync(Book book, BookVersion version, CancellationToken cancellationToken)
    {
        ApplySubjectChecks(version);
        foreach (var page in version.Pages.Where(p => p.ImageAssetId is not null))
        {
            var asset = page.Image ?? await db.Assets.FindAsync([page.ImageAssetId!.Value], cancellationToken);
            if (page.PictureChecked && asset is not null && files.Exists(asset.FilePath))
            {
                continue;
            }

            var subjectChecks = page.Checks.Where(c => c.Name is "Safe subject" or "Not a repeat").ToList();
            page.Checks = [.. subjectChecks, .. PageCheck.KeepAccepted(page.Checks, await CheckImageAsync(book, page, cancellationToken))];
            await db.SaveChangesAsync(cancellationToken);
        }

        // Book-level text: the title and subtitle must be safe too.
        var titleProblems = safety.Check($"{book.Title} {book.Subtitle} {version.BackCoverText} {version.HelpsKids} {string.Join(" ", version.PrintableWords.All.Select(w => w.Text))}");
        if (titleProblems.Count > 0)
        {
            db.Alerts.Add(new Alert { Level = AlertLevel.Warning, BookId = book.Id, At = clock.GetUtcNow(), Message = $"Check the title of \"{book.Title}\": {string.Join("; ", titleProblems)}" });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<List<PageCheck>> CheckImageAsync(Book book, Page page, CancellationToken cancellationToken)
    {
        if (book.Type == BookType.Activity)
        {
            return await CheckActivityPageAsync(book, page, cancellationToken);
        }

        var asset = page.Image ?? await db.Assets.FindAsync([page.ImageAssetId!.Value], cancellationToken);
        if (asset is null || !files.Exists(asset.FilePath))
        {
            return [new PageCheck { Name = "Drawing", Passed = false, Detail = "The drawing file is missing" }];
        }

        if (asset.Origin != AssetOrigins.Upload && library.FlagOn(book, page) is not null)
        {
            return [new PageCheck { Name = PageCheck.Vision, Passed = true, Detail = "Made by the app from the real flag, so no AI had to check it" }];
        }

        var bytes = await files.ReadAsync(asset.FilePath, cancellationToken);
        var steps = book.Type == BookType.HowToDraw ? HowToDraw.Steps(book.AgeRange) : 1;
        var example = book.Type == BookType.ColourByExample;
        var preview = GreyBitmap.FromImageBytes(bytes);
        var coloured = example ? await files.ReadAsync(BookFiles.Coloured(asset.FilePath), cancellationToken) : null;
        var checks = coloured is null ? PageChecker.CheckImage(preview, book.AgeRange, panels: steps) : PageChecker.CheckExample(coloured, preview, book.AgeRange);

        var tale = library.OnPage(book, page);
        var template = await prompts.GetAsync(book.Type == BookType.HowToDraw ? "howtodraw.vision-check" : example ? "example.vision-check" : "colouring.vision-check", book, cancellationToken);
        var values = new Dictionary<string, string>(StepValues(book))
        {
            ["ageRange"] = book.AgeRange,
            ["subject"] = page.Subject,
            ["PeopleRule"] = HasHeroes(book, page) || example || (tale.Count > 0 && ThingsOnly(book, page, tale)?.EndsWith(HeroPresenceRules.NoPeopleLine, StringComparison.Ordinal) != true) ? "" : ", " + HeroPresenceRules.NoPeopleRule,
            ["CostumeRule"] = CostumeRule(book),
        };
        // The vision model gets a smaller copy: cheaper, and enough to judge the picture.
        var small = coloured is null ? preview.Resize(preview.Width / 3, preview.Height / 3).ToPng(100) : ColourTrace.SideBySide(coloured, preview);
        var approved = await ApprovedAsync(book, page, template, cancellationToken);
        var clothes = example && ClothesOn(book, tale, HasHeroes(book, page), await PageLookAsync(page.Number, cancellationToken)) is { Length: > 0 } worn ? " " + worn : "";
        values["References"] = approved.Words;
        var vision = await ai.VisionAsync(book.Id, $"vision check page {page.Number}", new VisionRequest(template.Key, template.Render(values).Trim() + await library.CheckAsync(book, tale, cancellationToken) + clothes 
            + await GrownUpAsync(book, book.Type == BookType.HowToDraw ? "grownup.steps-check" : "grownup.check", cancellationToken) + await library.SacredStepsAsync(book, tale, "howtodraw.sacred-check", cancellationToken), small, approved.Pictures, example ? PictureIssues.ForColourExample : PictureIssues.ForLineArt), cancellationToken);
        checks.Add(Verdict(vision));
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
                .. PageCheck.KeepAccepted(pages[i].Checks,
                [
                    PageChecker.CheckSubject(safety, PageWords(pages[i])),
                    new PageCheck { Name = "Not a repeat", Passed = !duplicates.Contains(i), Detail = duplicates.Contains(i) ? "Same subject as an earlier page" : "Different from other pages" },
                ]),
                .. others,
            ];
        }
    }

    /// <summary>All the words of a page that get printed or drawn, for the safety check.</summary>
    internal static string PageWords(Page page) => string.Join(" ", new[] { page.Subject, page.Name, page.Fact }
        .Concat(ActivitySpec.Parse(page.Text)?.Words ?? [])
        .Where(t => !string.IsNullOrWhiteSpace(t)));

    /// <summary>The checks of a page's words. Every other check is about its picture.</summary>
    private static readonly string[] SubjectChecks = ["Safe subject", "Not a repeat"];

    private static bool ImageCheckFailed(Page page) => page.Checks.Any(c => !c.Passed && !c.Unanswered && !SubjectChecks.Contains(c.Name));

    /// <summary>The approved pictures a black-and-white page is compared with: the same ones it was drawn from. None for a
    /// page without the heroes, or when the owner's own wording of the check has no place for them.</summary>
    private async Task<(IReadOnlyList<byte[]>? Pictures, string Words)> ApprovedAsync(Book book, Page page, PromptTemplate template, CancellationToken cancellationToken)
    {
        if (!HasHeroes(book, page) || !PromptTemplate.Placeholders(template.Text).Contains("References", StringComparer.OrdinalIgnoreCase))
        {
            return (null, "");
        }

        var references = await characters.ForBookAsync(book, forCover: false, cancellationToken, book.KiteSquad ? page.Subject : null);
        if (references.Pictures.Count == 0)
        {
            return (null, "");
        }

        var clothes = references.EverydayOnly.Count == 0 ? "hairstyle, face and clothes" : "hairstyle and face, because the approved pictures show everyday clothes";
        var compare = book.Type == BookType.ColourByExample ? $"Compare the {clothes} with the coloured half." : $"They are in colour and the page is black and white, so compare only the {clothes}.";
        return (references.Pictures, $"Picture 1 is the one to check. The others are approved pictures of the characters: {string.Join("; ", references.Shown.Select((s, i) => $"picture {i + 2} is {s}"))}. "
            + $"{compare} A character in the picture must clearly be the same one.");
    }

    /// <summary>The AI's verdict as a page check, with the kinds of fault it named.</summary>
    internal static PageCheck Verdict(VisionResult vision) => new()
    {
        Name = PageCheck.Vision,
        Passed = vision.Passed,
        Detail = Truncate(vision.Notes, 300),
        Issues = vision is { Passed: false, Issues.Count: > 0 } ? [.. vision.Issues] : null,
    };

    /// <summary>The AI service refused or failed a call. The step stops (no automatic retries of paid calls),
    /// and the owner sees the provider's own reason on the book and in the updates.</summary>
    internal async Task StopAsync(Book book, AiServiceException ex, CancellationToken cancellationToken)
    {
        db.ChangeTracker.Clear();
        var fresh = await db.Books.FirstAsync(b => b.Id == book.Id, cancellationToken);
        fresh.StatusNote = StoppedNote(ex);
        db.Alerts.Add(new Alert { Level = AlertLevel.Warning, BookId = book.Id, At = clock.GetUtcNow(), Message = $"\"{fresh.Title}\" stopped: {Truncate(ex.Message, 400)}" });
        await db.SaveChangesAsync(cancellationToken);
        logger.LogWarning("AI call failed for book {BookId}: {Reason}", book.Id, ex.Message);
    }

    /// <summary>The pages still to draw, one after the other: not those whose request was refused, and none after
    /// <see cref="PictureRefusal.MaxPages"/> refusals.</summary>
    internal static IEnumerable<Page> PagesToDraw(BookVersion version, int? storyNumber = null) =>
        version.Pages.Where(p => p.ImageAssetId is null && (storyNumber is null || p.StoryNumber == storyNumber)).OrderBy(p => p.Number)
            .Except(PictureRefusal.Pages(version)).ToList()
            .TakeWhile(_ => PictureRefusal.Pages(version).Count < PictureRefusal.MaxPages);

    /// <summary>The drawing service refused what a page shows. The other pages are still drawn.</summary>
    internal async Task RefusedAsync(Book book, Page page, AiServiceException ex, CancellationToken cancellationToken)
    {
        PictureRefusal.Mark(page, Truncate(ex.Message, 400));
        await db.SaveChangesAsync(cancellationToken);
        logger.LogWarning("The picture of page {Page} of book {BookId} was refused: {Reason}", page.Number, book.Id, ex.Message);
    }

    /// <summary>A redraw was refused: the page keeps the picture it had, and the owner is told.</summary>
    internal async Task KeptPictureAsync(Book book, Page page, AiServiceException ex, CancellationToken cancellationToken)
    {
        db.Alerts.Add(new Alert
        {
            Level = AlertLevel.Warning,
            BookId = book.Id,
            At = clock.GetUtcNow(),
            Message = $"The {PictureRefusal.Words} the new picture of page {page.Number} of \"{book.Title}\", so the earlier one stays. Describe the picture in other words to try again. ({Truncate(ex.Message, 300)})",
        });
        await db.SaveChangesAsync(cancellationToken);
        logger.LogWarning("The new picture of page {Page} of book {BookId} was refused: {Reason}", page.Number, book.Id, ex.Message);
    }

    /// <summary>The note of a draft that comes back from the owner's redraws.</summary>
    internal static string RedrawnNote(IReadOnlyList<int> kept) => kept.Count == 0
        ? "Redrawn pages are ready"
        : $"The {PictureRefusal.Words} the new picture of {PictureRefusal.PageList(kept)}, so the earlier one stays. Describe it in other words to try again";

    /// <summary>The cover picture made with the book. When it is refused, the book goes on with page 1 on the cover, as after a
    /// failed check, and the owner can ask for another one at Gate 2.</summary>
    internal async Task<Asset?> FirstCoverAsync(Book book, BookVersion version, Func<Task<Asset>> paint)
    {
        try
        {
            return await paint();
        }
        catch (AiServiceException ex) when (ex.SafetyRefused)
        {
            version.CoverPageNumber ??= 1;
            db.Alerts.Add(new Alert
            {
                Level = AlertLevel.Warning,
                BookId = book.Id,
                At = clock.GetUtcNow(),
                Message = $"The {PictureRefusal.Words} the cover picture for \"{book.Title}\". The first picture is on the cover for now; make another cover option in the cover editor. ({Truncate(ex.Message, 300)})",
            });
            return null;
        }
    }

    /// <summary>Stops the book when pages were refused: the owner changes what they show. False when there are none.</summary>
    internal async Task<bool> StoppedByRefusalsAsync(Book book, BookVersion version, CancellationToken cancellationToken)
    {
        var refused = PictureRefusal.Pages(version);
        if (refused.Count == 0)
        {
            return false;
        }

        var pages = PictureRefusal.PageList([.. refused.Select(p => p.Number)]);
        book.StatusNote = $"Stopped: the {PictureRefusal.Words} {pages}. Your key and settings are fine, and refused pictures cost nothing. Change what {(refused.Count == 1 ? "the page shows" : "these pages show")}, then the book goes on.";
        db.Alerts.Add(new Alert { Level = AlertLevel.Warning, BookId = book.Id, At = clock.GetUtcNow(), Message = $"\"{book.Title}\" stopped: the {PictureRefusal.Words} {pages}. Open the book and change what is drawn there." });
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>The note shown on a book whose step stopped because the AI service failed.</summary>
    public static string StoppedNote(AiServiceException ex) => ex.SafetyRefused
        ? $"Stopped: the {PictureRefusal.Words} this picture. Your key and settings are fine, and a refused picture costs nothing. Try again; if it is refused again, change the words that describe it. The service said: {Truncate(ex.Message, 400)}"
        : ex.BadAnswer
        ? $"Stopped: {Truncate(ex.Message, 500)} Both answers were charged as normal calls. Try again; if it keeps happening, check this prompt's wording in Settings → AI prompts."
        : ex.Transient
        ? $"Stopped: {Truncate(ex.Message, 500)} Nothing was charged for the failed calls. The service is usually back within minutes: try again later."
        : $"Stopped: {Truncate(ex.Message, 500)} Nothing was charged for the failed call. Fix it (in Settings → AI service, where Test shows which call fails, or on the provider's site), then try again.";

    internal async Task NoteAsync(Book book, string message, CancellationToken cancellationToken)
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
            .Include(b => b.Series)
            .AsSplitQuery()
            .FirstOrDefaultAsync(b => b.Id == bookId, cancellationToken)
        ?? throw new InvalidOperationException($"Book {bookId} not found.");

    internal static PlannedBook ParsePageList(string json, int count)
    {
        var node = JsonNode.Parse(json) ?? throw new JsonException("Empty page list.");
        var pages = (node["pages"] as JsonArray ?? [])
            .Select(p => p is JsonObject o
                ? new PlannedPage(Text(o["subject"]) ?? "", Text(o["name"]), Text(o["fact"]), Flag(o["withHeroes"]))
                : new PlannedPage(p?.GetValue<string>()?.Trim() ?? "", null, null))
            .Where(p => p.Subject.Length > 0)
            .Take(count)
            .ToList();
        if (pages.Count == 0)
        {
            throw new JsonException("The page list has no pages.");
        }

        var helps = (node["helps"] as JsonArray ?? [])
            .Select(Text)
            .OfType<string>()
            .Select(h => h.Replace('\n', ' '))
            .Where(h => h.Length <= 80)
            .Take(6)
            .ToList();
        return new PlannedBook(Text(node["title"]), Text(node["subtitle"]), Text(node["hero"]), Text(node["blurb"]), pages) { Helps = helps, Printable = Extras(node["extras"]) };
    }

    /// <summary>The words for the printable's welcome page, certificate and goodbye page. One that is too long is left out.
    /// Sources are never taken from the AI.</summary>
    internal static PrintableWords Extras(JsonNode? node)
    {
        if (node is not JsonObject extras)
        {
            return new();
        }

        string? Of(string name) => Text(extras[name]) is { Length: <= PrintableWords.MaxLength } text ? text : null;
        var promise = string.Join('\n', (extras["promise"] as JsonArray ?? []).Select(Text).OfType<string>().Take(3));
        return new PrintableWords
        {
            Hello = Of("hello"), Welcome = Of("welcome"), Note = Of("note"), Award = Of("award"), Learned = Of("learned"), Cheer = Of("cheer"),
            Farewell = Of("farewell"), PromiseHeading = Of("promiseHeading"), Promise = promise.Length is 0 or > PrintableWords.MaxLength ? null : promise,
        }.Clean();
    }

    /// <summary>The title and subtitle that the AI gave with a page list, as they were saved with the book.</summary>
    internal static (string? Title, string? Subtitle) PlannedTitles(string? pageList)
    {
        try
        {
            var node = JsonNode.Parse(pageList ?? "{}") as JsonObject;
            return (Saved(node?["title"]), Saved(node?["subtitle"]));
        }
        catch (JsonException)
        {
            return (null, null);
        }

        static string? Saved(JsonNode? node) => Text(node) is { } text ? Truncate(text, 200) : null;
    }

    /// <summary>The pages of a drawing book with library characters: each character gets its share, with the AI's own page
    /// about it where there is one. A page that names nobody keeps its place and gets the name; a missing one is only the name.</summary>
    internal static List<PlannedPage> PagesOf(IReadOnlyList<BibleCharacter> cast, IReadOnlyList<PlannedPage> planned, int count, IReadOnlySet<int>? once = null)
    {
        var named = planned.Select(p => LibraryStars.On(cast, p.Subject)).ToList();
        var used = new HashSet<int>();
        var pages = new List<PlannedPage>();
        foreach (var share in LibraryStars.PageShares(cast.Count, count, once))
        {
            var character = cast[share];
            var at = Enumerable.Range(0, planned.Count).FirstOrDefault(i => !used.Contains(i) && named[i].Count == 1 && named[i][0].Name == character.Name, -1);
            if (at >= 0)
            {
                used.Add(at);
                pages.Add(planned[at]);
                continue;
            }

            var here = pages.Count;
            pages.Add(here < planned.Count && named[here].Count == 0 && used.Add(here)
                ? planned[here] with { Subject = $"{character.Name}: {planned[here].Subject}" }
                : new PlannedPage(character.Name, character.Name, null));
        }

        return pages;
    }

    /// <summary>A string value, trimmed, or null when it is missing, empty or not a string.</summary>
    private static string? Text(JsonNode? node) =>
        node is JsonValue v && v.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s) ? s.Trim() : null;

    /// <summary>A true or false value, or null when it is missing or not a boolean.</summary>
    private static bool? Flag(JsonNode? node) => node is JsonValue v && v.TryGetValue<bool>(out var b) ? b : null;

    internal sealed record PlannedPage(string Subject, string? Name, string? Fact, bool? WithHeroes = null);

    internal sealed record PlannedBook(string? Title, string? Subtitle, string? Hero, string? Blurb, List<PlannedPage> Pages)
    {
        /// <summary>What the book helps children with, for the back cover.</summary>
        public List<string> Helps { get; init; } = [];

        public PrintableWords Printable { get; init; } = new();
    }

    internal static string Truncate(string text, int length) => text.Length <= length ? text : text[..length];
}
