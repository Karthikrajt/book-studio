using BookStudio.Core.Books;
using BookStudio.Core.Stories;
using System.Text.Json;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Books;
using Microsoft.Extensions.Options;

namespace BookStudio.Infrastructure.Settings;

/// <summary>Everything about a book the owner can change in Settings: the starting values for new books,
/// prices, the AI-disclosure answers, and the fixed wording printed in every book.</summary>
public sealed record BookDefaults
{
    public string PenName { get; set; } = "Dhi-Ruv’s Adventure";
    public string AgeRange { get; set; } = "3-6";

    /// <summary>The brand's own heroes, put in every book's pictures and words. Empty lets the AI invent a
    /// character for each book.</summary>
    public string Heroes { get; set; } = DefaultHeroes;

    public const string DefaultHeroes =
        "Two Indian brothers. Dishu, the older boy (about 6, a head taller): short thick dark-brown hair in loose waves swept up at the front, never tight curls; big brown eyes; a red polo shirt with a collar and a small grey elephant on the chest. " +
        "Ruva, his little brother (about 4, smaller, rounder face): a round mop of tight little curls all over his head; big brown eyes; a yellow round-neck t-shirt with a small blue car on the chest. Both are cheerful, kind and curious.";

    /// <summary>The first starting description, which drew the two boys' hair too alike (wavy and curly).
    /// Settings that still have it get <see cref="DefaultHeroes"/>.</summary>
    public const string FirstHeroes =
        "Two Indian brothers. Dishu, the older boy (about 6): short wavy dark-brown hair, big brown eyes, a red polo shirt with a small grey elephant on it. Ruva, his little brother (about 4): curly brown hair, big brown eyes, a yellow t-shirt with a small blue car on it. Both are cheerful, kind and curious.";

    /// <summary>Where the heroes appear in a new book when its theme gives no clear hint (Settings → Book style).
    /// A theme such as "nature" or "animals" suggests <see cref="HeroPresence.SomePages"/> anyway.</summary>
    public HeroPresence DefaultHeroPresence { get; set; } = HeroPresence.SomePages;

    /// <summary>"How to draw" books for ages 5 and under get a dotted copy of the finished drawing to trace in the
    /// "Now you try!" box (Settings → Page style).</summary>
    public bool TraceForYoung { get; set; } = true;

    /// <summary>Activities left out of mixed activity books (Settings → Page style), by name. Empty uses them all.</summary>
    public List<string> ActivitiesOff { get; set; } = [];

    /// <summary>The activities a mixed activity book can use.</summary>
    public List<BookStudio.Core.Activities.ActivityKind> ActivitiesOn() =>
        BookStudio.Core.Activities.ActivityRules.All.Where(k => !ActivitiesOff.Contains(k.ToString())).ToList();

    /// <summary>The heroes' superhero outfits, added to their looks in a superhero book (Settings → Book defaults).</summary>
    public string SuperheroLook { get; set; } = Superheroes.DefaultLook;

    /// <summary>What superhero books may show, for the page planner: kind help only, never fighting.</summary>
    public string SuperheroRules { get; set; } = Superheroes.DefaultRules;

    /// <summary>More rules for superhero stories and comics, for the planner and the writer (Phase 24).</summary>
    public string SuperheroStoryRules { get; set; } = Superheroes.DefaultStoryRules;

    /// <summary>What the planner and writer of a superhero story are told, added after their prompt (so prompts the
    /// owner edited get it too). Empty in other books.</summary>
    public string SuperheroTextFor(Book book)
    {
        var rules = $"{SuperheroRules.Trim()} {SuperheroStoryRules.Trim()}".Trim();
        return book.Superheroes && HeroesFor(book).Length > 0 && rules.Length > 0 ? $"\n\n{rules}" : "";
    }

    /// <summary>The heroes' looks for one book: with their superhero outfits in a superhero book.</summary>
    public string HeroesFor(Book book)
    {
        var heroes = book.HeroPresence == HeroPresence.None ? "" : Heroes.Trim();
        if (HistoryRules.IsHistory(book))
        {
            return $"{heroes} {GrandparentsLook.Trim()}".Trim();
        }

        if (heroes.Length > 0 && book.FriendsLook is { Length: > 0 } friends)
        {
            return $"{heroes} {Friends.LookLine(friends)}";
        }

        return heroes.Length > 0 && book.Superheroes && SuperheroLook.Trim().Length > 0 ? $"{heroes} In this book they wear superhero outfits instead of the clothes above. {SuperheroLook.Trim()}" : heroes;
    }

    /// <summary>How Grandpa and Grandma look, added to the heroes in a history book (Settings → Book defaults).</summary>
    public string GrandparentsLook { get; set; } = HistoryRules.DefaultGrandparentsLook;

    /// <summary>"Author: …" on the front cover. Empty prints nothing.</summary>
    public string AuthorName { get; set; } = "";

    /// <summary>The social-media name printed on the back, such as @dhiruvsadventure. Empty hides the follow box.</summary>
    public string FollowHandle { get; set; } = "";

    /// <summary>A web address printed as a QR code in the follow box. Empty prints no code.</summary>
    public string FollowLink { get; set; } = "";

    /// <summary>The cover picture fills the whole front, with the words on cards on top (as in the brand's
    /// sample covers). Off puts it in a white frame, which prints sharper.</summary>
    public bool FullPictureCover { get; set; } = true;

    /// <summary>With a full-picture cover: the AI paints the brand, series, title and subtitle into the cover
    /// picture (as in the owner's sample covers), and the app prints only the logo, the ages badge and the author.
    /// The cover check reads the painted words back and flags any spelling mistake. Off prints every word.</summary>
    public bool CoverWordsInPicture { get; set; } = true;

