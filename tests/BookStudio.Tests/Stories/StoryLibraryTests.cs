using BookStudio.Core.Books;
using BookStudio.Core.Characters;
using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Characters;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Stories;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Stories;

public sealed class StoryLibraryTests
{
    private static readonly ContentSafety Safety = new();
    private static readonly ClassicStories Library = ClassicStoryFile.Load();
    private static readonly ClassicCharacters Characters = ClassicCharacterFile.Load();

    private static ClassicStory Story(string name) => Library.All.Single(s => s.Name == name);

    [Fact]
    public void The_library_has_every_story_with_every_field()
    {
        Assert.Equal(1446, Library.All.Count);
        Assert.Equal(Library.All.Count, Library.All.Select(s => s.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal([478, 928, 40], StoryLibrary.Parts.Select(p => Library.All.Count(s => s.Part == p.Value)));
        Assert.Equal(1365, Library.All.Count(s => s.Ready));
        Assert.Equal(413, Library.All.Count(s => s.Big));
        Assert.All(Library.All, s =>
        {
            Assert.All([s.Id, s.Name, s.Group, s.Origin, s.Source, s.Rights, s.Who, s.Story, s.Lesson, s.Checked], text => Assert.False(string.IsNullOrWhiteSpace(text), s.Name));
            Assert.Contains(s.Age, StoryLibrary.Ages);
            Assert.Contains(s.Kind, StoryLibrary.Kinds);
            Assert.Equal(s.Ready, s.Rights.StartsWith("Free: ", StringComparison.Ordinal));
            Assert.Null(HistoryRules.NeverUsed($"{s.Name} {s.Who} {s.Story}", new HistoryOptions()));
        });
    }

    [Fact]
    public void Only_characters_that_are_ready_to_use_keep_their_names() =>
        Assert.All(Library.All.SelectMany(s => s.Characters), id => Assert.True(Characters.Find(id)!.ReadyToUse, id));

    [Fact]
    public void A_story_is_found_again_by_its_line_in_a_collection() =>
        Assert.All(Library.All, s =>
        {
            var line = StoryLibrary.Concept(s);
            Assert.InRange(line.Length, 1, StoryPart.MaxConceptLength);
            Assert.Same(s, StoryLibrary.In(line, Library.All));
            Assert.InRange(StoryLibrary.Idea([s]).Length, 1, 1000);
            Assert.Null(StoryLibrary.In("Ruva's first Diwali lamp", [s]));
        });

    [Theory]
    [InlineData("panchatantra", "The lion and the clever rabbit")]
    [InlineData("hanuman", "Hanuman's great leap to Lanka")]
    [InlineData("lakshmibai", "Rani Lakshmibai of Jhansi")]
    public void Searching_finds_names_people_and_groups(string text, string expected) =>
        Assert.Contains(expected, Library.Search(new StorySearch(text)).Select(s => s.Name));

    [Fact]
    public void The_filters_narrow_the_search()
    {
        Assert.Equal(Library.All.Count, Library.Search(new StorySearch()).Count);
        Assert.All(Library.Search(new StorySearch(Size: "small", Part: "Indian", Age: "3-5", Kind: "comic", ReadyOnly: true)), s =>
            Assert.True(!s.Big && s.Part == "Indian" && s.Age == "3-5" && s.Kind == "comic" && s.Ready));
        Assert.Equal(413, Library.Search(new StorySearch(Size: "big")).Count);
        Assert.Empty(Library.Search(new StorySearch("no such story")));
    }

    [Fact]
    public void A_true_story_can_only_be_in_a_history_collection()
    {
        var real = Library.All.Where(s => s.True).Take(3).ToList();
        var tale = Story("Cinderella");

        Assert.All(Enum.GetValues<BookType>(), t => Assert.NotNull(StoryLibrary.Problem(t, "Bedtime", real[..1])));
        Assert.Null(StoryLibrary.Problem(BookType.StoryCollection, "History", real));
        Assert.NotNull(StoryLibrary.Problem(BookType.StoryCollection, "History", [tale]));
        Assert.NotNull(StoryLibrary.Problem(BookType.StoryCollection, "History", [.. real, tale]));
        Assert.Equal(BookType.StoryCollection, StoryLibrary.StartType(real[..1]));
        Assert.False(StoryLibrary.GoesWith(real[0], [Story("The thirsty crow")]));
    }

    [Fact]
    public void One_story_fills_a_book_and_several_need_a_collection()
    {
        ClassicStory[] two = [Story("The thirsty crow"), Story("The fox and the grapes")];

        Assert.All([BookType.PictureStory, BookType.Comic, BookType.Colouring, BookType.ColourByExample, BookType.StoryCollection], t => Assert.Null(StoryLibrary.Problem(t, "Custom", two[..1])));
        Assert.All([BookType.HowToDraw, BookType.Activity], t => Assert.NotNull(StoryLibrary.Problem(t, null, two[..1])));
        Assert.NotNull(StoryLibrary.Problem(BookType.PictureStory, null, two));
        Assert.Null(StoryLibrary.Problem(BookType.StoryCollection, "Custom", two));
        Assert.NotNull(StoryLibrary.Problem(BookType.StoryCollection, "Custom", [.. Library.All.Where(s => s.Ready && !s.True).Take(16)]));
        Assert.Equal(BookType.StoryCollection, StoryLibrary.StartType(two));
        Assert.False(StoryLibrary.GoesWith(Story("Cinderella"), []));
        Assert.True(StoryLibrary.GoesWith(two[1], two[..1]));
        Assert.InRange(string.Join(',', Library.All.Take(StoryPartRules.MaxStories).Select(s => s.Id)).Length, 1, StoryLibrary.MaxIdsLength);
    }

    [Fact]
    public void Every_old_story_that_is_free_can_be_a_story_book_or_a_colouring_book()
    {
        Assert.All(Library.All.Where(s => s is { Ready: true, True: false }), s =>
        {
            Assert.Equal(BookType.PictureStory, StoryLibrary.StartType([s], StoryLibrary.AsStory));
            Assert.Equal(BookType.Comic, StoryLibrary.StartType([s], StoryLibrary.AsComic));
            Assert.Equal(BookType.Colouring, StoryLibrary.StartType([s], StoryLibrary.AsColouring));
            Assert.All([BookType.PictureStory, BookType.Comic, BookType.Colouring], t => Assert.Null(StoryLibrary.Problem(t, null, [s])));
            Assert.Null(LibraryStars.Problem(BookType.Colouring, StoryLibrary.Stars(s, Characters, Safety), Safety));
        });

        Assert.Equal(BookType.Comic, StoryLibrary.StartType([new ClassicStory { Kind = "comic" }], "something else"));
        Assert.Equal(BookType.StoryCollection, StoryLibrary.StartType([Library.All.First(s => s.True)], StoryLibrary.AsColouring));
        Assert.Equal(BookType.StoryCollection, StoryLibrary.StartType([Story("The thirsty crow"), Story("The fox and the grapes")], StoryLibrary.AsStory));
    }

    [Fact]
    public void A_story_without_a_source_can_not_become_a_book()
    {
        var squirrel = Story("The little squirrel who helped Rama");

        Assert.NotNull(StoryLibrary.WhyNot(squirrel));
        Assert.Contains("can't be made into a book yet", StoryLibrary.Problem(BookType.PictureStory, null, [squirrel]));
        Assert.False(StoryLibrary.GoesWith(squirrel, []));
    }

    [Fact]
    public void The_book_starts_at_the_age_of_its_oldest_story()
    {
        Assert.Equal("9-12", StoryLibrary.AgeRange([.. new[] { "3-5", "9-12", "6-8" }.Select(a => new ClassicStory { Age = a })]));
        Assert.Equal(GrownUps.AgeRange, StoryLibrary.AgeRange([new ClassicStory { Age = "adults" }]));
    }

    [Fact]
    public void At_most_four_safe_characters_star_in_a_story() =>
        Assert.All(Library.All, s => Assert.Null(LibraryStars.Problem(BookType.PictureStory, StoryLibrary.Stars(s, Characters, Safety), Safety)));
}

public sealed class StoryLibraryBookTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    private static readonly ClassicStories Library = ClassicStoryFile.Load();
    private static readonly ClassicCharacters Characters = ClassicCharacterFile.Load();

    private static ClassicStory Story(string name) => Library.All.Single(s => s.Name == name);

    private TestServices Services(RecordingModels models) =>
        new(database, new() { ["Spending:StoryBookLimitInr"] = "1000" }, s =>
        {
            s.AddScoped<BookStudio.Core.Ai.IImageModel>(_ => models);
            s.AddScoped<BookStudio.Core.Ai.IVisionModel>(_ => models);
            s.AddScoped<BookStudio.Core.Ai.ITextModel>(_ => models);
        });

    /// <summary>What New book sends for these stories.</summary>
    private static async Task<Book> CreateAsync(TestServices services, BookType type, string? kind, params ClassicStory[] stories)
    {
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();
        var stars = LibraryStars.CanBe(type) ? StoryLibrary.Stars(stories[0], Characters, new ContentSafety()).Select(c => c.Id).ToList() : [];
        return await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
            new NewIdea(type, StoryLibrary.Idea(stories), "", StoryLibrary.Theme(stories), StoryLibrary.AgeRange(stories), type == BookType.StoryCollection ? stories.Length : 12, null, null,
                Superheroes: true, KiteSquad: true, StoryKind: kind, StoryConcepts: string.Join('\n', stories.Select(StoryLibrary.Concept)), LibraryCharacters: stars, LibraryStories: [.. stories.Select(s => s.Id)]), "owner");
    }

