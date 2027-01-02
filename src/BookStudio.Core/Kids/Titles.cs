using System.Globalization;
using System.Text.RegularExpressions;
using BookStudio.Core.Books;

namespace BookStudio.Core.Kids;

/// <summary>What a child can do with a book in the app.</summary>
public enum TitleKind
{
    Story,
    Colouring,
    Comic,
}

/// <summary>Where one fixed copy of a book stands. See <see cref="ReleaseRules.CanMove"/>.</summary>
public enum ReleaseState
{
    /// <summary>Made, and waiting for the owner to look at it.</summary>
    InReview,

    /// <summary>In the app.</summary>
    Published,

    /// <summary>Taken out of the app.</summary>
    Withdrawn,

    /// <summary>A newer copy took its place.</summary>
    Replaced,
}

/// <summary>A book the owner picked for the kids' app. What is written here counts for the next copy; children see what
/// the published <see cref="Release"/> says.</summary>
public sealed class KidsTitle
{
    public const int MaxName = 200, MaxBlurb = 600;

    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid BookId { get; set; }

    /// <summary>The same for all languages of one book.</summary>
    public Guid OriginalBookId { get; set; }

    public TitleKind Kind { get; set; }
    public string Name { get; set; } = "";
    public string Blurb { get; set; } = "";
    public int AgeFrom { get; set; }
    public int AgeTo { get; set; }

    /// <summary>Shown first on the app's home screen.</summary>
    public bool Featured { get; set; }

    /// <summary>When the worker was asked to make a copy. Null when none is being made.</summary>
    public DateTimeOffset? PreparingSince { get; set; }

    /// <summary>Why the last copy couldn't be made, in words for the owner.</summary>
    public string? Problem { get; set; }

    /// <summary>The owner said that the book isn't in Amazon's KDP Select, which allows its digital form nowhere else.</summary>
    public DateTimeOffset? NotInKdpSelectAt { get; set; }
    public string? NotInKdpSelectBy { get; set; }

    /// <summary>Plays quietly below a voice. Null: none.</summary>
    public Guid? MusicId { get; set; }

    public DateTimeOffset AddedAt { get; set; }
    public string AddedBy { get; set; } = "";
}

/// <summary>A fixed copy of a book for the app. Only its state and who decided it ever change; the database refuses
/// everything else. It is kept as the proof of what children saw.</summary>
public sealed class Release
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid TitleId { get; set; }
    public int Number { get; set; }
    public int BookVersionNumber { get; set; }

    public TitleKind Kind { get; set; }
    public string Name { get; set; } = "";
    public string Blurb { get; set; } = "";
    public string Language { get; set; } = "";
    public int AgeFrom { get; set; }
    public int AgeTo { get; set; }

    /// <summary>The fingerprint of the small cover.</summary>
    public string Cover { get; set; } = "";

    /// <summary>Somebody reads this copy aloud.</summary>
    public bool HasVoice { get; set; }

    /// <summary>Everything a phone needs to show the book (<see cref="ReleaseContent"/>).</summary>
    public string ContentJson { get; set; } = "{}";
    public string ContentHash { get; set; } = "";

    public DateTimeOffset PreparedAt { get; set; }
    public string PreparedBy { get; set; } = "";

    // Only what follows may change.
    public ReleaseState State { get; set; } = ReleaseState.InReview;
    public DateTimeOffset? PublishedAt { get; set; }
    public string? PublishedBy { get; set; }
    public DateTimeOffset? WithdrawnAt { get; set; }
    public string? WithdrawnBy { get; set; }
    public string? WithdrawnWhy { get; set; }
}

/// <summary>A file of a copy, named by the SHA-256 of what is in it, so the same picture is stored once.</summary>
public sealed class ReleaseFile
{
    public Guid ReleaseId { get; set; }
    public string Hash { get; set; } = "";
    public int Bytes { get; set; }
    public string Type { get; set; } = "image/webp";
}