    /// <summary>New picture stories, story collections and comics start with "Finer pictures" (the dearer drawing model
    /// at 2048 px, about 240 DPI in print instead of about 117), so they print sharp. The owner can still switch it off
    /// for one book before Gate 1 is approved. About twice the price of each picture.</summary>
    public bool FinerStoryPictures { get; set; } = true;

    /// <summary>Which version of these settings was last saved; older saved settings get the newer starting
    /// wording where they still had the old starting value. Null for settings saved before this was added.</summary>
    public int? Revision { get; set; }

    public const int CurrentRevision = 4;
    public int PageCount { get; set; } = 30;

    public decimal KdpPaperbackPriceUsd { get; set; } = 6.99m;

    /// <summary>A learning book has about 100 pages to write on. From $9.99, KDP pays 60% instead of 50%.</summary>
    public decimal LearningPaperbackPriceUsd { get; set; } = 9.99m;
    public decimal EtsyPrintablePriceUsd { get; set; } = 3.00m;

    /// <summary>Higher than on Etsy: Gumroad's fixed fees take $0.80 from every sale.</summary>
    public decimal GumroadPrintablePriceUsd { get; set; } = 5.00m;
    public decimal StoryEbookPriceUsd { get; set; } = 2.99m;
    public decimal StoryPaperbackPriceUsd { get; set; } = 9.99m;

    /// <summary>Colouring with example: colour printing costs more, and 60% royalty starts at $9.99.</summary>
    public decimal ExamplePaperbackPriceUsd { get; set; } = 12.99m;
    public decimal ExamplePrintablePriceUsd { get; set; } = 4.99m;

    public AiDisclosure Disclosure { get; set; } = new();

    /// <summary>Added to every Etsy and Gumroad description, before the AI statement.</summary>
    public string EtsyDownloadNote { get; set; } = "This is a digital download (PDF). No physical item will be shipped.";

    /// <summary>The back-cover text new books start with. {count}, {theme} and {ageRange} are filled in.</summary>
    public string BackCoverTemplate { get; set; } =
        "{count} original pictures about {theme}, each on its own page with a blank back. Thick, clear outlines and big spaces make colouring easy and fun.";

    /// <summary>The same for a colouring book with examples.</summary>
    public string ExampleBackText { get; set; } =
        "{count} original pictures about {theme}. Each page shows it small and finished in full colour, with a colour guide, and big for you to colour. Every page has a blank back.";

    /// <summary>The "What's inside" checklist on the back cover, one line each. {count}, {theme} and {ageRange}
    /// are filled in for each book.</summary>
    public List<string> BackBullets { get; set; } =
        ["{count} original pictures, each on its own page", "Big 8.5 × 11 inch pages", "Thick, clear lines for little hands", "Made for ages {ageRange}"];

    /// <summary>The checklist lines with the book's values filled in.</summary>
    public List<string> BackBulletsFor(int count, string theme, string ageRange) =>
        BackBullets.Select(b => Fill(b, count, theme, ageRange)).Where(b => b.Length > 0).ToList();

