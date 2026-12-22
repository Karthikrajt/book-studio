using BookStudio.Core.Books;
using BookStudio.Core.Comics;
using BookStudio.Core.Stories;

namespace BookStudio.Tests.Stories;

/// <summary>Phase 23, PR 3: the free story checks find real problems and leave good stories alone.</summary>
public sealed class StoryChecksTests
{
    private static readonly string[] Heroes = ["Dishu", "Ruva"];

    private static readonly string[] Good =
    [
        "Dishu held the red kite. Ruva held the string.",
        "The wind pulled hard. Snap! Off went the kite.",
        "\"Follow that tail!\" said Ruva. They ran to the mango tree.",
        "Dishu shook a branch. Down came the kite, and one fat mango.",
    ];

    private static AgeProfile Profile(string ages) => AgeProfile.For(ages, null);

    private static List<PageText> Pages(params string[] texts) => texts.Select((t, i) => new PageText(i + 1, t, "Dishu and Ruva outside")).ToList();

    private static List<StoryFinding> Warnings(IReadOnlyList<PageText> pages, StoryOutline? outline = null, string ages = "5-7", string language = "English", bool edition = false) =>
        StoryChecks.Check(pages, outline, Heroes, Profile(ages), language, edition).Where(f => f.Warning).ToList();

    private static StoryOutline Outline(params OutlinePage[] pages) => new() { Goal = "g", Ending = "e", Pages = [.. pages] };

    [Fact]
    public void A_good_story_has_no_warnings() => Assert.Empty(Warnings(Pages(Good)));

    [Fact]
    public void A_repeated_sentence_is_found_whatever_its_punctuation()
    {
        var finding = Assert.Single(Warnings(Pages("They ran up the hill. Dishu waved.", "Ruva laughed.", "THEY ran up the hill!")));
        Assert.Equal(StoryChecks.RepeatedSentence, finding.Name);
        Assert.Contains("pages 1, 3", finding.Detail);
        Assert.Equal(3, finding.Page);
    }

    [Fact]
    public void A_planned_refrain_and_short_phrases_may_repeat()
    {
        var pages = Pages("Up, up and away we go! Yes, please!", "Yes, please! Up, up and away we go!", "\"Up, up and away we go!\" sang Ruva.");
        Assert.Empty(Warnings(pages, new StoryOutline { Refrain = "Up, up and away we go" }));
        Assert.Contains(Warnings(pages), f => f.Name == StoryChecks.RepeatedSentence);
    }

    [Fact]
    public void A_repeated_paragraph_is_reported_once()
    {
        const string same = "The moon was round and bright. It smiled at the two boys.";
        var finding = Assert.Single(Warnings(Pages($"Night came.\n\n{same}", "Dishu yawned.", same)));
        Assert.Equal(StoryChecks.RepeatedParagraph, finding.Name);
    }

    [Fact]
    public void Two_pages_that_say_nearly_the_same_thing_are_found()
    {
        var finding = Assert.Single(Warnings(Pages("Dishu looks for the lost kite behind the big old well today", "Ruva naps.", "Dishu looks for the lost kite behind the big old well again")));
        Assert.Equal(StoryChecks.SimilarPages, finding.Name);
    }

    [Theory]
    [InlineData(new[] { 1, 2, 3 }, false)]
    [InlineData(new[] { 1, 3, 4 }, true)]
    [InlineData(new[] { 1, 2, 2 }, true)]
    public void Pages_must_run_in_order(int[] numbers, bool wrong) => Assert.Equal(wrong, StoryChecks.CheckPageOrder(numbers).Any());

    [Fact]
    public void An_empty_page_is_found() =>
        Assert.Equal((StoryChecks.MissingWords, 2), Warnings(Pages("Dishu smiled.", " ")).Select(f => (f.Name, f.Page!.Value)).Single());

    [Fact]
    public void A_name_one_letter_off_is_found_but_the_right_name_is_not()
    {
        var finding = Assert.Single(Warnings(Pages("Dishu's kite flew.", "\"Look!\" said Disha.")));
        Assert.Equal((StoryChecks.NameSpelling, 2), (finding.Name, finding.Page));
        Assert.Contains("\"Disha\" looks like a slip for \"Dishu\"", finding.Detail);
    }

    [Fact]
    public void A_planned_character_who_is_not_on_the_page_is_found()
    {
        var outline = Outline(new() { Characters = ["Dishu", "the villagers"], Link = "x" }, new() { Characters = ["Grandma Leela"] });
        var finding = Assert.Single(Warnings(Pages("Dishu ran.", "Ruva sat down."), outline));
        Assert.Equal((StoryChecks.PlannedCharacter, 2), (finding.Name, finding.Page));
        Assert.Empty(Warnings(Pages("Dishu ran.", "Leela sat down."), outline));
    }

