using BookStudio.Core.Stories;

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

    /// <summary>The <see cref="BookLook"/> these files were laid out in. 0 for files made before looks were counted.</summary>
    public int LookRevision { get; set; }

    /// <summary>Which page's drawing goes on the front cover. Null means page 1.</summary>
    public int? CoverPageNumber { get; set; }

    /// <summary>The cover's background colour, as a hex value from <see cref="CoverColours"/>. Null picks one from the title.</summary>
    public string? CoverColour { get; set; }

    /// <summary>The owner's back-cover text. Null uses the text the app writes.</summary>
    public string? BackCoverText { get; set; }

    /// <summary>The book's own main character, described in one sentence so every page draws them the same
    /// way. Invented by the AI with the page list; empty when the theme has no main character.</summary>
    public string? Hero { get; set; }

    public const int MaxHeroLength = 2000;

    /// <summary>The book's written look (<see cref="VisualBible"/>) as JSON, agreed at Gate 1. Null for books made
    /// before the visual bible, which are drawn exactly as before.</summary>
    public string? VisualBibleJson { get; set; }

    public VisualBible? VisualBible => VisualBible.Parse(VisualBibleJson);

    /// <summary>What this book helps children with, one line each, written by the AI with the page list and
    /// printed on the back cover ("This Book Helps Kids"). Null uses the checklist in Settings.</summary>
    public string? HelpsKids { get; set; }

    public const int MaxHelpsKidsLength = 600;

    /// <summary>This book's own words on the printable's welcome page, certificate and goodbye page
    /// (<see cref="PrintableWords"/>) as JSON. Null prints the general wording of Settings.</summary>
    public string? PrintableWordsJson { get; set; }

    public PrintableWords PrintableWords => PrintableWords.Parse(PrintableWordsJson);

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

    /// <summary>How the story was made (<see cref="Stories.StoryPlan"/>) as JSON. Null for books without a story and
    /// for versions made before Phase 23.</summary>
    public string? StoryPlanJson { get; set; }

    public StoryPlan? StoryPlan => StoryPlan.Parse(StoryPlanJson);

    /// <summary>The story review as JSON (Phase 23). Null until the story is reviewed. The next version keeps it: it says
    /// which words it read, so it is out of date as soon as those change, and a safety failure is never lost.</summary>
    public string? StoryReviewJson { get; set; }

    public StoryReviews StoryReviews => StoryReviews.Parse(StoryReviewJson);

    /// <summary>One story's pages in order (null: the book's only story).</summary>
    public List<Page> StoryPages(int? storyNumber) => [.. Pages.Where(p => p.StoryNumber == storyNumber).OrderBy(p => p.Number)];

    /// <summary>The pages that can't be approved as they are, because their words or picture failed a children's-safety
    /// check (hard rule 5). Gate 2 refuses to approve while there are any.</summary>
    public List<int> UnsafePageNumbers(int? storyNumber = null) =>
        [.. Pages.Where(p => (storyNumber is null || p.StoryNumber == storyNumber) && p.BlocksApproval).Select(p => p.Number).Order()];

    /// <summary>Why a draft can't be approved because of safety, or null when it can.</summary>
    public string? UnsafeReason(int? storyNumber = null) => UnsafePageNumbers(storyNumber) is { Count: > 0 } pages
        ? $"Page{(pages.Count == 1 ? "" : "s")} {string.Join(", ", pages)} failed a children's safety check, which can't be accepted. Redraw {(pages.Count == 1 ? "it" : "them")} or upload your own picture first."
        : null;

    /// <summary>True when a story can't be approved: the AI safety check or the app's own word list found something.</summary>
    public bool StorySafetyFailed(int? storyNumber) =>
        StoryReviews.For(storyNumber)?.Safe == false || StoryPages(storyNumber).Any(p => p.SafetyFailed);

    /// <summary>True when a history story can't be approved: its words now are not the ones that passed the check against
    /// the ticked facts, and the owner has not said they checked them.</summary>
    public bool StoryFactsHeld(int? storyNumber) =>
        StoryParts.Any(p => p.Number == storyNumber && p.HistoryJson is not null)
        && StoryReviews.For(storyNumber)?.FactsHold(StoryPages(storyNumber).Select(PageText.Of)) != true;

    /// <summary>Records which stored prompt and model wrote the words (or one story's words).</summary>
    public void RecordPrompt(StoryPromptUse use) => StoryPlanJson = (StoryPlan ?? new StoryPlan()).With(use).ToJson();

    /// <summary>Keeps the outline the words (or one story's words) were written from.</summary>
    public void RecordOutline(StoryOutline outline) => StoryPlanJson = (StoryPlan ?? new StoryPlan()).With(outline).ToJson();

    /// <summary>Records an AI rewrite of one page's words that the owner asked for, or why it was not used.</summary>
    public void RecordRewrite(WordRewrite rewrite) => StoryPlanJson = (StoryPlan ?? new StoryPlan()).With(rewrite).ToJson();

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
        PrintableWordsJson = PrintableWordsJson,
        CoverArtAssetId = CoverArtAssetId,
        StoryChartAssetId = StoryChartAssetId,
        StoryChartApprovedAt = StoryChartApprovedAt,
        StoryPlanJson = StoryPlanJson,
        StoryReviewJson = StoryReviewJson,
        Pages = Pages.OrderBy(p => p.Number).Select(p => p.Copy()).ToList(),
        StoryParts = StoryParts.OrderBy(s => s.Number).Select(s => s.Copy()).ToList(),
    };
}