    [Theory]
    [InlineData(BookType.PictureStory, "story.write")]
    [InlineData(BookType.Comic, "comic.script")]
    public async Task The_writer_gets_the_story_its_names_and_the_care_note(BookType type, string writer)
    {
        var models = new RecordingModels();
        await using var services = Services(models);
        var story = Story("The golden deer");
        var book = await CreateAsync(services, type, null, story);
        Assert.Equal(story.Id, book.LibraryStoryIds);
        Assert.False(book.Superheroes);
        Assert.False(book.KiteSquad);
        Assert.Equal(BookStatus.Idea, book.Status);

        using var scope = services.Scope();
        await services.Get<StoryGenerator>(scope).PrepareIdeaAsync(book.Id, null);

        Assert.All(new[] { "story.plan", writer }, key =>
        {
            var prompt = models.Texts.First(t => t.PromptKey == key).Prompt;
            Assert.Contains(story.Story, prompt);
            Assert.Contains(story.Care, prompt);
            Assert.Contains("completely new way", prompt);
            Assert.Contains("Sita and Rama and Lakshmana and Maricha may keep the old name", prompt);
        });
        Assert.Contains(models.Texts, t => t.PromptKey == "check.text-safety" && t.Prompt.Contains("Sita and Rama and Lakshmana and Maricha come from old tales"));
    }

