using BookStudio.Core.Books;
using BookStudio.Core.Characters;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Characters;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Stories;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Characters;

public sealed class LibraryStarsTests
{
    private static readonly ContentSafety Safety = new();

    [Fact]
    public void Only_stories_comics_colouring_and_how_to_draw_books_can_have_library_characters() =>
        Assert.All(Enum.GetValues<BookType>(), t => Assert.Equal(t is BookType.PictureStory or BookType.Comic or BookType.HowToDraw or BookType.Colouring or BookType.ColourByExample, LibraryStars.CanBe(t)));

    [Theory]
    [InlineData(1, 12, new[] { 12 })]
    [InlineData(3, 10, new[] { 4, 3, 3 })]
    [InlineData(12, 12, new[] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 })]
    [InlineData(3, 1, new[] { 1, 1, 1 })]
    public void Every_character_of_a_drawing_book_gets_a_fair_share_of_the_pages(int characters, int pages, int[] expected) =>
        Assert.Equal(expected, LibraryStars.PageShares(characters, pages).GroupBy(i => i).OrderBy(g => g.Key).Select(g => g.Count()));

    [Fact]
    public void Puss_in_Boots_reaches_the_drawing_model_with_his_own_look()
    {
        var puss = LibraryStars.Cast([ClassicCharacterFile.Load().All.Single(c => c.Name == "Puss in Boots")], Safety)[0].Describe();

        Assert.Contains("smoke-grey cat with a white chest", puss);
        Assert.Contains("his head bare", puss);
        Assert.Contains("sky-blue waistcoat", puss);
    }

    [Fact]
    public void A_page_shows_the_character_whose_whole_name_it_has()
    {
        BibleCharacter[] cast = [new() { Name = "Crow" }, new() { Name = "Crow King" }, new() { Name = "The Fox of the Grapes" }];

        Assert.Equal(["Crow King"], LibraryStars.On(cast, "Crow King waving a wing").Select(c => c.Name));
        Assert.Equal(["Crow"], LibraryStars.On(cast, "a crow asleep").Select(c => c.Name));
        Assert.Empty(LibraryStars.On(cast, "a fox with grapes"));
    }

    [Fact]
    public void A_drawing_book_can_have_many_characters_also_sacred_ones()
    {
        var some = Enumerable.Range(1, 31).Select(i => new ClassicCharacter { Id = $"CHAR-{i:0000}", Name = $"Hero {i}", ReadyToUse = true }).ToList();

        Assert.Null(LibraryStars.Problem(BookType.HowToDraw, [.. some.Take(30)], Safety));
        Assert.NotNull(LibraryStars.Problem(BookType.HowToDraw, some, Safety));
        Assert.NotNull(LibraryStars.Problem(BookType.PictureStory, [.. some.Take(5)], Safety));
        Assert.InRange(string.Join(',', some.Take(30).Select(c => c.Id)).Length, 1, LibraryStars.MaxIdsLength);
        Assert.Null(LibraryStars.Problem(BookType.HowToDraw, [some[0], new ClassicCharacter { Name = "Ganesha", ReadyToUse = true, Sacred = true }], Safety));
        Assert.Null(LibraryStars.Problem(BookType.Colouring, [new ClassicCharacter { Name = "Ganesha", ReadyToUse = true, Sacred = true }], Safety));
        Assert.Null(LibraryStars.Problem(BookType.PictureStory, [new ClassicCharacter { Name = "Ganesha", ReadyToUse = true, Sacred = true }], Safety));
    }

    [Theory]
    [InlineData("Colour Hanuman from \"Ramayana\", in a new scene on every page", "Hanuman")]
    [InlineData("a hanuman book for my son", "Hanuman")]
    [InlineData("Krishna and Hanuman playing", "Hanuman, Krishna")]
    [InlineData("a set of toys and an echo in the hills", "")]
    [InlineData("a fox and a crow in the forest", "")]
    public void The_characters_an_idea_names_are_found(string idea, string names)
    {
        var library = ClassicCharacterFile.Load();

        Assert.Equal(names, string.Join(", ", LibraryStars.NamedIn(idea, BookType.ColourByExample, library, Safety).Select(c => c.Name).Order(StringComparer.Ordinal)));
        Assert.Equal(names, string.Join(", ", LibraryStars.NamedIn(idea, BookType.HowToDraw, library, Safety).Select(c => c.Name).Order(StringComparer.Ordinal)));
        // A story is written from its idea in another way.
        Assert.Empty(LibraryStars.NamedIn(idea, BookType.PictureStory, library, Safety));
    }

    [Fact]
    public void The_app_gives_every_character_its_page_whatever_the_AI_answers()
    {
        BibleCharacter[] cast = [new() { Name = "Tortoise" }, new() { Name = "Hare" }, new() { Name = "Crow" }];
        ColouringGenerator.PlannedPage Planned(string subject) => new(subject, "A name", "A fact");

        // Out of order, one page about nobody, and none for the crow.
        var pages = ColouringGenerator.PagesOf(cast, [Planned("Hare running"), Planned("a sleepy animal"), Planned("Tortoise waving")], 3);

        Assert.Equal(["Tortoise waving", "Hare running", "Crow"], pages.Select(p => p.Subject));
        Assert.Equal("Tortoise: standing still", ColouringGenerator.PagesOf(cast[..1], [Planned("standing still")], 1)[0].Subject);
    }

    [Theory]
    [InlineData("The Tortoise of the Great Race", "The Tortoise and the Hare", "Talking animal", "Tortoise")]
    [InlineData("Karen of the Red Shoes", "The Red Shoes", "Human", "Karen")]
    [InlineData("Joan of the Hill", "Another tale", "Human", "Joan of the Hill")]
    [InlineData("The Frog Prince", "The Frog Prince", "Human", "Frog Prince")]
    public void A_story_calls_a_character_by_its_short_name(string name, string story, string kind, string expected) =>
        Assert.Equal(expected, LibraryStars.StoryName(new ClassicCharacter { Name = name, Story = story, Kind = kind }));

    [Fact]
    public void Two_characters_with_the_same_short_name_keep_their_whole_names()
    {
        ClassicCharacter Fox(string name) => new() { Name = name, Kind = "Talking animal", Look = "a red fox" };

        Assert.Equal(["The Fox of the Grapes", "The Fox of the Crow"], LibraryStars.Cast([Fox("The Fox of the Grapes"), Fox("The Fox of the Crow")], Safety).Select(c => c.Name));
    }

    [Fact]
    public void Weapons_and_unsuitable_words_are_left_out_of_the_look()
    {
        var cast = Assert.Single(LibraryStars.Cast([new ClassicCharacter { Name = "Hero", Look = "A tall man", Clothing = "a blue cloak, a skull ring", Accessories = ["a sword", "a brass lamp", "a bow"] }], Safety));

        Assert.Equal("a blue cloak", cast.Clothes);
        Assert.Equal("a brass lamp", cast.Always);
    }

    [Fact]
    public void Searching_for_a_group_of_tales_finds_its_characters() =>
        Assert.True(ClassicCharacterFile.Load().Search(new CharacterSearch("aesop")).Count > 40);

    [Fact]
    public void Every_character_that_can_star_has_a_safe_name_and_look()
    {
        var library = ClassicCharacterFile.Load();
        var ready = library.All.Where(c => LibraryStars.WhyNot(c, Safety) is null).ToList();

        Assert.True(ready.Count > 1000);
        Assert.All(ready, c =>
        {
            var look = Assert.Single(LibraryStars.Cast([c], Safety));
            Assert.Empty(Safety.Check(look.Describe()));
            Assert.False(string.IsNullOrWhiteSpace(look.Look), c.Name);
            Assert.InRange(LibraryStars.Idea(c).Length, 1, 1000);
        });
    }

    [Fact]
    public void A_character_that_is_not_cleared_or_has_a_blocked_name_can_not_star()
    {
        Assert.Equal("needs legal advice first", LibraryStars.WhyNot(new ClassicCharacter { Name = "Peter", Eligibility = "No: needs legal advice first" }, Safety));
        Assert.NotNull(LibraryStars.WhyNot(new ClassicCharacter { Name = "The Sea Witch", ReadyToUse = true }, Safety));
    }
}