    private static string Fill(string text, int count, string theme, string ageRange) =>
        (GrownUps.Are(ageRange) ? text.Replace("ages {ageRange}", "adults", StringComparison.Ordinal).Replace(" for little hands", "", StringComparison.Ordinal) : text)
            .Replace("{count}", count.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("{theme}", theme, StringComparison.Ordinal)
            .Replace("{ageRange}", ageRange, StringComparison.Ordinal)
            .Trim();

    /// <summary>Quick additions offered under the prompt box in the page editor, one per line.</summary>
    public List<string> QuickPrompts { get; set; } = ["make it simpler", "thicker lines", "bigger", "fewer small details", "add a happy face", "more space to colour"];

    /// <summary>Quick additions for story pages (picture stories and story collections), one per line.</summary>
    public List<string> StoryQuickPrompts { get; set; } =
        ["happier faces", "show both boys clearly", "brighter colours", "softer bedtime colours", "simpler background", "closer view of the heroes", "keep the calm side clear for the words"];

    /// <summary>The quick prompts for a book of this type.</summary>
    public List<string> QuickPromptsFor(BookStudio.Core.Books.BookType type) =>
        BookStudio.Core.Books.BookTypes.IsStory(type) ? StoryQuickPrompts : QuickPrompts;

    /// <summary>Print the page name as a heading above each drawing, as in "Tiger on a Big Rock".</summary>
    public bool ShowPageNames { get; set; } = true;

    /// <summary>Print the page's fact in a "Did you know?" box under each drawing.</summary>
    public bool ShowFacts { get; set; } = true;

    /// <summary>Draw page 1 as a sample at Gate 1 (one paid picture, plus one more for every Redo). Off by
    /// default: Gate 1 shows the plan, names, facts and cost, and nothing is drawn until the idea is approved.</summary>
    public bool SampleAtGate1 { get; set; }

    /// <summary>Make a full-colour picture for the front cover after Gate 1 (one extra paid AI picture per
    /// book). Off puts one of the page drawings on the cover instead.</summary>
    public bool ColourCover { get; set; } = true;

    /// <summary>How many approved pictures of each locked character go with every page drawing (0 to 2): 1 sends the
    /// full-body view, 2 adds the front view. Each costs about ₹0.75 per drawing. The cover always gets at least one.</summary>
    public int CharacterPicturesPerPage { get; set; } = 1;

    public const int MaxCharacterPicturesPerPage = 2;

    /// <summary>Leave the back of every drawing blank so markers don't spoil the next picture. Off makes a
    /// thinner, cheaper book with a drawing on every page.</summary>
    public bool BlankBacks { get; set; } = true;

    /// <summary>The paper the paperback is printed on ("White" or "Cream"); it sets the spine width. White suits
    /// colouring books.</summary>
    public string Paper { get; set; } = PrintSpec.WhitePaper;

    public BookTexts Texts { get; set; } = new();

    /// <summary>The fixed wording printed in picture story books.</summary>
    public StoryTexts Story { get; set; } = new();

    /// <summary>The kinds of story the owner can pick on New book (Phase 15; picture stories and comics since 23). A kind only sets the tone,
    /// the closing line and an extra check; the flow is the same for every kind. Editable in Settings.</summary>
    public List<StoryKind> StoryKinds { get; set; } = StoryKind.Defaults();

    /// <summary>Pictures in each story of a story collection: the opening picture and inside pictures (1 to 3).</summary>
    public int CollectionPicturesPerStory { get; set; } = StoryPartRules.DefaultPicturesPerStory;

    /// <summary>Comic story books: the most panels, bubbles and words for each age band (Settings → Book
    /// defaults). The script prompt asks for them and the word check flags anything longer.</summary>
    public BookStudio.Core.Comics.ComicRules.LimitTable ComicLimits { get; set; } = new();

    /// <summary>How stories are written for each age group (Phase 23). Editable in Settings.</summary>
    public List<AgeProfile> AgeProfiles { get; set; } = AgeProfile.Defaults();

    /// <summary>How a story review becomes a score and a result (Phase 23). Editable in Settings.</summary>
    public ReviewScoring StoryScoring { get; set; } = new();

    /// <summary>The kind named <paramref name="name"/>, or null when there is none: the AI then chooses the shape.</summary>
    public StoryKind? KindNamed(string? name) =>
        string.IsNullOrWhiteSpace(name) ? null : (StoryKinds ?? []).FirstOrDefault(k => string.Equals(k.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>The kinds a story collection can have: the list above and always History, which has rules of its own. A
    /// line named "History" in Settings changes its tone, extra check and closing line.</summary>
    public IReadOnlyList<StoryKind> CollectionKinds =>
        [.. StoryKinds ?? [], .. (StoryKinds ?? []).Any(k => HistoryRules.IsHistoryKind(k.Name)) ? Array.Empty<StoryKind>() : [StoryKind.History]];

    /// <summary>The kind named <paramref name="name"/>, or the first kind (or a plain one) when it is gone.</summary>
    public StoryKind KindFor(string? name) =>
        CollectionKinds.FirstOrDefault(k => string.Equals(k.Name, name?.Trim(), StringComparison.OrdinalIgnoreCase))
        ?? (StoryKinds ?? []).FirstOrDefault()
        ?? new StoryKind { Name = name ?? "Custom", Tone = "warm and gentle", Closing = "The End" };

    /// <summary>The back-cover text for books without their own blurb.</summary>
    public string BackCoverText(int count, string theme, string ageRange, BookType type = BookType.Colouring) =>
        Fill(type == BookType.ColourByExample ? ExampleBackText : BackCoverTemplate, count, theme, ageRange);

    /// <summary>Checks the values. Returns a problem in plain words, or null.</summary>
    public string? Problem()
    {
        if (!PrintSpec.Papers.ContainsKey(Paper ?? ""))
        {
            return "Choose white or cream paper.";
        }

        if (CharacterPicturesPerPage is < 0 or > MaxCharacterPicturesPerPage)
        {
            return $"Character pictures per drawing must be 0 to {MaxCharacterPicturesPerPage}.";
        }

        if ((SuperheroLook ?? "").Length > 600 || (SuperheroRules ?? "").Length > 800 || (SuperheroStoryRules ?? "").Length > 800)
        {
            return "The superhero outfits can be up to 600 characters and each set of superhero rules up to 800.";
        }

        if ((GrandparentsLook ?? "").Trim().Length is 0 or > 700)
        {
            return "Grandpa and Grandma's looks need 1 to 700 characters.";
        }

        if (string.IsNullOrWhiteSpace(PenName) || PenName.Length > 100)
        {
            return "The pen name needs 1 to 100 characters.";
        }

        if (string.IsNullOrWhiteSpace(AgeRange) || AgeRange.Length > 20)
        {
            return "The age range needs 1 to 20 characters, such as 3-6.";
        }

        if (PageCount is < 10 or > 80)
        {
            return "The page count must be between 10 and 80.";
        }

        if (new[] { KdpPaperbackPriceUsd, LearningPaperbackPriceUsd, EtsyPrintablePriceUsd, GumroadPrintablePriceUsd, StoryEbookPriceUsd, StoryPaperbackPriceUsd, ExamplePaperbackPriceUsd, ExamplePrintablePriceUsd }.Any(p => p is <= 0 or > 1000))
        {
            return "Prices must be more than $0 and at most $1,000.";
        }

        if ((Story ?? new()).Problem() is { } storyProblem)
        {
            return storyProblem;
        }

        if (StoryKind.ListProblem(StoryKinds) is { } kindProblem)
        {
            return kindProblem;
        }

        if (AgeProfile.ListProblem(AgeProfiles) is { } ageProblem)
        {
            return ageProblem;
        }

        if ((StoryScoring ?? new()).Problem() is { } scoringProblem)
        {
            return scoringProblem;
        }

        if ((ComicLimits ?? new()).Problem() is { } comicProblem)
        {
            return comicProblem;
        }

        if (CollectionPicturesPerStory is < StoryPartRules.MinPicturesPerStory or > StoryPartRules.MaxPicturesPerStory)
        {
            return $"Pictures per story must be {StoryPartRules.MinPicturesPerStory} to {StoryPartRules.MaxPicturesPerStory}.";
        }

        if (BackCoverTemplate.Length is 0 or > 1000)
        {
            return "The back-cover text needs 1 to 1,000 characters.";
        }

        if (BackBullets.Count > 6 || BackBullets.Any(b => b.Length > 120))
        {
            return "The back-cover checklist can have up to 6 lines of up to 120 characters.";
        }

        if (Heroes.Length > 500)
        {
            return "The heroes' description can be up to 500 characters.";
        }

        if (AuthorName.Length > 80 || FollowHandle.Length > 60)
        {
            return "The author's name can be up to 80 characters and the social-media name up to 60.";
        }

        if (FollowLink.Length > 0 && (FollowLink.Length > 200 || !Uri.TryCreate(FollowLink, UriKind.Absolute, out var link) || link.Scheme != Uri.UriSchemeHttps))
        {
            return "The follow link must be a web address starting with https://, up to 200 characters.";
        }

        if (EtsyDownloadNote.Length > 500)
        {
            return "The Etsy download note can be up to 500 characters.";
        }

        if (Disclosure.Statement.Length > 500 || Disclosure.Tools.Length > 200)
        {
            return "The AI statement can be up to 500 characters and the tools up to 200.";
        }

        return Texts.Problem();
    }
}

/// <summary>The fixed wording printed in every picture story book (Phase 14).</summary>
public sealed record StoryTexts
{
    /// <summary>The label for the cover, in place of the colouring book's "COLOURING BOOK".</summary>
    public string CoverLabel { get; set; } = "PICTURE STORY";
    public string Dedication { get; set; } = "For every little reader who loves a good story.";
    public string MeetHeading { get; set; } = "Meet the characters";
    public string TheEnd { get; set; } = "The End";
    public string TalkHeading { get; set; } = "Let's talk about the story";
    public string HelpsHeading { get; set; } = "This book helps kids:";

    /// <summary>The small box on the back cover, in place of the colouring book's.</summary>
    public string BackBadge { get; set; } = "Read · Learn · Smile!";

    /// <summary>The cover label of a story collection.</summary>
    public string CollectionLabel { get; set; } = "STORY COLLECTION";

    /// <summary>The heading of a story collection's contents page.</summary>
    public string ContentsHeading { get; set; } = "Contents";

    /// <summary>The cover label of a comic story (Phase 22).</summary>
    public string ComicLabel { get; set; } = "COMIC STORY";

    /// <summary>The heading of a comic's free "make your own comic" page.</summary>
    public string MakeYourOwnHeading { get; set; } = "Make your own comic!";

    /// <summary>The heading over the facts after each story of a history book.</summary>
    public string FactsHeading { get; set; } = "What is true in this story";

    /// <summary>The small line under those facts.</summary>
    public string FactsNote { get; set; } = "Dishu, Ruva, their grandparents and their talk are made up. The facts above are true.";

    // ---- The printable PDF of a story book or comic (specs/086-printable-look) ----

    public string WelcomeHeading { get; set; } = "Welcome, Little Reader!";

    /// <summary>The title on the certificate, when the book has none of its own.</summary>
    public string Award { get; set; } = "Super Story Star";

    /// <summary>{pages} is the number of pages or stories, in words.</summary>
    public string AwardLine { get; set; } = "for reading all {pages}";

    public string FarewellLine { get; set; } = "Thank you for reading with us! Keep asking questions and keep telling stories.";

    /// <summary>The general words of every book with a story's own in place of the colouring ones. The pages are in colour, so the
    /// tip about black-and-white printing is left out.</summary>
    public BookTexts On(BookTexts texts, string coverLabel, string pagesLabel) => texts with
    {
        CoverLabel = coverLabel, BackBadge = BackBadge, PagesLabel = pagesLabel, InkTip = "", WelcomeHeading = WelcomeHeading, WelcomeLine = Dedication,
        ClosingHeading = Award, AwardLine = AwardLine, FarewellLine = FarewellLine,
    };

    /// <summary>The wording inside a book in another language: in a Tamil book every line the owner left as it was is
    /// printed in Tamil. A line the owner wrote stays as written.</summary>
    public StoryTexts For(string? language)
    {
        if (Core.Books.BookLanguages.Normalise(language) != Core.Books.BookLanguages.Tamil)
        {
            return this;
        }

        var start = new StoryTexts();
        return this with
        {
            Dedication = Dedication == start.Dedication ? "நல்ல கதைகளை விரும்பும் ஒவ்வொரு குட்டி வாசகருக்கும்." : Dedication,
            MeetHeading = MeetHeading == start.MeetHeading ? "கதை மாந்தர்கள்" : MeetHeading,
            TheEnd = TheEnd == start.TheEnd ? "முற்றும்" : TheEnd,
            TalkHeading = TalkHeading == start.TalkHeading ? "கதையைப் பற்றிப் பேசலாம்" : TalkHeading,
            HelpsHeading = HelpsHeading == start.HelpsHeading ? "இந்தப் புத்தகம் குழந்தைகளுக்கு:" : HelpsHeading,
            ContentsHeading = ContentsHeading == start.ContentsHeading ? "உள்ளடக்கம்" : ContentsHeading,
            MakeYourOwnHeading = MakeYourOwnHeading == start.MakeYourOwnHeading ? "நீங்களே ஒரு காமிக்ஸ் உருவாக்குங்கள்!" : MakeYourOwnHeading,
            FactsHeading = FactsHeading == start.FactsHeading ? "இந்தக் கதையில் எவை உண்மை" : FactsHeading,
            FactsNote = FactsNote == start.FactsNote ? "டிஷு, ருவா, அவர்களின் தாத்தா பாட்டி, அவர்களின் பேச்சு ஆகியவை கற்பனை. மேலே உள்ள தகவல்கள் உண்மை." : FactsNote,
        };
    }

    public IEnumerable<string> All => [WelcomeHeading, Award, AwardLine, FarewellLine, CoverLabel, Dedication, MeetHeading, TheEnd, TalkHeading, HelpsHeading, BackBadge, CollectionLabel, ContentsHeading, ComicLabel, MakeYourOwnHeading, FactsHeading, FactsNote];

    public string? Problem() => All.Any(t => t is null || t.Length > 200) ? "Each piece of story-book wording can be up to 200 characters." : null;
}

/// <summary>A kind of story collection (Bedtime, Festivals…): the tone the writer follows, the extra check every
/// story must pass, and the short line printed after each story. Settings data, so a new kind needs no code.</summary>
public sealed record StoryKind
{
    public string Name { get; set; } = "";

    /// <summary>The tone and the kind of ending, such as "calm and gentle; ends with everyone falling asleep".</summary>
    public string Tone { get; set; } = "";

    /// <summary>What the extra check looks for, such as "nothing exciting or loud". Empty: only the safety check.</summary>
    public string Check { get; set; } = "";

    /// <summary>The line printed after each story, such as "Goodnight".</summary>
    public string Closing { get; set; } = "The End";

    public static List<StoryKind> Defaults() =>
    [
        new() { Name = "Bedtime", Tone = "calm, slow and gentle; ends with the characters falling asleep safe and happy", Check = "nothing exciting, loud or surprising at all", Closing = "Goodnight" },
        new() { Name = "Good habits and values", Tone = "warm; a small everyday problem that kindness, sharing or honesty solves", Check = "the lesson is shown through what the characters do, not preached", Closing = "The End" },
        new() { Name = "Festivals", Tone = "joyful; an Indian festival seen through the brothers' day with family", Check = "customs are described respectfully and correctly", Closing = "The End" },
        new() { Name = "Everyday adventures", Tone = "fun, curious and a little surprising, always safe and close to home", Check = "no danger and no child alone or lost", Closing = "The End" },
        new() { Name = "First learning", Tone = "playful; numbers, colours, shapes or animals woven into the story", Check = "every fact is correct and right for the age range", Closing = "The End" },
        new() { Name = "Custom", Tone = "warm and gentle, following the owner's idea", Check = "", Closing = "The End" },
    ];

    /// <summary>The built-in kind of history books (<see cref="HistoryRules"/>).</summary>
    public static StoryKind History => new()
    {
        Name = HistoryRules.Kind,
        Tone = "warm and curious; Grandpa or Grandma tells Dishu and Ruva a true story about a person from India's past; starts and ends at home",
        Check = "a grandparent tells it, the boys ask questions, it starts and ends at home, and nobody from the past is made a villain because of religion, community or country",
        Closing = "The End",
    };

    /// <summary>Reads the Settings box: one kind per line, "Name | Tone | Extra check | Closing line".</summary>
    public static List<StoryKind> Parse(string? text) =>
        (text ?? "").Replace("\r", "", StringComparison.Ordinal).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Split('|', StringSplitOptions.TrimEntries))
            .Where(parts => parts[0].Length > 0)
            .Select(parts => new StoryKind
            {
                Name = parts[0],
                Tone = parts.Length > 1 ? parts[1] : "",
                Check = parts.Length > 2 ? parts[2] : "",
                Closing = parts.Length > 3 && parts[3].Length > 0 ? parts[3] : "The End",
            })
            .ToList();

    /// <summary>The Settings box text for <paramref name="kinds"/>.</summary>
    public static string Format(IEnumerable<StoryKind> kinds) =>
        string.Join("\n", kinds.Select(k => $"{k.Name} | {k.Tone} | {k.Check} | {k.Closing}"));

    public static string? ListProblem(IReadOnlyList<StoryKind>? kinds)
    {
        if (kinds is null || kinds.Count == 0 || kinds.Count > 20)
        {
            return "Add 1 to 20 kinds of story collection.";
        }

        if (kinds.Any(k => string.IsNullOrWhiteSpace(k.Name) || k.Name.Length > 40 || k.Tone.Length > 300 || k.Check.Length > 300 || k.Closing.Length > 60))
        {
            return "Each story kind needs a name of up to 40 characters, a tone and a check of up to 300, and a closing line of up to 60.";
        }

        return kinds.Select(k => k.Name.Trim().ToLowerInvariant()).Distinct().Count() == kinds.Count ? null : "Two story kinds have the same name.";
    }
}

/// <summary>The fixed wording printed in every colouring book.</summary>
public sealed record BookTexts
{
    public string CoverLabel { get; set; } = "COLOURING BOOK";
    public string BelongsTo { get; set; } = "This book belongs to";
    public string CopyrightNote { get; set; } = "No part of this book may be copied or sold without permission, except that the buyer may colour the pages for personal use.";
    public string AboutBook { get; set; } = "About this book: every picture was chosen, checked and arranged by the author.";
    public string Tip { get; set; } = "Tip: place a sheet of card behind the page when using markers.";
    public string ColourTestHeading { get; set; } = "Test your colours";
    public string ColourTestLine { get; set; } = "Try each pen or crayon in a box before you start.";
    public string BackHeading { get; set; } = "This Book Helps Kids:";

    /// <summary>The small box on the back, next to the follow box.</summary>
    public string BackBadge { get; set; } = "Colour · Learn · Celebrate!";

    /// <summary>The heading of the follow box on the back. {brand} is the pen name.</summary>
    public string FollowHeading { get; set; } = "Follow {brand}";

    /// <summary>Before the name on the front cover, as in "Author: …".</summary>
    public string AuthorLabel { get; set; } = "Author:";
    public string ClosingHeading { get; set; } = "Well done!";
    public string ClosingLine { get; set; } = "You coloured every page of";
    public string AwardedTo { get; set; } = "Awarded to";
    public string PrintableLicence { get; set; } = "This PDF is licensed for personal, household or single-classroom educational use. You may print copies for your household or your own classroom.\nDo not resell, redistribute, forward, publicly upload or commercially reproduce this PDF or its illustrations without permission. For school-wide or commercial use, contact us via {website}.";

    /// <summary>The starting licence before the owner's tiger sample (revision 4).</summary>
    public const string FirstPrintableLicence = "For personal use only: print as many copies as you like for your family or classroom; please don't resell or share the file.";

    // ---- The printable PDF, after the owner's tiger sample (specs/086-printable-look) ----

    /// <summary>The shop's address, in the foot of every printable page and as the QR code on the last one.</summary>
    public string Website { get; set; } = "dhiruvs.in";

    /// <summary>The pages a book has, on its cover and certificate. {count} is their number.</summary>
    public string PagesLabel { get; set; } = "{count} colouring pages";

    public string NoteHeading { get; set; } = "A little note for grown-ups";

    /// <summary>{paper} is the paper's name.</summary>
    public string PrintTip { get; set; } = "Print on {paper} paper using Actual Size (100%), or Fit if your printer crops the edges.";

    /// <summary>{last} is the last page's number. Left out when the pages are in colour.</summary>
    public string InkTip { get; set; } = "Print single-sided; use black-and-white mode for pages 2–{last}. Skip the cover to save colour ink.";

    public string LicenceHeading { get; set; } = "Your digital download licence";

    public string CertificateHeading { get; set; } = "CERTIFICATE OF COMPLETION";

    public string CertificateLine { get; set; } = "This certificate is proudly awarded to";

    /// <summary>{pages} is <see cref="PagesLabel"/>, filled in.</summary>
    public string AwardLine { get; set; } = "for completing all {pages}";

    public string FarewellHeading { get; set; } = "See You on Our Next Adventure!";

    /// <summary>Only in books with the brand's heroes.</summary>
    public string FarewellHug { get; set; } = "A big hug from Dishu & Ruva!";

    public string FarewellLine { get; set; } = "You worked so carefully and learned so much. Keep asking questions and keep creating!";

    public string MoreHeading { get; set; } = "Find more printable adventures";

    /// <summary>The social-media names under the QR code, one line each.</summary>
    public string SocialLines { get; set; } = "Instagram: @dhiruvsadventure\nFacebook: @dhiruvsadventure";

    public string SourcesHeading { get; set; } = "For curious grown-ups: fact sources";

    /// <summary>The heading above each drawing. {name} is the page's name.</summary>
    public string PageHeading { get; set; } = "{name}";

    /// <summary>The starting heading before the owner's tiger sample (revision 4).</summary>
    public const string FirstPageHeading = "Colour the {name}!";

    public string FactHeading { get; set; } = "Did you know?";

    /// <summary>The heading of the welcome page at the start of the printable PDF.</summary>
    public string WelcomeHeading { get; set; } = "Welcome, Little Artist!";

    /// <summary>The line under it. {count} is the number of pictures.</summary>
    public string WelcomeLine { get; set; } = "Grab your crayons and bring these {count} pictures to life. Colour them any way you like: there are no wrong colours!";

    /// <summary>A short line about the company, printed next to the logo on the cover and at the end. Empty
    /// prints nothing.</summary>
    public string BrandTagline { get; set; } = DefaultTagline;

    public const string DefaultTagline = "Two Little Brothers. Endless Adventures!";

    // ---- "How to draw" books: these replace the colouring words above ----

    public string DrawCoverLabel { get; set; } = "HOW TO DRAW";

    /// <summary>The heading above each step-by-step page. {name} is the page's name.</summary>
    public string DrawHeading { get; set; } = "How to draw {name}";

    /// <summary>The box under the steps where the child draws on their own.</summary>
    public string TryHeading { get; set; } = "Now you try!";

    /// <summary>Under <see cref="TryHeading"/> when the box has a dotted drawing to trace (young children).</summary>
    public string TraceLine { get; set; } = "Trace the dots first, then draw your own.";

    public string DrawWelcomeLine { get; set; } = "Grab a pencil and learn to draw these {count} pictures, one easy step at a time. Then colour them in!";

    public string DrawClosingLine { get; set; } = "You learned to draw every picture in";

    // ---- Activity books (Phase 21): these replace the colouring words above ----

    public string ActivityCoverLabel { get; set; } = "ACTIVITY BOOK";

    /// <summary>The heading above each activity page. {name} is the page's title.</summary>
    public string ActivityHeading { get; set; } = "{name}";

    public string ActivityWelcomeLine { get; set; } = "Grab a pencil and enjoy these {count} puzzles: mazes, matching, counting and more. The answers are at the back!";

    public string ActivityClosingLine { get; set; } = "You finished every puzzle in";

    // ---- Learning books (Phase 55): these replace the activity words above ----

    public string LearningCoverLabel { get; set; } = "TRACE & LEARN";

    public string LearningWelcomeLine { get; set; } = "Grab a pencil! There are {count} pages to trace, count and write. Start at the dot, follow the arrows and take your time.";

    public string LearningClosingLine { get; set; } = "You wrote on every page of";

    /// <summary>The heading of the answers section at the back.</summary>
    public string AnswersHeading { get; set; } = "Answers";

    /// <summary>The label under each answer. {number} is the puzzle's page number.</summary>
    public string AnswerLabel { get; set; } = "Page {number}";

    /// <summary>The colours of colour-by-number pages, in order (1 = the first), separated by commas.</summary>
    public string ColourWords { get; set; } = "red, yellow, blue, green, orange, purple";

    /// <summary>The colour words as a list.</summary>
    public List<string> ColourList() => ColourWords.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();

    // ---- Colouring with example (Phase 33): these replace the colouring words above ----

    public string ExampleCoverLabel { get; set; } = "COLOUR BY EXAMPLE";

    /// <summary>The heading at the top of the page. {name} is the page's name.</summary>
    public string ExampleHeading { get; set; } = "{name}";

    /// <summary>The label of the colours next to the small finished picture.</summary>
    public string GuideHeading { get; set; } = "Colour guide";

    /// <summary>The guide's colour names, in this order, separated by commas.</summary>
    public string GuideColours { get; set; } = "Red, Orange, Yellow, Light green, Green, Light blue, Blue, Purple, Pink, Brown, Peach, Grey";

    /// <summary>The guide's colour names as a list.</summary>
    public List<string> GuideNames() => GuideColours.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();

    public string ExampleIntroLine { get; set; } = "Look at the small picture at the top, then colour the big one yourself. There are {count} pictures. Follow the colour guide, or choose your own colours!";

    public string DrawOwnHeading { get; set; } = "Draw and colour your own character";

    /// <summary>The words for one book. A learning book has its own label and lines on top of the activity ones.</summary>
    public BookTexts For(Book book) => BookStudio.Core.Activities.MadeBook.Of(book) == BookStudio.Core.Activities.MadeBookKind.Learning
        ? For(book.Type) with { CoverLabel = LearningCoverLabel, WelcomeLine = LearningWelcomeLine, ClosingLine = LearningClosingLine, PagesLabel = "{count} pages to write on" }
        : For(book.Type);

    /// <summary>The words for one kind of book: the "how to draw" ones in a how-to-draw book, the activity ones in an activity book.</summary>
    public BookTexts For(BookType type) => type switch
    {
        BookType.HowToDraw => this with { CoverLabel = DrawCoverLabel, PageHeading = DrawHeading, WelcomeLine = DrawWelcomeLine, ClosingLine = DrawClosingLine, PagesLabel = "{count} drawing lessons" },
        BookType.Activity => this with { CoverLabel = ActivityCoverLabel, PageHeading = ActivityHeading, WelcomeLine = ActivityWelcomeLine, ClosingLine = ActivityClosingLine, PagesLabel = "{count} puzzles" },
        BookType.ColourByExample => this with { CoverLabel = ExampleCoverLabel, PageHeading = ExampleHeading, WelcomeLine = ExampleIntroLine },
        _ => this,
    };

    // ---- Books for adults: these replace the children's words above ----

    public string GrownUpWelcomeHeading { get; set; } = "Welcome!";
    public string GrownUpBackHeading { get; set; } = "Inside this book:";

    /// <summary>The line about the company in a book for adults. Empty prints nothing.</summary>
    public string GrownUpTagline { get; set; } = "";

    /// <summary>The words for the readers of one book: a book for adults isn't addressed to children.</summary>
    public BookTexts ForReaders(string? ageRange) => GrownUps.Are(ageRange)
        ? this with { WelcomeHeading = GrownUpWelcomeHeading, BackHeading = GrownUpBackHeading, BrandTagline = GrownUpTagline, NoteHeading = "Before you print", FarewellHeading = "Thank you!", FarewellLine = "We hope you enjoyed every page." }
        : this;

    public IEnumerable<string> All => [GrownUpWelcomeHeading, GrownUpBackHeading, GrownUpTagline, CoverLabel, BelongsTo, CopyrightNote, AboutBook, Tip, ColourTestHeading, ColourTestLine, BackHeading, BackBadge, FollowHeading, AuthorLabel, ClosingHeading, ClosingLine, AwardedTo, PrintableLicence, Website, PagesLabel, NoteHeading, PrintTip, InkTip, LicenceHeading, CertificateHeading, CertificateLine, AwardLine, FarewellHeading, FarewellHug, FarewellLine, MoreHeading, SocialLines, SourcesHeading, PageHeading, FactHeading, BrandTagline, WelcomeHeading, WelcomeLine, DrawCoverLabel, DrawHeading, TryHeading, TraceLine, DrawWelcomeLine, DrawClosingLine, ActivityCoverLabel, ActivityHeading, ActivityWelcomeLine, ActivityClosingLine, LearningCoverLabel, LearningWelcomeLine, LearningClosingLine, AnswersHeading, AnswerLabel, ColourWords, ExampleCoverLabel, ExampleHeading, GuideHeading, GuideColours, ExampleIntroLine, DrawOwnHeading];

    /// <summary>The page heading with the page's name filled in.</summary>
    public string HeadingFor(string name) => (PageHeading ?? "").Replace("{name}", name, StringComparison.Ordinal);

    public string? Problem()
    {
        if (All.Any(t => t is null || t.Length > 400))
        {
            return "Each piece of book wording can be up to 400 characters.";
        }

        if (BrandTagline.Length > 80 || GrownUpTagline.Length > 80)
        {
            return "The company tagline can be up to 80 characters, so it fits on the cover.";
        }

        if (Website.Length > 0 && (Website.Length > 60 || Website.Contains("//", StringComparison.Ordinal) || !Uri.TryCreate("https://" + Website, UriKind.Absolute, out _)))
        {
            return "Write the website without https://, such as dhiruvs.in, in up to 60 characters. Empty prints none.";
        }

        if (!DrawHeading.Contains("{name}", StringComparison.Ordinal))
        {
            return "The \"how to draw\" page heading needs {name} where the page's name goes.";
        }

        if (!ExampleHeading.Contains("{name}", StringComparison.Ordinal))
        {
            return "The \"colouring with example\" page heading needs {name} where the page's name goes.";
        }

        if (GuideNames().Count != BookStudio.Infrastructure.Imaging.ColourGuide.Kinds)
        {
            return $"The colour guide needs exactly {BookStudio.Infrastructure.Imaging.ColourGuide.Kinds} colour names, separated by commas, in the same order as the starting ones.";
        }

        return PageHeading.Contains("{name}", StringComparison.Ordinal) ? null : "The page heading needs {name} where the page's name goes.";
    }
}

/// <summary>Reads and saves <see cref="BookDefaults"/>. A saved copy in the database wins; before the first save,
/// the values come from configuration (the "Books" section) and the built-in wording.</summary>
public sealed class BookDefaultsStore(AppSettings settings, IOptions<BookStudioOptions> options)
{
    public const string Key = "Books:Defaults";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<BookDefaults> GetAsync(CancellationToken cancellationToken = default)
    {
        var saved = await settings.GetAsync(Key, "", cancellationToken);
        if (saved.Length > 0)
        {
            try
            {
                if (JsonSerializer.Deserialize<BookDefaults>(saved, Json) is { } value)
                {
                    // "Little Lotus Books" was only a stand-in until the owner's brand was known.
                    var penName = value.PenName == BookStudioOptions.OldPlaceholderPenName ? options.Value.DefaultPenName : value.PenName;
                    var texts = value.Texts ?? new BookTexts();

                    // Settings saved before the brand's sample covers keep their own wording, except the two
                    // starting values that the samples replaced: no tagline, and "What's inside".
                    if (value.Revision is null or < 2)
                    {
                        if (texts.BrandTagline.Length == 0)
                        {
                            texts = texts with { BrandTagline = BookTexts.DefaultTagline };
                        }

                        if (texts.BackHeading == "What's inside")
                        {
                            texts = texts with { BackHeading = new BookTexts().BackHeading };
                        }
                    }

                    // Revision 3: the starting heroes' description, unchanged by the owner, gets the clearer one.
                    var heroes = value.Revision is null or < 3 && value.Heroes == BookDefaults.FirstHeroes ? BookDefaults.DefaultHeroes : value.Heroes;

                    // Revision 4: the same for the page heading and the licence that the owner's tiger sample replaced.
                    if (value.Revision is null or < 4)
                    {
                        texts = texts with
                        {
                            PageHeading = texts.PageHeading == BookTexts.FirstPageHeading ? new BookTexts().PageHeading : texts.PageHeading,
                            PrintableLicence = texts.PrintableLicence == BookTexts.FirstPrintableLicence ? new BookTexts().PrintableLicence : texts.PrintableLicence,
                        };
                    }

                    return value with { PenName = penName, Heroes = heroes, Texts = texts, Disclosure = value.Disclosure ?? FromConfig().Disclosure };
                }
            }
            catch (JsonException)
            {
                // A damaged value falls back to the defaults below rather than breaking every book.
            }
        }

        return FromConfig();
    }

    /// <summary>Saves new defaults. Returns a problem in plain words, or null when saved.</summary>
    public async Task<string?> SaveAsync(BookDefaults value, CancellationToken cancellationToken = default)
    {
        var cleaned = value with
        {
            Revision = BookDefaults.CurrentRevision,
            Heroes = value.Heroes.Trim(),
            SuperheroLook = (value.SuperheroLook ?? "").Trim(),
            SuperheroRules = (value.SuperheroRules ?? "").Trim(),
            SuperheroStoryRules = (value.SuperheroStoryRules ?? "").Trim(),
            GrandparentsLook = (value.GrandparentsLook ?? "").Trim(),
            AuthorName = value.AuthorName.Trim(),
            FollowHandle = value.FollowHandle.Trim(),
            FollowLink = value.FollowLink.Trim(),
            PenName = value.PenName.Trim(),
            AgeRange = value.AgeRange.Trim(),
            QuickPrompts = value.QuickPrompts.Select(p => p.Trim()).Where(p => p.Length > 0).Distinct().Take(12).ToList(),
            StoryQuickPrompts = (value.StoryQuickPrompts ?? []).Select(p => p.Trim()).Where(p => p.Length > 0).Distinct().Take(12).ToList(),
            BackBullets = value.BackBullets.Select(p => p.Trim()).Where(p => p.Length > 0).ToList(),
        };
        if (cleaned.Problem() is { } problem)
        {
            return problem;
        }

        await settings.SetAsync(Key, JsonSerializer.Serialize(cleaned, Json), cancellationToken);
        await settings.SaveAsync(cancellationToken);
        return null;
    }

    public async Task ResetAsync(CancellationToken cancellationToken = default)
    {
        await settings.SetAsync(Key, "", cancellationToken);
        await settings.SaveAsync(cancellationToken);
    }

    private BookDefaults FromConfig()
    {
        var o = options.Value;
        return new BookDefaults
        {
            PenName = o.DefaultPenName,
            KdpPaperbackPriceUsd = o.KdpPaperbackPriceUsd,
            EtsyPrintablePriceUsd = o.EtsyPrintablePriceUsd,
            Disclosure = Copy(o.DefaultDisclosure),
        };
    }

    private static AiDisclosure Copy(AiDisclosure d) => new()
    {
        Text = d.Text,
        Images = d.Images,
        Translation = d.Translation,
        Tools = d.Tools,
        Statement = d.Statement,
    };
}