    [Theory]
    [InlineData(BookType.Colouring)]
    [InlineData(BookType.ColourByExample)]
    public async Task A_colouring_book_takes_its_pages_from_the_story(BookType type)
    {
        var models = new RecordingModels();
        await using var services = Services(models);
        // One with characters of the library, and one about animals without a name.
        foreach (var name in new[] { "The fox and the grapes", "The lion and the clever rabbit" })
        {
            var book = await CreateAsync(services, type, null, Story(name));
            using var scope = services.Scope();
            await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(book.Id, null);

            Assert.Contains($"The pictures come from one old tale that is free to use: \"{name}\"", models.Texts.Last(t => t.PromptKey == "colouring.page-list").Prompt);
        }
    }

    [Theory]
    [InlineData(BookType.Colouring)]
    [InlineData(BookType.ColourByExample)]
    public async Task A_colouring_book_about_one_god_takes_its_pages_from_all_its_stories(BookType type)
    {
        var models = new RecordingModels();
        await using var services = Services(models);
        var krishna = Characters.All.Single(c => c.Name == "Krishna");
        var own = new Gods(Characters, Library).ForColouring(krishna);
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();
        var book = await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
            new NewIdea(type, LibraryStars.StoriesIdea([krishna], own), "", "Krishna", "4-8", 12, null, null, LibraryCharacters: [krishna.Id], LibraryStories: [.. own.Select(s => s.Id)]), "owner");
        Assert.Equal(string.Join(',', own.Select(s => s.Id)), book.LibraryStoryIds);

        await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(book.Id, null);

