using BookStudio.Core.Books;
using BookStudio.Core.Characters;
using BookStudio.Core.Things;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Characters;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Imaging;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Stories;
using BookStudio.Infrastructure.Things;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Things;

public sealed class ThingLibraryTests
{
    private const int Year = 2026;
    private static readonly LibraryThings Library = ThingFile.Load();

    private static LibraryThing The(string name) => Library.All.Single(t => t.Name == name);

    [Fact]
    public void Everything_has_a_name_of_its_own_a_look_a_fact_and_safe_words()
    {
        var safety = new ContentSafety();
        Assert.True(Library.All.Count > 1200);
        Assert.Equal(Library.All.Count, Library.All.Select(t => t.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(Library.All.Count, Library.All.Select(t => t.Id).Distinct().Count());
        Assert.All(Library.All, t =>
        {
            Assert.Empty(safety.Check($"{t.Name} {t.Look} {t.Fact}"));
            Assert.InRange(t.Name.Length, 2, Page.MaxNameLength);
            Assert.InRange(t.Fact.Length, 10, Page.MaxFactLength);
            Assert.StartsWith("https://en.wikipedia.org/wiki/", t.Source, StringComparison.Ordinal);
        });
        Assert.InRange(string.Join(',', Library.All.Take(LibraryStars.MaxInDrawingBook).Select(t => t.Id)).Length, 1, LibraryStars.MaxIdsLength);
    }

    [Fact]
    public void What_the_law_keeps_out_of_commercial_books_is_not_in_the_library()
    {
        Assert.DoesNotContain(Library.All, t => t.Name == "Flag of India");
        Assert.Equal(193, Library.All.Count(t => t.IsCountry));
        Assert.All(Library.All.Where(t => t.IsPerson), t =>
        {
            Assert.DoesNotMatch("(?i)gandhi|nehru|shivaji", $"{t.Name} {string.Join(' ', t.OtherNames)} {t.Fact}");
            Assert.Null(ThingRules.WhyNot(BookType.Colouring, t, Year));
        });
    }

    [Fact]
    public void Search_finds_tamil_names_kinds_and_capitals()
    {
        Assert.Equal("Asian elephant", Library.Search(new ThingSearch("yaanai"))[0].Name);
        Assert.Equal("Lion", Library.Search(new ThingSearch("lion"))[0].Name);
        Assert.Contains(Library.Search(new ThingSearch("Paris")), t => t.Name == "France");
        Assert.All(Library.Search(new ThingSearch(Group: "Birds", Kind: "Birds of India")), t => Assert.Equal("Birds of India", t.Kind));
        Assert.Empty(Library.Search(new ThingSearch("zzzz")));
    }

    [Fact]
    public void Real_people_and_flags_are_only_where_they_belong()
    {
        var poet = The("Subramania Bharati");
        var flag = The("Flag of Japan");
        Assert.Equal("1882–1921", ThingRules.Years(poet));
        Assert.Equal("304–232 BC", ThingRules.Years(The("Ashoka")));
        Assert.Null(ThingRules.WhyNot(BookType.Colouring, poet, Year));
        Assert.NotNull(ThingRules.WhyNot(BookType.PictureStory, poet, Year));
        Assert.NotNull(ThingRules.WhyNot(BookType.Comic, poet, Year));
        Assert.NotNull(ThingRules.WhyNot(BookType.HowToDraw, poet, Year));
        Assert.NotNull(ThingRules.WhyNot(BookType.Colouring, poet with { Died = Year - 60 }, Year));
        Assert.Null(ThingRules.WhyNot(BookType.Colouring, poet with { Died = Year - 61 }, Year));
        Assert.NotNull(ThingRules.WhyNot(BookType.HowToDraw, flag, Year));
        Assert.NotNull(ThingRules.WhyNot(BookType.PictureStory, flag, Year));
        Assert.Null(ThingRules.WhyNot(BookType.PictureStory, The("Japan"), Year));
        Assert.False(ThingRules.OnCover(poet) || ThingRules.OnCover(flag));
        Assert.True(ThingRules.OnCover(The("Lotus")));
    }

    [Fact]
    public void Each_kind_of_book_has_room_for_so_many()
    {
        var animals = Library.All.Where(t => t.Group == "Animals").ToList();
        var flags = Library.All.Where(t => t.IsFlag).ToList();
        Assert.Null(ThingRules.Problem(BookType.Colouring, [.. animals.Take(30)], 0, Year));
        Assert.NotNull(ThingRules.Problem(BookType.Colouring, [.. animals.Take(30)], 1, Year));
        Assert.Null(ThingRules.Problem(BookType.PictureStory, [.. animals.Take(5)], 4, Year));
        Assert.NotNull(ThingRules.Problem(BookType.PictureStory, [.. animals.Take(6)], 0, Year));
        Assert.NotNull(ThingRules.Problem(BookType.Activity, [animals[0]], 0, Year));
        Assert.NotNull(ThingRules.Problem(BookType.Colouring, [.. flags.Take(9)], 0, Year));
        Assert.Null(ThingRules.Problem(BookType.Colouring, [.. flags.Take(10)], 0, Year));
        Assert.Null(ThingRules.Problem(BookType.Colouring, [flags[0], animals[0]], 0, Year));
    }

    [Fact]
    public void A_flag_has_one_page_and_the_others_share_the_rest()
    {
        Assert.Equal([0, 0, 0, 0, 1, 2, 2, 2, 2], LibraryStars.PageShares(3, 9, new HashSet<int> { 1 }));
        Assert.Equal([0, 1], LibraryStars.PageShares(2, 10, new HashSet<int> { 0, 1 }));
        Assert.Empty(LibraryStars.PageShares(0, 10));
    }

    [Fact]
    public void Every_flag_page_can_be_coloured()
    {
        Assert.All(Library.All.Where(t => t.IsFlag), t => Assert.Equal((1024, 1536), ColourPicture.Size(ThingFile.FlagPage(t.Flag!))));

        // One plain flag, one with black areas and one with many small ones: enough to see that outlines stay outlines.
        foreach (var code in new[] { "jp", "de", "us" })
        {
            var lines = LineArtProcessor.Clean(FlagPicture.Lines(FlagPicture.For(code, square: false)));
            Assert.InRange(lines.InkShare(), 0.02, 0.15);
            Assert.All(PageChecker.CheckImage(lines, "4-8"), c => Assert.True(c.Passed, $"{code}: {c.Name}: {c.Detail}"));
        }

        Assert.Equal((1024, 1024), ColourPicture.Size(FlagPicture.For("jp", square: true)));
    }
}

public sealed class ThingBookTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    private static readonly LibraryThings Library = ThingFile.Load();

    private static string[] Ids(params string[] names) => [.. names.Select(n => Library.All.Single(t => t.Name == n).Id)];

    private TestServices Services(RecordingModels models) =>
        new(database, new() { ["Spending:StoryBookLimitInr"] = "1000" }, s =>
        {
            s.AddScoped<BookStudio.Core.Ai.IImageModel>(_ => models);
            s.AddScoped<BookStudio.Core.Ai.IVisionModel>(_ => models);
            s.AddScoped<BookStudio.Core.Ai.ITextModel>(_ => models);
        });

    private static async Task<Book> MakeAsync(TestServices services, BookType type, string[] things, int pages = 10, string[]? characters = null)
    {
        Guid id;
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SeedAsync();
            id = (await services.Get<BookWorkflow>(scope).CreateIdeaAsync(new NewIdea(type, "Things to colour", "", "the world", "4-8", pages, null, null, Superheroes: true, LibraryCharacters: characters, LibraryThings: things), "owner")).Id;
            await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(id, null);
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(id, "owner", null);
        }

        using (var scope = services.Scope())
        {
            await services.Get<ColouringGenerator>(scope).GenerateAsync(id);
        }

        using var read = services.Scope();
        return await services.Db(read).Books.Include(b => b.Versions).ThenInclude(v => v.Pages).ThenInclude(p => p.Image).FirstAsync(b => b.Id == id);
    }