/// <summary>What a phone needs to colour a page.</summary>
/// <param name="Lines">The black lines on white, as the fingerprint of a picture.</param>
/// <param name="Map">A picture of the same size that says which area each dot belongs to.</param>
/// <param name="Areas">How many areas there are to fill.</param>
/// <param name="Largest">The share of the page the largest one covers, in percent.</param>
public sealed record KidsDrawing(string Lines, string Map, int Width, int Height, int Areas, int Largest)
{
    /// <summary>More than the space around a drawing usually has: perhaps its lines are open somewhere.</summary>
    public bool MayBeOpen => Largest > 75;
}

/// <summary>A picture in two sizes, as fingerprints, with the shape of the large one.</summary>
public sealed record KidsPicture(string Small, string Large, int Width, int Height);

/// <param name="Drawing">Only for a page to colour.</param>
/// <param name="Heading">The name of the story that starts here, or of the picture to colour.</param>
/// <param name="Layout">Null for the normal one, as <paramref name="Motion"/> and <paramref name="Spots"/> are when there is nothing.</param>
public sealed record KidsPage(int Number, string? Heading, string Text, KidsPicture Picture, string? Layout = null, string? Motion = null, IReadOnlyList<KidsSpot>? Spots = null, KidsDrawing? Drawing = null);

/// <summary>The inside of a copy, as the phone gets it.</summary>
/// <param name="Ai">How AI was used, in a sentence for parents.</param>
public sealed record ReleaseContent(string Ai, KidsPicture Cover, IReadOnlyList<KidsPage> Pages, long Bytes, IReadOnlyList<KidsNarration>? Voices = null, string? Music = null);

/// <summary>Something the owner asked for that can't be done, in words for the owner.</summary>
public sealed class KidsRuleException(string message) : InvalidOperationException(message);

/// <summary>Which books may go into the kids' app, and how a copy moves. These rules come after the three gates and replace none.</summary>
public static partial class ReleaseRules
{
    private static readonly Dictionary<ReleaseState, ReleaseState[]> Moves = new()
    {
        [ReleaseState.InReview] = [ReleaseState.Published],
        [ReleaseState.Published] = [ReleaseState.Withdrawn, ReleaseState.Replaced],
        [ReleaseState.Withdrawn] = [ReleaseState.Published, ReleaseState.Replaced],
        [ReleaseState.Replaced] = [],
    };

    public static bool CanMove(ReleaseState from, ReleaseState to) => Moves[from].Contains(to);

    /// <summary>What the book is in the app, or null when the app can't show this kind of book yet.</summary>
    public static TitleKind? KindOf(BookType type) => type switch
    {
        BookType.PictureStory or BookType.StoryCollection => TitleKind.Story,
        BookType.Colouring or BookType.ColourByExample => TitleKind.Colouring,
        BookType.Comic => TitleKind.Comic,
        _ => null,
    };

    /// <summary>Why this book may not be in the app, or null when it may. Needs the approvals, and the pages of the newest version.</summary>
    public static string? WhyNot(Book? book) =>
        book is null ? "This book is no longer in Book Studio."
        : book.ArchivedAt is not null ? "This book was deleted in Book Studio. Bring it back from the archive there first."
        : KindOf(book.Type) is null ? $"The app can't show this kind of book yet: {book.TypeLabel.ToLowerInvariant()}."
        : Ages(book.AgeRange) is null ? "This book is for adults."
        : !BookStatusRules.Finished.Contains(book.Status) || !book.HasPassedAllGates() ? "This book hasn't passed all three approvals, or was turned down or retired since."
        : book.CurrentVersion is not { } version ? "This book has no pages yet."
        : version.UnsafeReason();

    /// <summary>"4-8" as two numbers, "6+" up to 12. Null for adults.</summary>
    public static (int From, int To)? Ages(string range)
    {
        var numbers = Number().Matches(range).Select(m => int.Parse(m.Value, CultureInfo.InvariantCulture)).ToList();
        return numbers switch
        {
            [var one] when one < 18 => (one, Math.Max(one, 12)),
            [var from, var to, ..] when from <= to && from < 18 => (from, Math.Min(to, 18)),
            _ => null,
        };
    }

    [GeneratedRegex(@"\d{1,2}")]
    private static partial Regex Number();
}
