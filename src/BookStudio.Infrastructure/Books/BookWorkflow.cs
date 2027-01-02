using BookStudio.Core.Activities;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Characters;
using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Characters;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Jobs;
using BookStudio.Infrastructure.Publishing;
using BookStudio.Infrastructure.Stories;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BookStudio.Infrastructure.Books;

/// <summary>What the owner can do: add ideas and decide at the three gates. Every decision is logged as an
/// <see cref="Approval"/>, and each status change goes through the book's rules, so no gate can be skipped.</summary>
public sealed class BookWorkflow(
    BookStudioDbContext db,
    IBackgroundJobClient jobs,
    Publisher publisher,
    BookStudio.Infrastructure.Settings.BookDefaultsStore defaults,
    Microsoft.Extensions.Options.IOptions<StoreRulesOptions> stores,
    StoreRelease release,
    HistoryResearcher researcher,
    LibraryCast library,
    BookStudio.Infrastructure.Characters.FriendsCast friends,
    BookStudio.Infrastructure.Ai.AiServiceCache ai,
    TimeProvider clock)
{
    public async Task<Book> CreateIdeaAsync(NewIdea idea, string by, CancellationToken cancellationToken = default)
    {
        // A learning book: its parts fix the number of pages, and its letters are the English ones (Phase 55).
        var learning = idea.Type == BookType.Activity && MadeBook.Of(idea.Type, idea.StoryKind) == MadeBookKind.Learning;
        if (learning && LearningRules.Parts(idea.StoryKind) == LearningParts.None)
        {
            throw new InvalidOperationException("Choose at least one part of the learning book: letters, numbers or first words.");
        }

        var language = learning ? BookLanguages.English : BookLanguages.Normalise(idea.Language)
            ?? throw new InvalidOperationException($"Books in {idea.Language} can't be made yet. Choose {string.Join(" or ", BookLanguages.Offered)}.");
        var settings = await defaults.GetAsync(cancellationToken);
        var stars = library.Choose(idea.Type, idea.LibraryCharacters);
        var stories = library.ChooseStories(idea.Type, idea.StoryKind, idea.StoryConcepts, idea.LibraryStories, idea.LibraryCharacters);
        var things = library.ChooseThings(idea.Type, idea.LibraryThings, LibraryStars.Ids(stars).Count);
        // In a drawing book, characters and things have the pages to themselves.
        var ownPages = LibraryStars.HasOwnPages(idea.Type) ? LibraryStars.Ids(stars).Count + LibraryStars.Ids(things).Count : 0;
        var kiteSquad = stars is null && ownPages == 0 && stories is null && idea.KiteSquad && KiteSquad.CanBe(idea.Type);
        var anime = idea.AnimeStyle && (stars ?? stories) is not null && AnimeStyle.CanBe(idea.Type, idea.AgeRange);
        var book = new Book
        {
            Type = idea.Type,
            Title = idea.Title.Trim(),
            Idea = idea.Idea.Trim(),
            Theme = string.IsNullOrWhiteSpace(idea.Theme) ? idea.Idea.Trim() : idea.Theme.Trim(),
            AgeRange = idea.AgeRange.Trim(),
            PageCount = learning ? LearningRules.PageCount(LearningRules.Parts(idea.StoryKind)) : idea.Type == BookType.StoryCollection ? StoryPartRules.ClampStories(idea.PageCount) : Math.Clamp(idea.PageCount, Math.Max(10, ownPages), stars is null && library.OnlyFlags(things) ? ownPages : 80),
            Language = language,
            PenName = string.IsNullOrWhiteSpace(idea.PenName) ? settings.PenName : idea.PenName.Trim(),
            // A picture story follows Dishu and Ruva, so they are in every scene. A superhero book is about the boys
            // themselves: on every page unless the owner chose otherwise. A "how to draw" page teaches one simple thing,
            // so the boys are on its cover only.
            HeroPresence = idea.Type switch
            {
                // The anime-style team stars alone, without Dishu and Ruva (Phase 35).
                _ when kiteSquad => HeroPresence.None,
                // Their locked pictures are in another style, so an anime-style tale has only its own characters (Phase 54).
                _ when anime => HeroPresence.None,
                BookType.PictureStory or BookType.StoryCollection => HeroPresence.EveryPage,
                // A comic stars Dishu and Ruva, or has its own characters and no Dishu and Ruva at all (Phase 22).
                BookType.Comic => idea.HeroPresence == HeroPresence.None ? HeroPresence.None : HeroPresence.EveryPage,
                // A book for adults has only its own characters, also on the cover (the owner's decision of 2026-12-28).
                _ when GrownUps.WithoutBrothers(idea.Type, idea.AgeRange) && !idea.Superheroes => HeroPresence.None,
                BookType.HowToDraw => HeroPresence.CoverOnly,
                _ when learning => HeroPresence.CoverOnly,
                // The pages of a drawing book belong to the library characters; the owner can add the boys at Gate 1.
                _ when stars is not null || ownPages > 0 => HeroPresence.CoverOnly,
                _ => idea.HeroPresence ?? (idea.Superheroes ? HeroPresence.EveryPage : HeroPresenceRules.Suggest(idea.Theme, idea.Idea, settings.DefaultHeroPresence)),
            },
            KiteSquad = kiteSquad,
            AnimeStyle = anime,
            LibraryCharacterIds = stars,
            LibraryStoryIds = stories,
            LibraryThingIds = things,
            Superheroes = !kiteSquad && !learning && stars is null && ownPages == 0 && stories is null && idea.Superheroes && Superheroes.CanBe(idea.Type, idea.HeroPresence) && !(idea.Type == BookType.StoryCollection && HistoryRules.IsHistoryKind(idea.StoryKind)),
            // Story books start with finer pictures when Settings say so (they print sharp); the owner's own choice wins.
            FinerPictures = (idea.FinerPictures ?? settings.FinerStoryPictures) && BookTypes.IsStory(idea.Type),
            // A story collection's kind of stories; an activity book's one activity (null makes a mixed book) or a made book's choices.
            StoryKind = idea.Type switch
            {
                BookType.StoryCollection => settings.KindFor(idea.StoryKind).Name,
                BookType.PictureStory or BookType.Comic => settings.KindNamed(idea.StoryKind)?.Name,
                BookType.Activity => MadeBook.Keep(idea.StoryKind),
                _ => null,
            },
            StoryConcepts = idea.Type == BookType.StoryCollection ? (idea.StoryConcepts ?? "").Length > Book.MaxStoryConceptsLength ? idea.StoryConcepts![..Book.MaxStoryConceptsLength] : idea.StoryConcepts ?? "" : null,
            CreatedBy = by,
            CreatedAt = clock.GetUtcNow(),
        };
        book.DrawingService = ai.Current.OffersGoogle && (idea.DrawnByGoogle ?? ai.Current.Google.ForNewBooks) ? DrawingServices.Google : null;
        if (idea.Friends && !kiteSquad && stars is null && !book.Superheroes && !HistoryRules.IsHistory(book) && settings.Heroes.Trim().Length > 0 && Friends.CanBe(book.Type, book.HeroPresence))
        {
            book.FriendsLook = await friends.LookAsync(cancellationToken);
        }

        // Superhero, team and history books join their own series, so they share a look and their characters' reference pictures.
        var seriesName = !string.IsNullOrWhiteSpace(idea.SeriesName) ? idea.SeriesName
            : book.Superheroes ? Superheroes.SeriesName
            : book.KiteSquad ? KiteSquad.SeriesName
            : HistoryRules.IsHistory(book) ? HistoryRules.SeriesName : null;
        if (!string.IsNullOrWhiteSpace(seriesName))
        {
            var name = seriesName.Trim();
            var series = await db.Series.FirstOrDefaultAsync(s => s.Name == name, cancellationToken)
                ?? db.Series.Add(new Series { Name = name, Theme = book.Theme, AgeRange = book.AgeRange }).Entity;
            book.Series = series;
            book.SeriesNumber = series.NextNumber++;
        }

        book.StatusNote = book.Type switch
        {
            BookType.PictureStory => "Writing the story",
            BookType.StoryCollection => "Planning the stories",
            BookType.Comic => "Writing the comic script",
            _ => "Preparing the page list and a sample page",
        };
        db.Books.Add(book);
        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<BookJobs>(j => j.PrepareIdea(book.Id, null, CancellationToken.None));
        return book;
    }

    /// <summary>The book statuses after Gate 2, when an edition in another language can be made.</summary>
    public static readonly IReadOnlySet<BookStatus> EditionStatuses = new HashSet<BookStatus>
    {
        BookStatus.DraftApproved, BookStatus.ListingReady, BookStatus.ListingApproved, BookStatus.Queued,
        BookStatus.Publishing, BookStatus.InStoreReview, BookStatus.Live,
    };

    /// <summary>The languages a story book that passed Gate 2 can get an edition in: every offered language except its
    /// own and those it already has an edition in (one that wasn't rejected or retired).</summary>
    public async Task<IReadOnlyList<string>> EditionLanguagesAsync(Guid bookId, CancellationToken cancellationToken = default)
    {
        var book = await db.Books.AsNoTracking().FirstOrDefaultAsync(b => b.Id == bookId, cancellationToken);
        if (book is not { ArchivedAt: null } || book.EditionOfId is not null || !BookTypes.IsStory(book.Type) || !EditionStatuses.Contains(book.Status))
        {
            return [];
        }

        var taken = await db.Books.Where(b => b.EditionOfId == bookId && b.ArchivedAt == null && b.Status != BookStatus.Rejected && b.Status != BookStatus.Retired)
            .Select(b => b.Language).ToListAsync(cancellationToken);
        return [.. BookLanguages.Offered.Where(l => l != book.Language && !taken.Contains(l))];
    }

    /// <summary>The owner's "Make an edition" on a story book that passed Gate 2: a new book in the same series with the
    /// same pictures. The owner's confirmation is recorded as the edition's Gate 1 approval; its Generating step
    /// translates the words (see <c>EditionMaker</c>) and it then waits at Gate 2 like any draft.</summary>
    public async Task<Book> MakeEditionAsync(Guid sourceId, string language, string by, CancellationToken cancellationToken = default)
    {
        var normalised = BookLanguages.Normalise(language);
        if (normalised is null || !(await EditionLanguagesAsync(sourceId, cancellationToken)).Contains(normalised))
        {
            throw new InvalidOperationException($"An edition in {language} can't be made for this book. Editions are for story books past Gate 2, once per language.");
        }

        var source = await LoadAsync(sourceId, cancellationToken);
        var edition = new Book
        {
            Type = source.Type,
            Title = source.Title,
            Subtitle = source.Subtitle,
            Idea = $"{normalised} edition of \"{source.Title}\"",
            Theme = source.Theme,
            SeriesId = source.SeriesId,
            SeriesNumber = source.SeriesNumber,
            AgeRange = source.AgeRange,
            Language = normalised,
            PenName = source.PenName,
            PageCount = source.PageCount,
            HeroPresence = source.HeroPresence,
            Superheroes = source.Superheroes,
            KiteSquad = source.KiteSquad,
            AnimeStyle = source.AnimeStyle,
            LibraryCharacterIds = source.LibraryCharacterIds,
            LibraryStoryIds = source.LibraryStoryIds,
            LibraryThingIds = source.LibraryThingIds,
            FriendsLook = source.FriendsLook,
            FinerPictures = source.FinerPictures,
            DrawingService = source.DrawingService,
            StoryKind = source.StoryKind,
            StoryConcepts = source.StoryConcepts,
            EditionOfId = source.Id,
            CreatedBy = by,
            CreatedAt = clock.GetUtcNow(),
        };
        db.Books.Add(edition);
        Log(edition, 1, ApprovalDecision.Approved, by, $"Make a {normalised} edition of \"{source.Title}\" with the same pictures");
        edition.MoveTo(BookStatus.IdeaApproved, $"Translating the words into {normalised}");
        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<BookJobs>(j => j.Generate(edition.Id, CancellationToken.None));
        return edition;
    }

    // ---- Gate 1: idea ----

    /// <summary>The notes on a book while the AI writes at Gate 1.</summary>
    public const string NewStoryNote = BookJourney.NewPlanNote;
    public const string NewLookNote = "Writing a new look of the book";

    public async Task ApproveIdeaAsync(Guid bookId, string by, string? note, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        if (book.CurrentVersion is null)
        {
            throw new InvalidOperationException("Wait for the page list before approving.");
        }

        EnsureNotRewriting(book);

        if (BookTypes.IsStory(book.Type) && book.Type != BookType.StoryCollection && book.CurrentVersion.StorySafetyFailed(null))
        {
            throw new InvalidOperationException("The story failed its children's safety check, so it can't be approved. Improve the page it names and check the story again, ask for a new story with a note, or reject the idea.");
        }

        if (HistoryRules.IsHistory(book) && book.CurrentVersion.StoryParts.OrderBy(p => p.Number).Select(researcher.NotReady).FirstOrDefault(p => p is not null) is { } missing)
        {
            throw new InvalidOperationException(missing);
        }

        // A character was taken out and the new page list could not be made: the old one still has it.
        if (LibraryStars.HasOwnPages(book.Type) && (book.LibraryCharacterIds ?? book.LibraryThingIds) is not null && book.CurrentVersion.Pages.FirstOrDefault(p => library.OnPage(book, p).Count == 0) is { } nobody)
        {
            throw new InvalidOperationException($"Page {nobody.Number} doesn't show anything you chose for this book. Ask for a new page list with a note first.");
        }

        Log(book, 1, ApprovalDecision.Approved, by, note);
        book.MoveTo(BookStatus.IdeaApproved, "Waiting for the generator");
        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<BookJobs>(j => j.Generate(book.Id, CancellationToken.None));
    }

    public async Task RedoIdeaAsync(Guid bookId, string by, string note, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        BookStatusRules.EnsureCanMove(book.Status, BookStatus.IdeaApproved);
        // A second press must not pay for a second script.
        EnsureNotRewriting(book);
        Log(book, 1, ApprovalDecision.Redo, by, note);
        book.StatusNote = NewStoryNote;
        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<BookJobs>(j => j.PrepareIdea(book.Id, note, CancellationToken.None));
    }

    /// <summary>At Gate 1, puts in the library characters that the idea names, and makes a new page list with them.</summary>
    public async Task PutInNamedCharactersAsync(Guid bookId, string by, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        var version = AtGateOne(book);
        EnsureNotRewriting(book);
        var missing = library.Missing(book);
        if (missing.Count == 0)
        {
            throw new InvalidOperationException("The idea doesn't name a character of the library that this book can have.");
        }

        book.LibraryCharacterIds = library.Choose(book.Type, [.. missing.Select(c => c.Id)]);
        book.HeroPresence = book.AnimeStyle || GrownUps.WithoutBrothers(book.Type, book.AgeRange) ? HeroPresence.None : HeroPresence.CoverOnly;
        book.FriendsLook = null;
        // The AI's title was for the invented characters, so the new page list brings a new one; the owner's own title stays.
        var (title, subtitle) = BookStudio.Infrastructure.Colouring.ColouringGenerator.PlannedTitles(version.ManuscriptJson);
        book.Title = book.Title == title ? "" : book.Title;
        book.Subtitle = book.Subtitle == subtitle ? null : book.Subtitle;
        Log(book, 1, ApprovalDecision.Redo, by, $"Put in {string.Join(" and ", missing.Select(c => c.Name))}");
        book.StatusNote = NewStoryNote;
        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<BookJobs>(j => j.PrepareIdea(book.Id, null, CancellationToken.None));
    }

    /// <summary>At Gate 1, takes one library character out of a drawing book and makes a new page list without it.</summary>
    public async Task TakeOutCharacterAsync(Guid bookId, string characterId, string by, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        AtGateOne(book);
        EnsureNotRewriting(book);
        var ids = LibraryStars.Ids(book.LibraryCharacterIds);
        var left = ids.Where(id => !id.Equals(characterId, StringComparison.OrdinalIgnoreCase)).ToList();
        if (!LibraryStars.HasOwnPages(book.Type) || left.Count == ids.Count)
        {
            throw new InvalidOperationException("This character isn't in the book.");
        }

        var things = LibraryStars.Ids(book.LibraryThingIds).Count;
        if (left.Count + things == 0)
        {
            throw new InvalidOperationException("The book needs at least one character. Reject the idea if you don't want it.");
        }

        var before = library.Chosen(book);
        var after = before.Where(c => !c.Id.Equals(characterId, StringComparison.OrdinalIgnoreCase)).ToList();
        var name = before.Except(after).FirstOrDefault()?.Name ?? characterId;
        if (book.Idea == LibraryStars.DrawingIdea(book.Type, before) && after.Count > 0)
        {
            // The idea the app wrote names the characters; the owner's own words stay.
            book.Idea = LibraryStars.DrawingIdea(book.Type, after);
        }

        // A book with one page for each character gets a page shorter.
        book.PageCount = book.PageCount == ids.Count + things ? Math.Max(10, left.Count + things) : book.PageCount;
        book.LibraryCharacterIds = left.Count == 0 ? null : string.Join(',', left);
        Log(book, 1, ApprovalDecision.Redo, by, $"Took out {name}");
        book.StatusNote = NewStoryNote;
        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<BookJobs>(j => j.PrepareIdea(book.Id, null, CancellationToken.None));
    }

    /// <summary>The owner's own changes to the look of the book at Gate 1: a new version holds them, and the change
    /// is recorded as a human edit. Only while the idea waits at Gate 1, so every picture follows one look.</summary>
    public async Task<BookVersion> SaveVisualBibleAsync(Guid bookId, VisualBible bible, string by, int seconds = 0, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        var current = AtGateOne(book);
        var before = current.VisualBible?.ToJson() ?? "";
        var after = VisualBible.Parse(bible.ToJson())!.ToJson();
        if (before == after)
        {
            return current;
        }

        if (after.Length > VisualBible.MaxJsonLength)
        {
            throw new InvalidOperationException("The look of the book is too long. Shorten some of its lines.");
        }

        var next = current.CopyAsNext("Look of the book edited");
        next.VisualBibleJson = after;
        db.BookVersions.Add(next);
        book.Versions.Add(next);
        await db.SaveChangesAsync(cancellationToken);
        db.HumanEdits.Add(new HumanEdit
        {
            BookId = book.Id,
            BookVersionId = next.Id,
            Field = "Visual bible",
            Before = before,
            After = after,
            Seconds = Math.Max(0, seconds),
            By = by,
            At = clock.GetUtcNow(),
        });
        await db.SaveChangesAsync(cancellationToken);
        return next;
    }

    /// <summary>Gate 1: where the heroes appear. Picks the pages again for the new choice (keeping the current
    /// pages when they already fit it) in a new version; the page list itself stays.</summary>
    public async Task SetHeroPresenceAsync(Guid bookId, HeroPresence presence, string by, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        var current = AtGateOne(book);
        NotForTheSquad(book);
        var pages = current.Pages.OrderBy(p => p.Number).ToList();
        var flags = HeroPresenceRules.Assign(presence, pages.Count, pages.Select(p => (bool?)p.WithHeroes).ToList());
        if (book.HeroPresence == presence && flags.SequenceEqual(pages.Select(p => p.WithHeroes)))
        {
            return;
        }

        var before = HeroPresenceRules.Label(book.HeroPresence);
        book.HeroPresence = presence;
        var next = current.CopyAsNext($"Dishu and Ruva: {HeroPresenceRules.Label(presence).ToLowerInvariant()}");
        foreach (var page in next.Pages)
        {
            page.WithHeroes = flags[pages.FindIndex(p => p.Number == page.Number)];
        }

        await SaveHeroEditAsync(book, next, before, HeroPresenceRules.Label(presence), by, cancellationToken);
    }

    /// <summary>Gate 1: finer or normal pictures for a story book. Nothing is drawn yet, so the whole book gets one look.</summary>
    public async Task SetFinerPicturesAsync(Guid bookId, bool finer, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        AtGateOne(book);
        if (!BookTypes.IsStory(book.Type))
        {
            throw new InvalidOperationException("Finer pictures are for story books.");
        }

        book.FinerPictures = finer;
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Gate 1: pages drawn at half price (up to a day) or at once.</summary>
    public async Task SetHalfPriceAsync(Guid bookId, bool halfPrice, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        AtGateOne(book);
        if (!Book.CanWaitForPictures(book.Type))
        {
            throw new InvalidOperationException("Half-price pictures are not for story collections: every story would wait up to a day.");
        }

        if (halfPrice && DrawingServices.IsGoogle(book.DrawingService))
        {
            throw new InvalidOperationException("Half-price pictures are only for books drawn by OpenAI.");
        }

        book.HalfPricePictures = halfPrice;
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>The note on an idea while only its sample page is drawn.</summary>
    public const string SampleNote = "Drawing the sample page";

    /// <summary>Gate 1: who draws the book. The whole book gets one hand, so a sample page that is already drawn is drawn
    /// again by the new one; the page list and the look stay as they are.</summary>
    public async Task SetDrawingServiceAsync(Guid bookId, bool google, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        var current = AtGateOne(book);
        if (DrawingServices.IsGoogle(book.DrawingService) == google)
        {
            return;
        }

        if (google && !ai.Current.OffersGoogle)
        {
            throw new InvalidOperationException("Add a Google AI Studio key in Settings, under AI service, first.");
        }

        var drawsSample = await DrawsSampleAsync(book, cancellationToken);
        var sample = current.Pages.OrderBy(p => p.Number).FirstOrDefault();
        if (drawsSample && sample?.ImageAssetId is null && !BookJourney.IsStopped(book.StatusNote))
        {
            throw new InvalidOperationException("The sample page is being drawn. Wait a minute, then try again.");
        }

        book.DrawingService = google ? DrawingServices.Google : null;
        book.HalfPricePictures &= !google;
        if (sample?.ImageAssetId is not null)
        {
            var next = current.CopyAsNext($"Pictures by {DrawingServices.Label(book.DrawingService)}");
            var page = next.Pages.First(p => p.Number == sample.Number);
            page.ImageAssetId = null;
            page.Checks = [.. page.Checks.Where(c => c.Name is "Safe subject" or "Not a repeat")];
            db.BookVersions.Add(next);
            book.Versions.Add(next);
        }

        if (drawsSample)
        {
            book.StatusNote = SampleNote;
        }

        await db.SaveChangesAsync(cancellationToken);
        if (drawsSample)
        {
            jobs.Enqueue<BookJobs>(j => j.DrawSample(book.Id, CancellationToken.None));
        }
    }

    /// <summary>Gate 1: puts the heroes on one page, or takes them off it, in a new version.</summary>
    public async Task ToggleHeroesAsync(Guid bookId, int pageNumber, string by, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        var current = AtGateOne(book);
        NotForTheSquad(book);
        var was = current.Pages.FirstOrDefault(p => p.Number == pageNumber)?.WithHeroes
            ?? throw new InvalidOperationException("Page not found.");
        var next = current.CopyAsNext(was ? $"Page {pageNumber} without Dishu and Ruva" : $"Page {pageNumber} with Dishu and Ruva");
        next.Pages.First(p => p.Number == pageNumber).WithHeroes = !was;
        await SaveHeroEditAsync(book, next, $"Page {pageNumber}: {(was ? "with" : "without")} heroes", $"Page {pageNumber}: {(was ? "without" : "with")} heroes", by, cancellationToken);
    }

    private static void NotForTheSquad(Book book)
    {
        if (book.KiteSquad)
        {
            throw new InvalidOperationException($"Dishu and Ruva are not in a {KiteSquad.SeriesName} book.");
        }

        if (book.AnimeStyle)
        {
            throw new InvalidOperationException("Dishu and Ruva are not in an anime-style book.");
        }
    }

    private async Task SaveHeroEditAsync(Book book, BookVersion next, string before, string after, string by, CancellationToken cancellationToken)
    {
        db.BookVersions.Add(next);
        book.Versions.Add(next);
        await db.SaveChangesAsync(cancellationToken);
        db.HumanEdits.Add(new HumanEdit
        {
            BookId = book.Id,
            BookVersionId = next.Id,
            Field = "Heroes",
            Before = before,
            After = after,
            By = by,
            At = clock.GetUtcNow(),
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Gate 1 "New look": asks the AI for a new visual bible, with the owner's note. The page list stays.</summary>
    public async Task RedoVisualBibleAsync(Guid bookId, string by, string? note, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        AtGateOne(book);
        book.StatusNote = NewLookNote;
        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<BookJobs>(j => j.RedoVisualBible(book.Id, string.IsNullOrWhiteSpace(note) ? null : note.Trim()));
    }

    // ---- Picture stories: the story picture chart, between Gate 1 and the pages ----

    /// <summary>The owner approves the story picture chart: the pages are drawn with it from now on. Recorded as a
    /// human decision on the version (who and when), as a human edit.</summary>
    public async Task ApproveStoryChartAsync(Guid bookId, string by, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        var current = ChartWaiting(book);
        current.StoryChartApprovedAt = clock.GetUtcNow();
        book.StatusNote = book.Type == BookType.StoryCollection ? "Writing story 1 with the story picture chart" : "Drawing the pages with the story picture chart";
        db.HumanEdits.Add(new HumanEdit
        {
            BookId = book.Id,
            BookVersionId = current.Id,
            Field = "Story picture chart",
            Before = "",
            After = "Approved",
            By = by,
            At = clock.GetUtcNow(),
        });
        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<BookJobs>(j => j.Generate(book.Id, CancellationToken.None));
    }

    /// <summary>The owner asks for a new story picture chart with a note. Nothing is drawn on the pages yet.</summary>
    public async Task RedrawStoryChartAsync(Guid bookId, string by, string? note, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        ChartWaiting(book);
        book.StatusNote = "Drawing a new story picture chart";
        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<BookJobs>(j => j.RedrawStoryChart(book.Id, string.IsNullOrWhiteSpace(note) ? null : note.Trim(), CancellationToken.None));
    }

    private static BookVersion ChartWaiting(Book book) =>
        BookTypes.IsStory(book.Type) && book.Status == BookStatus.Generating && book.CurrentVersion is { StoryChartAssetId: not null, StoryChartApprovedAt: null } current
            ? current
            : throw new InvalidOperationException("There is no story picture chart waiting for you.");

    /// <summary>The owner's "Check this story" on a story without a full, up-to-date check: the picture story or comic at
    /// Gate 1, or the collection story whose words wait. Paid, and guarded like every AI call.</summary>
    public async Task CheckStoryAsync(Guid bookId, int? storyNumber, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        var waits = book.CurrentVersion is { } version && !StoryReviewer.IsBusy(book) && (book.Type == BookType.StoryCollection
            ? book.Status == BookStatus.Generating && StoryPartRules.Current(version.StoryParts) is { State: StoryPartState.WordsReady } part && part.Number == storyNumber
            : BookTypes.IsStory(book.Type) && book.Status == BookStatus.Idea && storyNumber is null);
        if (!waits)
        {
            throw new InvalidOperationException("Only a story that waits for you can be checked.");
        }

        var pages = book.CurrentVersion!.StoryPages(storyNumber).Select(PageText.Of).ToList();
        if (!new ReviewScoring().Report(book.CurrentVersion.StoryReviews.For(storyNumber), pages, []).CanCheck)
        {
            throw new InvalidOperationException("This story was already checked, and its words haven't changed since.");
        }

        book.StatusNote = StoryReviewer.CheckingNote;
        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<BookJobs>(j => j.CheckStory(book.Id, storyNumber, CancellationToken.None));
    }

    /// <summary>Stops a change at Gate 1 while the AI writes, checks or improves the book.</summary>
    private static void EnsureNotRewriting(Book book)
    {
        StoryReviewer.EnsureNotBusy(book);
        if (BookJourney.IsRewriting(book))
        {
            throw new InvalidOperationException($"The new {BookActivity.PlanName(book.Type)} is still being written. Wait a few minutes, then try again.");
        }
    }

    private static BookVersion AtGateOne(Book book)
    {
        EnsureNotRewriting(book);
        return book.Status == BookStatus.Idea && book.CurrentVersion is { } current
            ? current
            : throw new InvalidOperationException("The look of the book can only be changed while the idea waits at Gate 1.");
    }

    // ---- Gate 2: draft ----

    public async Task ApproveDraftAsync(Guid bookId, string by, string? note, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        StoryReviewer.EnsureNotBusy(book);
        if (book.CurrentVersion?.UnsafeReason() is { } unsafeReason)
        {
            throw new InvalidOperationException(unsafeReason);
        }

        Log(book, 2, ApprovalDecision.Approved, by, note);
        book.MoveTo(BookStatus.DraftApproved, "Writing the listing");
        if (book.UpdatingFrom is not null && book.Listings.Count > 0)
        {
            // An updated book keeps the listing the owner approved before. Gate 3 can still ask for a new one.
            book.MoveTo(BookStatus.ListingReady, "Your listing is as you left it. Check it, then approve.");
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<BookJobs>(j => j.BuildListing(book.Id, null));
    }

    /// <summary>Sends the pages marked for a redo back to the generator.</summary>
    public async Task RedoDraftAsync(Guid bookId, string by, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        StoryReviewer.EnsureNotBusy(book);
        var requested = book.CurrentVersion?.Pages.Where(p => p.RedoRequested).OrderBy(p => p.Number).ToList() ?? [];
        if (requested.Count == 0)
        {
            throw new InvalidOperationException("Mark at least one page for a redo first.");
        }

        Log(book, 2, ApprovalDecision.Redo, by, string.Join("; ", requested.Select(p => $"Page {p.Number}: {p.RedoNote}")));
        book.MoveTo(BookStatus.Generating, $"Redrawing {requested.Count} page(s)");
        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<BookJobs>(j => j.RedoPages(book.Id, CancellationToken.None));
    }

    // ---- Gate 3: listing ----

    /// <param name="bookId">The book.</param>
    /// <param name="by">Who approves.</param>
    /// <param name="note">An optional note.</param>
    /// <param name="etsyGoesLive">What Gate 3 showed the owner: the Etsy listing goes live by itself, or stays a draft.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task ApproveListingAsync(Guid bookId, string by, string? note, IReadOnlyCollection<BookStudio.Core.Publishing.Store>? goesLive = null, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        if (book.Listings.Count == 0)
        {
            throw new InvalidOperationException("The book has no listing yet.");
        }

        var problems = book.Listings.SelectMany(l => BookStudio.Core.Publishing.ListingRules.Problems(l, stores.Value.For(l.Store))).ToList();
        if (problems.Count > 0)
        {
            throw new InvalidOperationException("Fix the listing first: " + string.Join(" ", problems));
        }

        // The approval covers exactly what was on the screen, never more.
        var shown = goesLive ?? [];
        if (!(await release.GoesLiveOnAsync(book, cancellationToken)).ToHashSet().SetEquals(shown))
        {
            throw new InvalidOperationException("What goes live by itself has changed since this page was opened. Open Gate 3 again and check it before you approve.");
        }

        foreach (var store in shown)
        {
            var name = Publisher.StoreName(store);
            if (book.Listings.Any(l => l.Store == store && !Publisher.HasAiStatement(l)))
            {
                throw new InvalidOperationException($"Add the AI statement to the {name} description: every listing that goes live must show it.");
            }

            note = $"{note?.Trim()} {name} goes live by itself.".Trim();
        }

        Log(book, 3, ApprovalDecision.Approved, by, note);
        var updatedFrom = book.UpdatingFrom;
        book.MoveTo(BookStatus.ListingApproved);
        book.MoveTo(BookStatus.Queued, "Waiting for a publishing slot");
        await db.SaveChangesAsync(cancellationToken);
        await publisher.ScheduleAsync(book.Id, shown, cancellationToken);
        if (updatedFrom is { } from)
        {
            await publisher.SettleUpdateAsync(book.Id, from, shown, cancellationToken);
        }

        jobs.Enqueue<BookJobs>(j => j.PublishDue());
    }

    public async Task RedoListingAsync(Guid bookId, string by, string note, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        BookStatusRules.EnsureCanMove(book.Status, BookStatus.ListingApproved);
        Log(book, 3, ApprovalDecision.Redo, by, note);
        book.StatusNote = "Rewriting the listing";
        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<BookJobs>(j => j.BuildListing(book.Id, note));
    }

    // ---- Any gate ----

    /// <summary>Rejects the book at its current gate (Idea, DraftReady or ListingReady) or after a store rejection.</summary>
    public async Task RejectAsync(Guid bookId, string by, string? note, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        var gate = book.Status switch
        {
            BookStatus.Idea => 1,
            BookStatus.DraftReady => 2,
            BookStatus.ListingReady => 3,
            _ => 0,
        };
        if (gate > 0)
        {
            Log(book, gate, ApprovalDecision.Rejected, by, note);
        }

        book.MoveTo(BookStatus.Rejected, string.IsNullOrWhiteSpace(note) ? null : note);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Lets a book that hit its per-book spending limit carry on, and restarts its waiting step.</summary>
    public async Task ApproveOverBudgetAsync(Guid bookId, string by, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        var before = book.StatusNote;
        book.OverBudgetApproved = true;
        book.StatusNote = $"Over-budget spending OK'd by {by}";
        await ResumeStepAsync(book, before, cancellationToken);
    }

    /// <summary>Starts the step the book is waiting on again (after a spending stop or a failed job). False when no step
    /// was left to do, so nothing was started and nothing is charged.</summary>
    public async Task<bool> ResumeAsync(Guid bookId, CancellationToken cancellationToken = default)
    {
        var book = await LoadAsync(bookId, cancellationToken);
        var before = book.StatusNote;
        book.StatusNote = "Trying again";
        return await ResumeStepAsync(book, before, cancellationToken);
    }

    /// <summary>The page list is there, but the sample drawing that comes with it is not.</summary>
    private async Task<bool> SampleMissingAsync(Book book, BookVersion version, CancellationToken cancellationToken) =>
        version.Pages.OrderBy(p => p.Number).FirstOrDefault()?.ImageAssetId is null && await DrawsSampleAsync(book, cancellationToken);

    /// <summary>Whether this book shows a sample drawing at Gate 1.</summary>
    private async Task<bool> DrawsSampleAsync(Book book, CancellationToken cancellationToken) =>
        !BookTypes.IsStory(book.Type) && book.Type != BookType.Activity
        && (book.Type == BookType.ColourByExample || (await defaults.GetAsync(cancellationToken)).SampleAtGate1);

    private async Task<bool> ResumeStepAsync(Book book, string? before, CancellationToken cancellationToken)
    {
        string? note = null;
        if (book.Status == BookStatus.Idea && book.CurrentVersion is { } version)
        {
            if (before == StoryReviewer.CheckingNote)
            {
                // The words are saved: the job only checks them.
                book.StatusNote = before;
            }
            else if (BookJourney.PendingRewrite(book) is not null)
            {
                book.StatusNote = NewStoryNote;
            }
            else if (!await SampleMissingAsync(book, version, cancellationToken))
            {
                // The plan is there and nobody asked for another: writing it again would only cost money.
                book.StatusNote = null;
                await db.SaveChangesAsync(cancellationToken);
                return false;
            }
            else
            {
                // Only the drawing is missing: the owner keeps the page list that was paid for.
                book.StatusNote = SampleNote;
                await db.SaveChangesAsync(cancellationToken);
                jobs.Enqueue<BookJobs>(j => j.DrawSample(book.Id, CancellationToken.None));
                return true;
            }
        }

        if (book.Status == BookStatus.Idea)
        {
            note = BookJourney.LastRewrite(book)?.Note;
        }

        // The owner asks for it, so refused pictures may be sent once more.
        foreach (var page in book.CurrentVersion?.Pages ?? [])
        {
            PictureRefusal.Clear(page);
        }

        await db.SaveChangesAsync(cancellationToken);
        switch (book.Status)
        {
            case BookStatus.Idea:
                jobs.Enqueue<BookJobs>(j => j.PrepareIdea(book.Id, note, CancellationToken.None));
                break;
            case BookStatus.IdeaApproved:
            case BookStatus.ChecksFailed:
                jobs.Enqueue<BookJobs>(j => j.Generate(book.Id, CancellationToken.None));
                break;
            case BookStatus.Generating:
                if (book.CurrentVersion?.Pages.Any(p => p.RedoRequested) == true)
                {
                    jobs.Enqueue<BookJobs>(j => j.RedoPages(book.Id, CancellationToken.None));
                }
                else
                {
                    jobs.Enqueue<BookJobs>(j => j.Generate(book.Id, CancellationToken.None));
                }

                break;
            case BookStatus.DraftApproved:
                jobs.Enqueue<BookJobs>(j => j.BuildListing(book.Id, null));
                break;
        }

        return true;
    }

    /// <summary>The owner deletes a book: it goes to the archive with everything in it. Work on it stops, its publishing slots
    /// are free for other books, and the shop and the kids' app stop offering it on their next round.</summary>
    public async Task ArchiveAsync(Guid bookId, string by, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var book = await db.Books.FirstOrDefaultAsync(b => b.Id == bookId, cancellationToken) ?? throw new InvalidOperationException("Book not found.");
        if (book.ArchivedAt is not null)
        {
            return;
        }

        await publisher.GiveUpSlotsAsync(bookId, cancellationToken);
        book.Archive(by, clock.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        await db.Alerts.Where(a => a.BookId == bookId && !a.Dismissed).ExecuteUpdateAsync(s => s.SetProperty(a => a.Dismissed, true), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>Takes a book out of the archive, as it was. Nothing is paid for and nothing goes live by this alone.</summary>
    public async Task BringBackAsync(Guid bookId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var book = await db.Books.FirstOrDefaultAsync(b => b.Id == bookId, cancellationToken) ?? throw new InvalidOperationException("Book not found.");
        if (book.ArchivedAt is null)
        {
            return;
        }

        book.BringBack();
        await db.SaveChangesAsync(cancellationToken);
        if (book.UpdatesFinishedBook || BookStatusRules.Finished.Contains(book.Status))
        {
            await publisher.TakeSlotsAgainAsync(bookId, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        if (BookLook.IsUpdating(book))
        {
            // It was deleted before its update ran: the free part is done now. Paid parts are the owner's to tick again.
            jobs.Enqueue<BookJobs>(j => j.UpdateBook(bookId, false, false, CancellationToken.None));
        }
    }

    private void Log(Book book, int gate, ApprovalDecision decision, string by, string? note)
    {
        var approval = new Approval
        {
            BookId = book.Id,
            Gate = gate,
            Decision = decision,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            By = by,
            At = clock.GetUtcNow(),
            VersionNumber = book.CurrentVersion?.Number ?? 0,
        };
        db.Approvals.Add(approval);
        book.Approvals.Add(approval);
    }

    private async Task<Book> LoadAsync(Guid bookId, CancellationToken cancellationToken) =>
        await db.Books
            .Include(b => b.Versions).ThenInclude(v => v.Pages)
            .Include(b => b.Approvals)
            .Include(b => b.Listings)
            .AsSplitQuery()
            .FirstOrDefaultAsync(b => b.Id == bookId, cancellationToken)
        ?? throw new InvalidOperationException("Book not found.");
}

/// <summary>What the owner types or picks on the New idea screen.</summary>
public sealed record NewIdea(
    BookType Type,
    string Idea,
    string Title,
    string Theme,
    string AgeRange,
    int PageCount,
    string? SeriesName,
    string? PenName,
    string? Language = null,
    HeroPresence? HeroPresence = null,
    bool Superheroes = false,
    string? StoryKind = null,
    string? StoryConcepts = null,
    bool? FinerPictures = null,
    bool KiteSquad = false,
    IReadOnlyList<string>? LibraryCharacters = null,
    bool Friends = false,
    IReadOnlyList<string>? LibraryStories = null,
    IReadOnlyList<string>? LibraryThings = null,
    bool AnimeStyle = false,
    bool? DrawnByGoogle = null);