    [Theory]
    [InlineData(BookType.Colouring, "colouring.line-art", "colouring.vision-check")]
    [InlineData(BookType.ColourByExample, "example.picture", "example.vision-check")]
    public async Task A_colouring_book_mixes_an_animal_a_leader_and_a_real_flag(BookType type, string drawing, string check)
    {
        var models = new RecordingModels();
        await using var services = Services(models);
        var book = await MakeAsync(services, type, Ids("Asian elephant", "Flag of Japan", "Subramania Bharati"));

        Assert.Equal(BookStatus.DraftReady, book.Status);
        Assert.Equal(HeroPresence.CoverOnly, book.HeroPresence);
        Assert.False(book.Superheroes);
        var pages = book.CurrentVersion!.Pages.OrderBy(p => p.Number).ToList();
        Assert.Equal(5, pages.Count(p => p.Subject.Contains("Asian elephant")));
        Assert.Equal(4, pages.Count(p => p.Subject.Contains("Subramania Bharati")));
        Assert.Equal("Asian elephants have smaller ears than African elephants.", pages[0].Fact);
        // Nothing the AI adds about a real person is printed.
        Assert.Equal(1, pages.Count(p => p.Subject.Contains("Bharati") && p.Fact is not null));

        var flag = pages.Single(p => p.Subject == "Flag of Japan");
        Assert.Equal("The colours of this flag are white and red.", flag.Fact);
        Assert.Equal("app", flag.Image!.Model);
        Assert.True(flag.PictureChecked);
        Assert.False(flag.Flagged);
        Assert.DoesNotContain(models.Images, i => i.PromptKey == drawing && i.Prompt.Contains("Flag of Japan"));
        Assert.DoesNotContain(models.Checks, c => c.PromptKey == check && c.Question.Contains("Flag of Japan"));

        const string allowed = "Subramania Bharati (1882–1921) lived long ago and may be named and shown";
        Assert.Equal(4, models.Images.Count(i => i.PromptKey == drawing && i.Prompt.Contains(allowed)));
        Assert.Equal(4, models.Checks.Count(c => c.PromptKey == check && c.Question.Contains(allowed)));
        var elephant = models.Images.First(i => i.PromptKey == drawing && i.Prompt.Contains("Asian elephant"));
        Assert.Contains(HeroPresenceRules.NoPeopleLine, elephant.Prompt);
        Assert.DoesNotContain("come from old tales", elephant.Prompt);

        var cover = models.Images.Single(i => i.PromptKey == "colouring.cover-art").Prompt;
        Assert.Contains("no flag of any country", cover);
        Assert.Contains("Asian elephant", cover);
        Assert.DoesNotContain("Bharati", cover);
        Assert.Contains("no flag of any country", models.Checks.Single(c => c.PromptKey == "colouring.cover-check").Question);
    }