        var prompt = models.Texts.Last(t => t.PromptKey == "colouring.page-list").Prompt;
        Assert.All(own, s => Assert.Contains(s.Story, prompt));
        Assert.Contains("Take a scene from every story", prompt);
        Assert.Contains("Krishna may keep the old name", prompt);
        // Every page is the god's own.
        var pages = (await services.Db(scope).Books.Include(b => b.Versions).ThenInclude(v => v.Pages).FirstAsync(b => b.Id == book.Id)).CurrentVersion!.Pages;
        Assert.NotEmpty(pages);
    }

    [Fact]
    public async Task Each_story_of_a_collection_gets_its_own_tale()
    {
        var models = new RecordingModels();
        await using var services = Services(models);
        ClassicStory[] three = [Story("The lion and the clever rabbit"), Story("Krishna and Sudama"), Story("The crane and the crab")];
        var id = (await CreateAsync(services, BookType.StoryCollection, "Custom", three)).Id;
        using (var scope = services.Scope())
        {
            await services.Get<CollectionGenerator>(scope).PrepareIdeaAsync(id, null);
        }

        // The plan may name the characters of these stories, and keeps the owner's lines.
        Assert.Contains("Krishna and Sudama", models.Texts.Single(t => t.PromptKey == "collection.plan").Prompt);
        Assert.Contains("come from old tales that are free to use", models.Texts.Single(t => t.PromptKey == "collection.plan").Prompt);
        using var read = services.Scope();
        var book = await services.Db(read).Books.Include(b => b.Versions).ThenInclude(v => v.StoryParts).FirstAsync(b => b.Id == id);
        var version = book.CurrentVersion!;
        Assert.Equal(three.Select(StoryLibrary.Concept), version.StoryParts.OrderBy(p => p.Number).Select(p => p.Concept));

        var guide = services.Get<HistoryGuide>(read);
        for (var number = 1; number <= 3; number++)
        {
            var text = await guide.WriterTextAsync(book, version, number, default);
            Assert.All(three, s => Assert.Equal(s == three[number - 1], text.Contains($"\"{s.Name}\"")));
        }

        var second = await guide.WriterTextAsync(book, version, 2, default);
        Assert.Contains("How they look: Krishna", second);
        Assert.Contains("Krishna and Sudama and Rukmini may keep the old name", second);
        // Another idea typed by the owner in its place is an ordinary story.
        version.StoryParts.First(p => p.Number == 2).Concept = "Ruva finds a kite";
        Assert.Equal("", await guide.WriterTextAsync(book, version, 2, default));
    }

    [Fact]
    public async Task A_true_story_becomes_a_history_book_with_its_care_note()
    {
        var models = new RecordingModels();
        await using var services = Services(models);
        ClassicStory[] three = [Story("Rani Lakshmibai of Jhansi"), Story("Bharati and the sparrows"), Story("The Wright brothers learn to fly")];
        var id = (await CreateAsync(services, BookType.StoryCollection, "History", three)).Id;
        using var scope = services.Scope();
        await services.Get<CollectionGenerator>(scope).PrepareIdeaAsync(id, null);
        var book = await services.Db(scope).Books.Include(b => b.Versions).ThenInclude(v => v.StoryParts).FirstAsync(b => b.Id == id);
        Assert.True(HistoryRules.IsHistory(book));

        var guide = services.Get<HistoryGuide>(scope);
        Assert.Contains(three[0].Care, await guide.WriterTextAsync(book, book.CurrentVersion!, 1, default));
        Assert.DoesNotContain("Be careful in this true story", await guide.WriterTextAsync(book, book.CurrentVersion!, 3, default));
        // The names still wait for the owner at Gate 1.
        await Assert.ThrowsAsync<InvalidOperationException>(() => services.Get<BookWorkflow>(scope).ApproveIdeaAsync(id, "owner", null));
    }

    [Fact]
    public async Task Stories_that_are_not_allowed_never_get_into_a_book()
    {
        await using var services = Services(new RecordingModels());

        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateAsync(services, BookType.PictureStory, null, Library.All.First(s => !s.Ready)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateAsync(services, BookType.Comic, null, Library.All.First(s => s.True)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateAsync(services, BookType.StoryCollection, "Custom", Library.All.First(s => s.True)));
    }

    [Fact]
    public async Task A_collection_keeps_only_the_stories_its_lines_name()
    {
        await using var services = Services(new RecordingModels());
        ClassicStory[] two = [Story("The thirsty crow"), Story("The fox and the grapes")];
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();
        var book = await services.Get<BookWorkflow>(scope).CreateIdeaAsync(new NewIdea(BookType.StoryCollection, "Old stories", "", "", "3-5", 3, null, null,
            StoryKind: "Custom", StoryConcepts: StoryLibrary.Concept(two[1]) + "\nRuva finds a kite", LibraryStories: [.. two.Select(s => s.Id)]), "owner");

        Assert.Equal(two[1].Id, book.LibraryStoryIds);
    }
}