    [Fact]
    public void A_place_change_must_be_shown_or_prepared()
    {
        StoryOutline Moves(string link) => Outline(new() { Place = "the village well", Link = link }, new() { Place = "the beach" });
        var finding = Assert.Single(Warnings(Pages("Dishu ran.", "Ruva sat down."), Moves("a noise")));
        Assert.Equal((StoryChecks.PlaceChange, 2), (finding.Name, finding.Page));
        Assert.Empty(Warnings(Pages("Dishu ran.", "Ruva sat down."), Moves("they set off for the beach")));
        Assert.Empty(Warnings(Pages("Dishu ran.", "Ruva sat on the beach."), Moves("a noise")));
        Assert.Contains(Warnings(Pages("டிஷு ஓடினான்.", "ருவா உட்கார்ந்தான்."), Moves("a noise"), language: "Tamil"), f => f.Name == StoryChecks.PlaceChange);
    }

    [Fact]
    public void A_missing_link_is_found_except_on_the_last_page() =>
        Assert.Equal((StoryChecks.PageLink, 1), Warnings(Pages("Dishu ran.", "Ruva sat."), Outline(new(), new())).Select(f => (f.Name, f.Page!.Value)).Single());

    [Fact]
    public void Pages_are_not_compared_with_an_outline_of_another_length() =>
        Assert.Empty(Warnings(Pages("Dishu ran.", "Ruva sat."), Outline(new OutlinePage { Characters = ["Leela"] })));

    [Fact]
    public void Sentence_length_follows_the_age_and_skips_translated_editions()
    {
        var pages = Pages("Dishu ran past the well and the shop and the old school with Ruva.");   // 14 words
        Assert.Equal(StoryChecks.LongSentences, Assert.Single(Warnings(pages, ages: "3-5")).Name);
        Assert.Empty(Warnings(pages, ages: "5-7"));
        Assert.Empty(Warnings(pages, ages: "3-5", edition: true));

        var tamil = Pages(string.Join(' ', Enumerable.Repeat("கிட்டு", 11)) + ".");
        Assert.Contains("11 words", Assert.Single(Warnings(tamil, ages: "3-5", language: "Tamil")).Detail);
    }

    [Fact]
    public void Reading_level_is_measured_in_english_and_says_when_it_is_not_checked()
    {
        var hard = Pages(string.Join(' ', Enumerable.Range(0, 12).Select(i => $"Extraordinary investigators number {i} immediately appreciated complicated geographical information.")));
        Assert.Contains(Warnings(hard, ages: "9-12"), f => f.Name == StoryChecks.ReadingLevel);

        StoryFinding Level(string language) => StoryChecks.Check(hard, null, Heroes, Profile("5-7"), language).Single(f => f.Name == StoryChecks.ReadingLevel);
        Assert.Equal("Not checked in Tamil", Level("Tamil").Detail);
        Assert.False(Level("Tamil").Warning);
    }

    [Fact]
    public void Collection_stories_are_checked_one_by_one()
    {
        var book = new Book { Type = BookType.StoryCollection, AgeRange = "5-7" };
        var version = new BookVersion
        {
            Pages =
            [
                new Page { Number = 1, StoryNumber = 1, Text = "They walked home together, laughing." },
                new Page { Number = 2, StoryNumber = 2, Text = "They walked home together, laughing." },
                new Page { Number = 3, StoryNumber = 2, Text = "" },
            ],
        };
        var finding = Assert.Single(StoryChecks.For(book, version, null), f => f.Warning);
        Assert.Equal((StoryChecks.MissingWords, 2), (finding.Name, finding.StoryNumber));
    }

    [Fact]
    public void A_comic_is_checked_by_its_printed_words_and_other_books_not_at_all()
    {
        ComicPageSpec Comic(string words) => new() { Panels = [new ComicPanel { Scene = "Dishu runs", Bubbles = [new ComicBubble { Speaker = "Dishu", Words = words }] }] };
        var version = new BookVersion { Pages = [.. new[] { "Where did my kite go?", "Where did my kite go?" }.Select((w, i) => new Page { Number = i + 1, Text = Comic(w).ToJson() })] };

        Assert.Equal(StoryChecks.RepeatedSentence, Assert.Single(StoryChecks.For(new Book { Type = BookType.Comic, AgeRange = "7-9" }, version, null), f => f.Warning).Name);
        Assert.All([BookType.Colouring, BookType.HowToDraw, BookType.Activity], type => Assert.Empty(StoryChecks.For(new Book { Type = type }, version, null)));
    }

    [Fact]
    public void Findings_join_the_quality_report_as_warnings_and_never_fail_it()
    {
        var report = QualityReport.Build([], [], [], [new StoryFinding(StoryChecks.RepeatedSentence, "x", 3), new StoryFinding(StoryChecks.ReadingLevel, "y", Warning: false)]);
        Assert.Equal([QualityLevel.Warning, QualityLevel.Pass], report.Items.Where(i => i.Area == "Story").Select(i => i.Level));
    }
}