    [Fact]
    public async Task A_book_of_flags_has_one_page_for_each_and_needs_no_picture_from_the_AI()
    {
        var models = new RecordingModels();
        await using var services = Services(models);
        var flags = Library.All.Where(t => t.IsFlag).Take(11).ToList();
        var book = await MakeAsync(services, BookType.Colouring, [.. flags.Select(t => t.Id)], pages: 24);

        Assert.Equal(BookStatus.DraftReady, book.Status);
        Assert.Equal(flags.Select(t => t.Name), book.CurrentVersion!.Pages.OrderBy(p => p.Number).Select(p => p.Subject));
        Assert.All(book.CurrentVersion.Pages, p => Assert.False(p.Flagged));
        var only = Assert.Single(models.Images);
        Assert.Equal("colouring.cover-art", only.PromptKey);
        Assert.DoesNotContain("Flag of Albania", only.Prompt);
    }

    [Fact]
    public async Task A_character_and_a_flag_can_share_a_book()
    {
        await using var services = Services(new RecordingModels());
        var cinderella = ClassicCharacterFile.Load().All.Single(c => c.Name == "Cinderella").Id;
        var book = await MakeAsync(services, BookType.Colouring, Ids("Flag of Japan"), characters: [cinderella]);

        Assert.Equal(9, book.CurrentVersion!.Pages.Count(p => p.Subject.Contains("Cinderella")));
        Assert.Single(book.CurrentVersion.Pages, p => p.Subject == "Flag of Japan");
    }

    [Fact]
    public async Task A_how_to_draw_book_mixes_characters_and_things()
    {
        var models = new RecordingModels();
        await using var services = Services(models);
        var cinderella = ClassicCharacterFile.Load().All.Single(c => c.Name == "Cinderella").Id;
        var book = await MakeAsync(services, BookType.HowToDraw, Ids("Lotus"), characters: [cinderella]);

        Assert.Equal(BookStatus.DraftReady, book.Status);
        var pages = book.CurrentVersion!.Pages.OrderBy(p => p.Number).ToList();
        Assert.All(pages.Take(5), p => Assert.Contains("Cinderella", p.Subject));
        Assert.All(pages.Skip(5), p => Assert.Contains("Lotus", p.Subject));
        var plan = models.Texts.First(t => t.PromptKey == "colouring.page-list").Prompt;
        Assert.Contains("each page teaches ONE thing or character", plan);
        Assert.Contains("Pages 6 to 10: Lotus", plan);
        Assert.Contains("Cinderella come from old tales", plan);
        Assert.Contains("which show only what is named below", plan);
    }

    [Fact]
    public async Task A_story_gives_the_chosen_things_a_part_and_keeps_its_heroes()
    {
        var models = new RecordingModels();
        await using var services = Services(models);
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();
        var book = await services.Get<BookWorkflow>(scope).CreateIdeaAsync(new NewIdea(BookType.PictureStory, "A day at the pond", "", "nature", "4-8", 12, null, null, LibraryThings: Ids("Lotus", "Japan")), "owner");
        await services.Get<StoryGenerator>(scope).PrepareIdeaAsync(book.Id, null);

        Assert.Equal(HeroPresence.EveryPage, book.HeroPresence);
        foreach (var key in new[] { "story.plan", "story.write" })
        {
            var prompt = models.Texts.First(t => t.PromptKey == key).Prompt;
            Assert.Contains("The owner chose these real things for this story", prompt);
            Assert.Contains("The lotus is the national flower of India.", prompt);
        }

        Assert.DoesNotContain(book.CurrentVersion!.VisualBible!.OwnCast, c => c.Name == "Lotus");
    }

    [Fact]
    public async Task Things_that_are_not_allowed_never_get_into_a_book()
    {
        await using var services = Services(new RecordingModels());
        using var scope = services.Scope();
        var workflow = services.Get<BookWorkflow>(scope);
        Task Try(BookType type, params string[] ids) => Assert.ThrowsAsync<InvalidOperationException>(() => workflow.CreateIdeaAsync(new NewIdea(type, "An idea", "", "", "4-8", 12, null, null, LibraryThings: ids), "owner"));

        await Try(BookType.PictureStory, Ids("Bhagat Singh"));
        await Try(BookType.Comic, Ids("Flag of Japan"));
        await Try(BookType.HowToDraw, Ids("Japan"));
        await Try(BookType.Activity, Ids("Lotus"));
        await Try(BookType.Colouring, "ITEM-9999");
    }
}
