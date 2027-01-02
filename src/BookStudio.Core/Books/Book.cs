using BookStudio.Core.Activities;
using BookStudio.Core.Publishing;

namespace BookStudio.Core.Books;

/// <summary>One book, from idea to sale. Its status only moves along <see cref="BookStatusRules"/>.</summary>
public sealed class Book
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public BookType Type { get; set; }
    public string Title { get; set; } = "";
    public string? Subtitle { get; set; }

    /// <summary>The owner's one-line idea, as typed.</summary>
    public string Idea { get; set; } = "";

    /// <summary>The theme the pages are built around, such as "farm animals".</summary>
    public string Theme { get; set; } = "";

    public Guid? SeriesId { get; set; }
    public Series? Series { get; set; }
    public int? SeriesNumber { get; set; }

    /// <summary>For example "4-8" or "Adults".</summary>
    public string AgeRange { get; set; } = "4-8";

    /// <summary>For the screens: "ages 4-8" or "for adults".</summary>
    public string AgeLabel => GrownUps.Label(AgeRange);
    public string Language { get; set; } = "English";
    public string PenName { get; set; } = "";

    /// <summary>How many drawings or story pages the book should have.</summary>
    public int PageCount { get; set; } = 30;

    /// <summary>Where the brand's heroes appear inside the book. The cover always has them.</summary>
    public HeroPresence HeroPresence { get; set; } = HeroPresence.EveryPage;

    /// <summary>The kind of story (Bedtime, Festivals…), copied from Settings when the book is made: always set for a
    /// story collection, optional for a picture story or comic. An activity book keeps its one activity here. Null
    /// for other books.</summary>
    public string? StoryKind { get; set; }

    /// <summary>A story collection's concepts as the owner typed them, one per line (empty lines are filled with
    /// suggestions). Null for other books.</summary>
    public string? StoryConcepts { get; set; }

    public const int MaxStoryConceptsLength = 5000;

    /// <summary>For an edition in another language: the book it was made from. Its pictures are reused and only the
    /// words are translated. Null for other books.</summary>
    public Guid? EditionOfId { get; set; }

    /// <summary>A superhero book: the heroes wear their own superhero outfits (see <see cref="Books.Superheroes"/>).</summary>
    public bool Superheroes { get; set; }

    /// <summary>A book with the anime-style team instead of Dishu and Ruva (see <see cref="Books.KiteSquad"/>).</summary>
    public bool KiteSquad { get; set; }

    /// <summary>A book about an old tale, drawn in the anime style without Dishu and Ruva (see <see cref="Books.AnimeStyle"/>).</summary>
    public bool AnimeStyle { get; set; }

    /// <summary>Dishu and Ruva's friends in this book, in words, as they were when the book was made (see <see cref="Friends"/>).
    /// Null in a book without them.</summary>
    public string? FriendsLook { get; set; }

    /// <summary>The characters of old tales the owner chose from the character library, as IDs with commas between them (see
    /// <see cref="Characters.LibraryStars"/>). Null in every other book.</summary>
    public string? LibraryCharacterIds { get; set; }

    /// <summary>The stories of the story library that this book tells, as IDs with commas between them (see
    /// <see cref="Stories.StoryLibrary"/>). Null in every other book.</summary>
    public string? LibraryStoryIds { get; set; }

    /// <summary>The things of the thing library in this book, such as animals or flags, as IDs with commas between them (see
    /// <see cref="Things.ThingRules"/>). Null in every other book.</summary>
    public string? LibraryThingIds { get; set; }

    /// <summary>A story book whose pictures (chart, pages and cover) are drawn by the finer, dearer drawing model in a
    /// bigger size. The owner's choice, until the idea is approved.</summary>
    public bool FinerPictures { get; set; }

    /// <summary>The pages are drawn at the drawing service's half price, which can take up to a day. The chart, the
    /// cover and the redraws the owner asks for are drawn at once at the normal price. The owner's choice, until the
    /// idea is approved.</summary>
    public bool HalfPricePictures { get; set; }

    /// <summary>Who draws this book's pictures: null for the AI service in Settings, or <see cref="Ai.DrawingServices.Google"/>.
    /// The owner's choice, until the idea is approved.</summary>
    public string? DrawingService { get; set; }

    /// <summary>Whether this kind of book can wait for its pictures. A story collection can't: the owner approves
    /// it story by story, so each story would wait a day.</summary>
    public static bool CanWaitForPictures(BookType type) => type != BookType.StoryCollection;

    public BookStatus Status { get; private set; } = BookStatus.Idea;

    /// <summary>While an approved book is open for an update: the status it had before. Null for every other book.</summary>
    public BookStatus? UpdatingFrom { get; private set; }

    /// <summary>The book was finished before this update, so what is on sale is the earlier, approved version.</summary>
    public bool UpdatesFinishedBook => UpdatingFrom is { } from && BookStatusRules.Finished.Contains(from);

    public DateTimeOffset StatusChangedAt { get; private set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string CreatedBy { get; set; } = "";

    /// <summary>Set when the owner OKs spending past the per-book limit.</summary>
    public bool OverBudgetApproved { get; set; }

    /// <summary>A short reason shown on the book, such as why checks failed or why it is waiting.</summary>
    public string? StatusNote { get; set; }

    /// <summary>When the owner deleted the book, or null. A deleted book is in the archive: it keeps its status, pages, files,
    /// costs and sales, but no work or publishing happens on it until the owner brings it back.</summary>
    public DateTimeOffset? ArchivedAt { get; private set; }
    public string? ArchivedBy { get; private set; }

    /// <summary>The reason shown on a book whose work stopped because it was deleted.</summary>
    public const string ArchiveReason = "it was deleted while it was being made. Press “Try the current step again” to go on.";

    public void Archive(string by, DateTimeOffset at) => (ArchivedAt, ArchivedBy) = (at, by);

    /// <summary>Takes the book out of the archive, in the status it had. Work that was going on waits for the owner.</summary>
    public void BringBack()
    {
        (ArchivedAt, ArchivedBy) = (null, null);
        var waits = StatusNote?.StartsWith("Waiting", StringComparison.Ordinal) == true || StatusNote?.StartsWith("Stopped", StringComparison.Ordinal) == true;
        if (!waits && Status is (BookStatus.IdeaApproved or BookStatus.Generating or BookStatus.ChecksFailed or BookStatus.DraftApproved))
        {
            StatusNote = "Waiting: " + ArchiveReason;
        }
    }

    public List<BookVersion> Versions { get; set; } = [];
    public List<Approval> Approvals { get; set; } = [];
    public List<Listing> Listings { get; set; } = [];

    /// <summary>The newest version, or null before generation.</summary>
    public BookVersion? CurrentVersion => Versions.OrderByDescending(v => v.Number).FirstOrDefault();

    /// <summary>Moves the book to a new status, or throws when the move is not allowed.
    /// A book can only be queued for publishing after the owner approved it at all three gates, and a deleted book doesn't move.</summary>
    public void MoveTo(BookStatus next, string? note = null)
    {
        EnsureNotArchived();
        BookStatusRules.EnsureCanMove(Status, next);
        if (next == BookStatus.Queued && !HasPassedAllGates())
        {
            throw new InvalidOperationException("A book cannot be queued before it is approved at Gate 1, Gate 2 and Gate 3.");
        }

        if (next is BookStatus.Queued or BookStatus.Rejected)
        {
            UpdatingFrom = null; // The update is approved, or given up with the book.
        }

        SetStatus(next, note);
    }

    /// <summary>Takes an approved book back to Gate 2, to be changed and approved again.</summary>
    public void OpenForUpdate(string? note = null)
    {
        EnsureNotArchived();
        if (!BookStatusRules.CanUpdate.Contains(Status))
        {
            throw new InvalidOperationException("Only a book you have already approved can be opened for an update.");
        }

        UpdatingFrom ??= Status;
        SetStatus(BookStatus.DraftReady, note);
    }

    /// <summary>Ends an update without any change: the book is again where it was. The caller puts back the version.</summary>
    public void TakeBackUpdate()
    {
        EnsureNotArchived();
        if (UpdatingFrom is not { } from || Status != BookStatus.DraftReady)
        {
            throw new InvalidOperationException("This book isn't open for an update.");
        }

        UpdatingFrom = null;
        SetStatus(from, null);
    }

    private void EnsureNotArchived()
    {
        if (ArchivedAt is not null)
        {
            throw new InvalidOperationException("This book is in the archive. Bring it back first.");
        }
    }

    private void SetStatus(BookStatus next, string? note)
    {
        Status = next;
        StatusChangedAt = DateTimeOffset.UtcNow;
        StatusNote = note;
    }

    /// <summary>True when the newest decision at each of the three gates is an approval.</summary>
    public bool HasPassedAllGates() =>
        Enumerable.Range(1, 3).All(gate => Approvals
            .Where(a => a.Gate == gate)
            .OrderByDescending(a => a.At)
            .FirstOrDefault()?.Decision == ApprovalDecision.Approved);

    /// <summary>The kind of book in plain words, for screens.</summary>
    public string TypeLabel => Type switch
    {
        BookType.Colouring => "Colouring book",
        BookType.PictureStory => "Picture story",
        BookType.StoryCollection => "Story collection",
        BookType.Activity when MadeBook.Of(this) == MadeBookKind.Learning => "Learning book",
        BookType.Activity => "Activity book",
        BookType.HowToDraw => "How to draw book",
        BookType.Comic => "Comic story",
        BookType.ColourByExample => "Colouring with example",
        _ => Type.ToString(),
    };
}
