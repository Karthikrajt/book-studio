namespace BookStudio.Core.Books;

/// <summary>One version of a book's contents. Every regeneration or edit makes a new version;
/// old versions are never changed.</summary>
public sealed class BookVersion
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid BookId { get; set; }
    public int Number { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Why this version was made, such as "Redo page 4: make the elephant smaller".</summary>
    public string? Notes { get; set; }

    /// <summary>The structured plan the text model returned (outline, page list), as JSON.</summary>
    public string? ManuscriptJson { get; set; }

    /// <summary>The interior and cover files laid out from this version, once made.</summary>
    public string? InteriorPdfPath { get; set; }
    public string? CoverPdfPath { get; set; }
    public string? PrintablePdfPath { get; set; }

    /// <summary>Which page's drawing goes on the front cover. Null means page 1.</summary>
    public int? CoverPageNumber { get; set; }

    /// <summary>The cover's background colour, as a hex value from <see cref="CoverColours"/>. Null picks one from the title.</summary>
    public string? CoverColour { get; set; }

    /// <summary>The owner's back-cover text. Null uses the text the app writes.</summary>
    public string? BackCoverText { get; set; }

    /// <summary>The book's own main character, described in one sentence so every page draws them the same
    /// way. Invented by the AI with the page list; empty when the theme has no main character.</summary>
    public string? Hero { get; set; }

    public const int MaxHeroLength = 1200;

    /// <summary>The book's written look (<see cref="VisualBible"/>) as JSON, agreed at Gate 1. Null for books made
    /// before the visual bible, which are drawn exactly as before.</summary>
    public string? VisualBibleJson { get; set; }

    public VisualBible? VisualBible => VisualBible.Parse(VisualBibleJson);

    /// <summary>What this book helps children with, one line each, written by the AI with the page list and
    /// printed on the back cover ("This Book Helps Kids"). Null uses the checklist in Settings.</summary>
    public string? HelpsKids { get; set; }

    public const int MaxHelpsKidsLength = 600;

    /// <summary>The full-colour front-cover picture, when one was made.</summary>
    public Guid? CoverArtAssetId { get; set; }

    /// <summary>Page number 0 on the cover picker means "the colour cover picture".</summary>
    public const int CoverArtPage = 0;

    /// <summary>True when the front cover shows the colour picture rather than a page's drawing.</summary>
    public bool UsesCoverArt => CoverArtAssetId is not null && CoverPageNumber is null or CoverArtPage;

    /// <summary>A picture story's chart picture (characters, places and key things), drawn after Gate 1. Every
    /// page picture is drawn with it. Null for colouring books.</summary>
    public Guid? StoryChartAssetId { get; set; }

    /// <summary>When the owner approved the chart. No page picture is drawn before this.</summary>
    public DateTimeOffset? StoryChartApprovedAt { get; set; }

    public List<Page> Pages { get; set; } = [];

    /// <summary>A story collection's stories, in order. Empty for other books.</summary>
    public List<StoryPart> StoryParts { get; set; } = [];

    /// <summary>Makes the next version: a copy of every page that later steps may change.
    /// The pages keep pointing at the same images until a page is redrawn.</summary>
    public BookVersion CopyAsNext(string notes) => new()
    {
        BookId = BookId,
        Number = Number + 1,
        Notes = notes,
        ManuscriptJson = ManuscriptJson,
        CoverPageNumber = CoverPageNumber,
        CoverColour = CoverColour,
        BackCoverText = BackCoverText,
        Hero = Hero,
        VisualBibleJson = VisualBibleJson,
        HelpsKids = HelpsKids,
        CoverArtAssetId = CoverArtAssetId,
        StoryChartAssetId = StoryChartAssetId,
        StoryChartApprovedAt = StoryChartApprovedAt,
        Pages = Pages.OrderBy(p => p.Number).Select(p => p.Copy()).ToList(),
        StoryParts = StoryParts.OrderBy(s => s.Number).Select(s => s.Copy()).ToList(),
    };
}
