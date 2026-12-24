using System.Diagnostics;
using System.Globalization;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Money;
using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Characters;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Jobs;
using BookStudio.Infrastructure.Settings;
using BookStudio.Infrastructure.Stories;
using Hangfire;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Books;

/// <summary>
/// The picture test (Phase 25): draws the five fixed <see cref="PictureTestScripts"/> with the app's normal drawing
/// code, so a set made before a change can be compared with a set made after it. Every call goes through the spending
/// guard, and the whole test has its own cap. A test book is retired before anything is drawn, so no path can publish
/// it, and it is left out of the Books list.
/// </summary>
public sealed class PictureTest(
    BookStudioDbContext db,
    AiGateway ai,
    CostEstimator estimator,
    CharacterReferences characters,
    BookDefaultsStore defaults,
    StoryGenerator stories,
    ColouringGenerator colouring,
    BookJobLock locks,
    DrawingChoice drawing,
    IBackgroundJobClient jobs,
    TimeProvider clock)
{
    /// <summary>Starts <see cref="Book.CreatedBy"/> of every test book, followed by the set and the script's key.</summary>
    public const string Marker = "picture-test:";

    /// <summary>The set drawn before any drawing code changes.</summary>
    public const string Before = "A";

    /// <summary>A set drawn with the changed drawing code.</summary>
    public const string After = "B";

    /// <summary>Two of the books again, with the changed drawing code and a dearer drawing model at a bigger size.</summary>
    public const string Finer = "C";

    /// <summary>What set C is drawn with.</summary>
    public const string FinerModel = "gpt-image-2.6-sunburst";
    public const int FinerEdge = 2048;

    /// <summary>The books of set C: the ones with Dishu and Ruva, as themselves and as superheroes.</summary>
    private static readonly string[] FinerScripts = ["animal", "superhero"];

    /// <summary>The scripts that belong to a set.</summary>
    public static IReadOnlyList<PictureTestScript> ScriptsOf(string set) =>
        set == Finer ? [.. PictureTestScripts.All.Where(s => FinerScripts.Contains(s.Key))] : PictureTestScripts.All;

    /// <summary>The "before" set can't be started or continued any more: this version of the app draws differently,
    /// so its pictures would not show how the app drew before.</summary>
    public const string TooLateForBefore = "The \"before\" set can only be drawn by the app as it was before the drawing changes, so it can't be made any more.";

    /// <summary>The most all test pictures may cost together, as the owner approved on 2026-12-23.</summary>
    public const decimal CapInr = 600m;

    public const string DoneNote = "Finished";
    private const string WaitingNote = "In the queue";
    private const string StoppedStart = "Stopped: ";

    /// <summary>Held while a set is started, so two taps never make two sets.</summary>
    private static readonly Guid StartLock = new("5b0c1d52-6f0e-4c39-9a55-2f1f6f3f2501");

    public static string MarkerFor(string set, string script) => $"{Marker}{set}:{script}";

    public static bool IsDone(Book book) => book.StatusNote == DoneNote;

    public static bool IsStopped(Book book) => book.StatusNote?.StartsWith(StoppedStart, StringComparison.Ordinal) == true;

    /// <summary>A set's books, in the scripts' order. Empty when the set was never started.</summary>
    public async Task<List<Book>> BooksAsync(string set, CancellationToken cancellationToken = default)
    {
        var prefix = $"{Marker}{set}:";
        var books = await db.Books.AsNoTracking()
            .Where(b => b.CreatedBy.StartsWith(prefix))
            .Include(b => b.Versions).ThenInclude(v => v.Pages).ThenInclude(p => p.Image)
            .AsSplitQuery().ToListAsync(cancellationToken);
        return [.. PictureTestScripts.All.Select(s => books.FirstOrDefault(b => b.CreatedBy == prefix + s.Key)).OfType<Book>()];
    }

    /// <summary>What all test pictures have cost so far, running calls included.</summary>
    public async Task<decimal> SpentInrAsync(CancellationToken cancellationToken = default) =>
        await db.Costs.Where(c => c.BookId != null && db.Books.Any(b => b.Id == c.BookId && b.CreatedBy.StartsWith(Marker)))
            .SumAsync(c => c.AmountInr, cancellationToken);

    /// <summary>What one set would cost, from list prices, with today's models and locked characters.</summary>
    public async Task<decimal> EstimateInrAsync(string set, CancellationToken cancellationToken = default)
    {
        Choose(set);
        var total = 0m;
        foreach (var script in ScriptsOf(set))
        {
            var book = NewBook(script, set);
            var (perPage, onChart) = await characters.CountAsync(book, cancellationToken);
            total += script.Type == BookType.HowToDraw
                ? estimator.EstimateRedrawInr(script.Pages.Count)
                : estimator.EstimateStoryRedrawInr(script.Pages.Count, perPage) + estimator.EstimateStoryRedrawInr(1, onChart);
        }

        return total;
    }

    /// <summary>Set C uses its own drawing model and size; the others use what Settings says.</summary>
    private void Choose(string set) => (drawing.Model, drawing.LongEdge) = set == Finer ? ((string?)FinerModel, (int?)FinerEdge) : ((string?)null, (int?)null);

    /// <summary>The brand's heroes that have no locked reference pictures. A set drawn without them would not show how
    /// well the app keeps the heroes alike.</summary>
    public async Task<List<string>> MissingHeroesAsync(CancellationToken cancellationToken = default)
    {
        var names = StoryRules.HeroNames((await defaults.GetAsync(cancellationToken)).Heroes);
        var locked = await db.Characters.AsNoTracking().Where(c => c.IsBrand && c.State == CharacterState.Locked).Select(c => c.Name).ToListAsync(cancellationToken);
        return [.. names.Where(n => !locked.Contains(n, StringComparer.OrdinalIgnoreCase))];
    }

    /// <summary>The superhero outfits that are not locked yet: the superhero book is then drawn from everyday pictures.</summary>
    public async Task<List<string>> MissingOutfitsAsync(CancellationToken cancellationToken = default)
    {
        var locked = await db.Characters.AsNoTracking().Where(c => c.State == CharacterState.Locked).Select(c => c.Name).ToListAsync(cancellationToken);
        return [.. Superheroes.Starters.Select(s => s.Name).Where(n => !locked.Contains(n, StringComparer.OrdinalIgnoreCase))];
    }

    /// <summary>The owner's tap: makes the set's five books and queues one drawing job for each. For a set that stopped
    /// half way it only queues the unfinished books again; pictures already made are kept.</summary>
    public async Task StartAsync(string set, CancellationToken cancellationToken = default)
    {
        if (set == Before)
        {
            throw new InvalidOperationException(TooLateForBefore);
        }

        if (set is not (After or Finer))
        {
            throw new InvalidOperationException("There is no such set of test pictures.");
        }

        await using var held = await locks.AcquireAsync(StartLock, TimeSpan.FromSeconds(20), cancellationToken);
        var made = await BooksAsync(set, cancellationToken);
        if (made.Count > 0)
        {
            foreach (var stopped in made.Where(IsStopped))
            {
                await NoteAsync(stopped.Id, WaitingNote, cancellationToken);
                jobs.Enqueue<BookJobs>(j => j.DrawPictureTest(stopped.Id, CancellationToken.None));
            }

            return;
        }

        if (await MissingHeroesAsync(cancellationToken) is { Count: > 0 } missing)
        {
            throw new InvalidOperationException($"Lock the reference pictures of {string.Join(" and ", missing)} first (Settings → Characters). Without them the test can't show how alike they stay.");
        }

        var (spent, estimate) = (await SpentInrAsync(cancellationToken), await EstimateInrAsync(set, cancellationToken));
        if (spent + estimate > CapInr)
        {
            throw new InvalidOperationException($"This set could cost ₹{estimate:N0}, and ₹{spent:N0} is already spent. Together that is more than the ₹{CapInr:N0} set aside for the picture test.");
        }

        var settings = await defaults.GetAsync(cancellationToken);
        var books = ScriptsOf(set).Select(script =>
        {
            var book = NewBook(script, set);
            book.Versions.Add(NewVersion(script, book, settings));
            book.MoveTo(BookStatus.Rejected);
            book.MoveTo(BookStatus.Retired, WaitingNote);
            return book;
        }).ToList();
        db.Books.AddRange(books);
        await db.SaveChangesAsync(cancellationToken);
        foreach (var book in books)
        {
            jobs.Enqueue<BookJobs>(j => j.DrawPictureTest(book.Id, CancellationToken.None));
        }
    }

    /// <summary>About what <see cref="RecheckAsync"/> costs for a set.</summary>
    public decimal EstimateRecheckInr(string set) => estimator.EstimatePictureCheckInr(ScriptsOf(set).Sum(s => s.Pages.Count), CharacterReferences.MaxPictures / 2);

    /// <summary>The owner's tap: judges a finished set's pictures again with today's checks. Nothing is drawn.</summary>
    public async Task RecheckAsync(string set, CancellationToken cancellationToken = default)
    {
        if (set is not (After or Finer))
        {
            throw new InvalidOperationException("Only the \"after\" sets can be checked again.");
        }

        await using var held = await locks.AcquireAsync(StartLock, TimeSpan.FromSeconds(20), cancellationToken);
        var books = await BooksAsync(set, cancellationToken);
        if (books.Count == 0 || !books.All(IsDone))
        {
            throw new InvalidOperationException("Wait until all books of this set say Finished.");
        }

        if (await SpentInrAsync(cancellationToken) + EstimateRecheckInr(set) > CapInr)
        {
            throw new InvalidOperationException($"Checking again could take the picture test over its ₹{CapInr:N0}.");
        }

        var ids = books.Select(b => b.Id).ToList();
        foreach (var book in await db.Books.Where(b => ids.Contains(b.Id)).Include(b => b.Versions).ThenInclude(v => v.Pages).ToListAsync(cancellationToken))
        {
            book.StatusNote = WaitingNote;
            foreach (var page in book.CurrentVersion!.Pages)
            {
                page.Checks = [];
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        foreach (var id in ids)
        {
            jobs.Enqueue<BookJobs>(j => j.DrawPictureTest(id, CancellationToken.None));
        }
    }

    /// <summary>Draws what one test book still misses: the chart (stories), then every page once, then the checks.
    /// Nothing is redrawn after a failed check, because the test shows first tries.</summary>
    public async Task DrawAsync(Guid bookId, CancellationToken cancellationToken = default)
    {
        var book = await stories.LoadAsync(bookId, cancellationToken);
        if (!book.CreatedBy.StartsWith(Marker, StringComparison.Ordinal) || book.Status != BookStatus.Retired || IsDone(book)
            || book.CreatedBy.StartsWith($"{Marker}{Before}:", StringComparison.Ordinal))
        {
            return;
        }

        var version = book.CurrentVersion ?? throw new InvalidOperationException("The test book has no pages.");
        Choose(book.CreatedBy.StartsWith($"{Marker}{Finer}:", StringComparison.Ordinal) ? Finer : After);
        try
        {
            var story = BookTypes.IsStory(book.Type);
            if (story && version.StoryChartAssetId is null)
            {
                await CheckCapAsync(book, cancellationToken);
                await TimedAsync(version, "chart", () => stories.DrawChartAsync(book, version, note: null, cancellationToken));
                version.StoryChartApprovedAt = clock.GetUtcNow();
                await db.SaveChangesAsync(cancellationToken);

                // The chart of a normal book asks the owner to approve it; a test chart needs nobody.
                await db.Alerts.Where(a => a.BookId == book.Id && a.Level == AlertLevel.Info).ExecuteDeleteAsync(cancellationToken);
            }

            var chart = story ? await stories.ChartAsync(version, cancellationToken) : null;
            foreach (var page in version.Pages.OrderBy(p => p.Number).Where(p => p.ImageAssetId is null).ToList())
            {
                book.StatusNote = $"Drawing picture {page.Number} of {version.Pages.Count}";
                await db.SaveChangesAsync(cancellationToken);
                await CheckCapAsync(book, cancellationToken);
                await TimedAsync(version, $"page {page.Number}", () => story
                    ? stories.DrawPageAsync(book, version, page, chart, note: null, AssetOrigins.First, cancellationToken)
                    : colouring.DrawPageAsync(book, page, note: null, cancellationToken, AssetOrigins.First));
                await db.SaveChangesAsync(cancellationToken);
            }

            book.StatusNote = "Checking the pictures";
            await db.SaveChangesAsync(cancellationToken);
            await (story ? stories.CheckAllAsync(book, version, cancellationToken) : colouring.CheckAllAsync(book, version, cancellationToken));
            book.StatusNote = DoneNote;
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is SpendLimitException or AiServiceException or PictureTestCapException)
        {
            await NoteAsync(bookId, StoppedStart + ColouringGenerator.Truncate(ex.Message, 400), cancellationToken);
        }
    }

    /// <summary>Stops before a picture that could take the test over its cap.</summary>
    private async Task CheckCapAsync(Book book, CancellationToken cancellationToken)
    {
        var (_, references) = await characters.CountAsync(book, cancellationToken);
        if (await SpentInrAsync(cancellationToken) + estimator.EstimateStoryRedrawInr(1, references) > CapInr)
        {
            throw new PictureTestCapException($"The picture test reached its ₹{CapInr:N0} cap.");
        }
    }

    /// <summary>Runs one drawing and writes how long it took on the version's notes, such as "page 2: 41 s".</summary>
    private static async Task TimedAsync(BookVersion version, string what, Func<Task> draw)
    {
        var watch = Stopwatch.StartNew();
        await draw();
        version.Notes = $"{version.Notes}; {what}: {watch.Elapsed.TotalSeconds.ToString("0", CultureInfo.InvariantCulture)} s";
    }

    private async Task NoteAsync(Guid bookId, string note, CancellationToken cancellationToken)
    {
        db.ChangeTracker.Clear();
        var book = await db.Books.FirstAsync(b => b.Id == bookId, cancellationToken);
        book.StatusNote = note;
        await db.SaveChangesAsync(cancellationToken);
    }

    private Book NewBook(PictureTestScript script, string set) => new()
    {
        Type = script.Type,
        Title = $"Picture test {set}: {script.Label}",
        Idea = script.Theme,
        Theme = script.Theme,
        AgeRange = PictureTestScripts.AgeRange,
        PageCount = script.Pages.Count,
        Superheroes = script.Superheroes,
        HeroPresence = script.OwnCast ? HeroPresence.None : script.Type == BookType.HowToDraw ? HeroPresence.CoverOnly : HeroPresence.EveryPage,
        CreatedAt = clock.GetUtcNow(),
        CreatedBy = MarkerFor(set, script.Key),
    };

    /// <summary>The version as the normal planning step would have saved it from the script's words.</summary>
    private BookVersion NewVersion(PictureTestScript script, Book book, BookDefaults settings)
    {
        var story = BookTypes.IsStory(script.Type);
        var cast = string.Join(" ", script.Cast.Select(c => $"{c.Name}: {c.Look}."));
        var hero = !story ? "" : script.OwnCast ? cast : settings.HeroesFor(book).Trim();
        var version = new BookVersion
        {
            BookId = book.Id,
            Number = 1,
            CreatedAt = clock.GetUtcNow(),
            Notes = $"Drawn with {ai.ImageModel}, {settings.CharacterPicturesPerPage} picture(s) per character",
            Hero = hero.Length == 0 ? null : ColouringGenerator.Truncate(hero, BookVersion.MaxHeroLength),
            VisualBibleJson = ((script.Look with { Characters = [] }).WithCast(script.OwnCast ? "" : hero, script.Cast) with { PageColours = story }).ToJson(),
            Pages = [.. script.Pages.Select((p, i) => new Page
            {
                Number = i + 1,
                Text = p.Comic?.ToJson() ?? p.Text,
                Subject = ColouringGenerator.Truncate(p.Comic?.Scenes() ?? p.Scene, 500),
                TextPlacement = story ? p.Placement : null,
                WithHeroes = story && !script.OwnCast,
            })],
        };
        if (story)
        {
            version.RecordOutline(new StoryOutline { Setting = script.Setting, Pages = [.. script.Pages.Select(p => p.Plan ?? new OutlinePage())] });
        }

        return version;
    }

    private sealed class PictureTestCapException(string message) : Exception(message);
}