public sealed class LibraryBookTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    private TestServices Services(RecordingModels models) =>
        new(database, new() { ["Spending:StoryBookLimitInr"] = "1000" }, s =>
        {
            s.AddScoped<BookStudio.Core.Ai.IImageModel>(_ => models);
            s.AddScoped<BookStudio.Core.Ai.IVisionModel>(_ => models);
            s.AddScoped<BookStudio.Core.Ai.ITextModel>(_ => models);
        });

    private static readonly ClassicCharacters Library = ClassicCharacterFile.Load();

    private static string Id(string name) => Library.All.Single(c => c.Name == name).Id;

    private static async Task<Book> CreateAsync(TestServices services, BookType type, HeroPresence? heroes, params string[] ids)
    {
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();
        return await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
            new NewIdea(type, "A clever plan at the market", "", "wit", "4-8", 12, null, null, HeroPresence: heroes, Superheroes: true, KiteSquad: true, LibraryCharacters: ids), "owner");
    }

    [Theory]
    [InlineData(BookType.PictureStory, null, "story.write", "story.vision-check")]
    [InlineData(BookType.Comic, HeroPresence.None, "comic.script", "comic.vision-check")]
    [InlineData(BookType.Comic, HeroPresence.EveryPage, "comic.script", "comic.vision-check")]
    public async Task The_chosen_characters_reach_the_writer_the_look_and_every_check(BookType type, HeroPresence? heroes, string writer, string check)
    {
        var models = new RecordingModels();
        await using var services = Services(models);
        var id = (await CreateAsync(services, type, heroes, Id("Cinderella"), Id("Puss in Boots"))).Id;
        using (var scope = services.Scope())
        {
            await services.Get<StoryGenerator>(scope).PrepareIdeaAsync(id, null);
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(id, "owner", null);
            await services.Get<StoryGenerator>(scope).GenerateAsync(id);
            await services.Get<BookWorkflow>(scope).ApproveStoryChartAsync(id, "owner");
        }

        using (var scope = services.Scope())
        {
            await services.Get<StoryGenerator>(scope).GenerateAsync(id);
        }

        using var read = services.Scope();
        var book = await services.Db(read).Books.Include(b => b.Versions).ThenInclude(v => v.Pages).FirstAsync(b => b.Id == id);
        Assert.False(book.Superheroes);
        Assert.False(book.KiteSquad);
        Assert.Equal(BookStatus.DraftReady, book.Status);

        var own = book.CurrentVersion!.VisualBible!.OwnCast;
        Assert.Equal(["Cinderella", "Puss in Boots"], own.Take(2).Select(c => c.Name));
        foreach (var key in new[] { "story.plan", writer })
        {
            var request = models.Texts.First(t => t.PromptKey == key);
            Assert.Contains("This book stars characters of old tales", request.Prompt);
            Assert.Contains(Library.Find(Id("Puss in Boots"))!.Summary.TrimEnd('.'), request.Prompt);
        }

        const string allowed = "Cinderella and Puss in Boots come from old tales";
        Assert.All(models.Texts.Where(t => t.PromptKey == "check.text-safety"), t => Assert.Contains(allowed, t.Prompt));

        // Ganesha's parents and brother belong to his tale: recognising them is no safety problem, but an owned character still is.
        Assert.All(models.Texts.Where(t => t.PromptKey == "check.text-safety"), t => Assert.Contains("such as a god's or hero's father, mother, brother", t.Prompt));
        Assert.All(models.Texts.Where(t => t.PromptKey == "check.text-safety"), t => Assert.Contains("above all none that somebody owns", t.Prompt));
        Assert.All(models.Checks.Where(c => c.PromptKey == check || c.PromptKey == "colouring.cover-check"), c => Assert.Contains(allowed, c.Question));
        Assert.Contains(models.Checks, c => c.PromptKey == check);
        Assert.All(models.Images, i => Assert.Contains(allowed, i.Prompt));
    }

    [Theory]
    [InlineData(BookType.HowToDraw, "3-5", "howtodraw.steps", "howtodraw.vision-check")]
    [InlineData(BookType.HowToDraw, "9-12", "howtodraw.steps", "howtodraw.vision-check")]
    [InlineData(BookType.Colouring, "4-8", "colouring.line-art", "colouring.vision-check")]
    [InlineData(BookType.ColourByExample, "3-6", "example.picture", "example.vision-check")]
    public async Task A_drawing_book_shows_each_chosen_character_on_its_own_pages(BookType type, string ages, string drawing, string check)
    {
        var models = new RecordingModels();
        await using var services = Services(models);
        string[] names = ["Cinderella", "Puss in Boots"];
        Guid id;
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SeedAsync();
            id = (await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
                new NewIdea(type, "Learn to draw", "", "old tales", ages, 10, null, null, LibraryCharacters: [.. names.Select(Id)]), "owner")).Id;
            await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(id, null);
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(id, "owner", null);
        }

        using (var scope = services.Scope())
        {
            await services.Get<ColouringGenerator>(scope).GenerateAsync(id);
        }

        using var read = services.Scope();
        var book = await services.Db(read).Books.Include(b => b.Versions).ThenInclude(v => v.Pages).FirstAsync(b => b.Id == id);
        Assert.Equal(BookStatus.DraftReady, book.Status);
        var pages = book.CurrentVersion!.Pages.OrderBy(p => p.Number).ToList();
        Assert.All(pages.Take(5), p => Assert.Contains(names[0], p.Subject));
        Assert.All(pages.Skip(5), p => Assert.Contains(names[1], p.Subject));

        var plan = models.Texts.First(t => t.PromptKey == "colouring.page-list").Prompt;
        Assert.Contains("Pages 1 to 5: Cinderella:", plan);
        Assert.Equal(type == BookType.HowToDraw, plan.Contains($"in {HowToDraw.Steps(ages)} easy steps"));
        Assert.DoesNotContain("other people", plan);
        Assert.DoesNotContain("invent a new character", plan);
        Assert.Equal(HeroPresence.CoverOnly, book.HeroPresence);

        var look = LibraryStars.Cast([Library.Find(Id(names[0]))!], new ContentSafety())[0].Describe();
        var drawings = models.Images.Where(i => i.PromptKey == drawing).ToList();
        Assert.Equal(5, drawings.Count(i => i.Prompt.Contains(look.TrimEnd('.')) && i.Prompt.Contains("Cinderella come from old tales") && !i.Prompt.Contains(names[1])));
        var checks = models.Checks.Where(c => c.PromptKey == check).ToList();
        Assert.Equal(5, checks.Count(c => c.Question.Contains(look) && c.Question.Contains("Cinderella come from old tales")));
        Assert.All(drawings, i => Assert.DoesNotContain(ColourExample.OwnCharacterLine, i.Prompt));
        Assert.All(checks, c => Assert.DoesNotContain(HeroPresenceRules.NoPeopleRule, c.Question));
        Assert.Contains(look, models.Images.Single(i => i.PromptKey == "colouring.cover-art").Prompt);
    }

    [Theory]
    [InlineData("4-8")]
    [InlineData(GrownUps.AgeRange)]
    public async Task A_how_to_draw_book_shows_a_god_whole_in_every_step_and_as_a_child_to_children(string ages)
    {
        var models = new RecordingModels();
        await using var services = Services(models);
        var god = Library.All.Single(c => c.Name == "Murugan");
        var idea = new NewIdea(BookType.HowToDraw, "Learn to draw", "", "old tales", ages, 10, null, null, LibraryCharacters: [god.Id, Id("Cinderella")]);
        Guid id;
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SeedAsync();
            id = (await services.Get<BookWorkflow>(scope).CreateIdeaAsync(idea, "owner")).Id;
            await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(id, null);
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(id, "owner", null);
        }

        using (var scope = services.Scope())
        {
            await services.Get<ColouringGenerator>(scope).GenerateAsync(id);
        }

        var plan = models.Texts.First(t => t.PromptKey == "colouring.page-list").Prompt;
        Assert.Contains("Murugan are gods or sacred figures", plan);
        Assert.Equal(GrownUps.Are(ages), plan.Contains("ADULTS who want to learn to draw"));
        Assert.DoesNotContain("ornate architecture", plan);

        var sheets = models.Images.Where(i => i.PromptKey == "howtodraw.steps").ToList();
        Assert.Equal(5, sheets.Count(i => i.Prompt.Contains("Murugan is a god or sacred figure")));
        Assert.Equal(5, sheets.Count(i => !i.Prompt.Contains("is a god or sacred figure")));
        // A step sheet is on plain white, so the patterned style of a colouring book and its check are not for it.
        Assert.All(sheets, i => Assert.DoesNotContain("decorated background", i.Prompt));
        Assert.All(sheets, i => Assert.Equal(GrownUps.Are(ages), i.Prompt.Contains("drawing lesson is for ADULTS")));
        // Little Murugan for children, on his pages, the cover and in the checks.
        const string child = "Murugan are drawn as sweet, child-like versions";
        var children = GrownUps.Are(ages) ? 0 : 1;
        Assert.Equal(children * 5, sheets.Count(i => i.Prompt.Contains(child)));
        Assert.Equal(children * 5, models.Checks.Count(c => c.PromptKey == "howtodraw.vision-check" && c.Question.Contains(child)));
        Assert.Equal(children, models.Images.Count(i => i.PromptKey == "colouring.cover-art" && i.Prompt.Contains(child)));
        Assert.Equal(children == 1, plan.Contains(child));
        var checks = models.Checks.Where(c => c.PromptKey == "howtodraw.vision-check").ToList();
        Assert.Equal(5, checks.Count(c => c.Question.Contains("Murugan is a god or sacred figure")));
        Assert.All(checks, c => Assert.DoesNotContain("nearly empty, plain background", c.Question));
    }

    [Fact]
    public async Task Taking_a_character_out_makes_a_new_page_list_before_the_idea_can_be_approved()
    {
        await using var services = Services(new RecordingModels());
        var ids = Library.All.Where(c => LibraryStars.Problem(BookType.HowToDraw, [c], new ContentSafety()) is null).Take(12).Select(c => c.Id).ToArray();
        var id = (await CreateAsync(services, BookType.HowToDraw, null, ids)).Id;
        using var scope = services.Scope();
        var workflow = services.Get<BookWorkflow>(scope);
        await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(id, null);
        await workflow.TakeOutCharacterAsync(id, ids[0], "owner");
        // Even when the new page list stops, the old one can't be approved.
        (await services.Db(scope).Books.FirstAsync(b => b.Id == id)).StatusNote = null;
        await services.Db(scope).SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => workflow.ApproveIdeaAsync(id, "owner", null));

        await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(id, null);
        var book = await services.Db(scope).Books.Include(b => b.Versions).ThenInclude(v => v.Pages).FirstAsync(b => b.Id == id);
        Assert.Equal(string.Join(',', ids.Skip(1)), book.LibraryCharacterIds);
        Assert.Equal("A clever plan at the market", book.Idea);
        Assert.Equal(11, book.CurrentVersion!.Pages.Count);
        await workflow.ApproveIdeaAsync(id, "owner", null);
        Assert.Equal(BookStatus.IdeaApproved, book.Status);
    }

    [Fact]
    public async Task A_character_the_idea_names_can_be_put_in_at_gate_one()
    {
        var models = new RecordingModels();
        await using var services = Services(models);
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();
        var workflow = services.Get<BookWorkflow>(scope);
        var book = await workflow.CreateIdeaAsync(new NewIdea(BookType.ColourByExample, "Colour Hanuman from \"Ramayana\", in a new scene on every page", "", "Ramayana", "3-6", 10, null, null), "owner");
        await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(book.Id, null);
        Assert.NotEqual("", book.Title);
        Assert.DoesNotContain(book.CurrentVersion!.Pages, p => p.Subject.Contains("Hanuman"));
        book.Subtitle = "My own subtitle";

        await workflow.PutInNamedCharactersAsync(book.Id, "owner");

        Assert.Equal(Id("Hanuman"), book.LibraryCharacterIds);
        Assert.Equal("", book.Title);
        Assert.Equal("My own subtitle", book.Subtitle);
        await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(book.Id, null);
        Assert.Equal(10, book.CurrentVersion!.Pages.Count);
        Assert.All(book.CurrentVersion.Pages, p => Assert.Contains("Hanuman", p.Subject));
        Assert.All(book.CurrentVersion.Pages, p => Assert.DoesNotContain(p.Checks, c => c.Name == "Safe subject" && !c.Passed));
        Assert.Contains("Hanuman come from old tales", models.Images[^1].Prompt);
        await Assert.ThrowsAsync<InvalidOperationException>(() => workflow.PutInNamedCharactersAsync(book.Id, "owner"));
    }

    [Fact]
    public async Task A_book_without_library_characters_is_asked_as_before()
    {
        var models = new RecordingModels();
        await using var services = Services(models);
        var book = await CreateAsync(services, BookType.PictureStory, null);
        Assert.Null(book.LibraryCharacterIds);
        using var scope = services.Scope();
        await services.Get<StoryGenerator>(scope).PrepareIdeaAsync(book.Id, null);

        Assert.All(models.Texts, t => Assert.DoesNotContain("old tales", t.Prompt));
    }

    [Fact]
    public async Task Characters_that_are_not_allowed_never_get_into_a_book()
    {
        await using var services = Services(new RecordingModels());
        var notCleared = Library.All.First(c => !c.ReadyToUse).Id;
        var five = Library.All.Where(c => LibraryStars.WhyNot(c, new ContentSafety()) is null).Take(5).Select(c => c.Id).ToArray();

        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateAsync(services, BookType.PictureStory, null, notCleared));
        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateAsync(services, BookType.PictureStory, null, five));
        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateAsync(services, BookType.Activity, null, five[0]));
        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateAsync(services, BookType.Comic, null, "CHAR-9999"));
    }
}
