using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Characters;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Settings;
using BookStudio.Infrastructure.Stories;
using BookStudio.Tests.Books;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Stories;

/// <summary>Superhero stories and comics (Phase 24): the outfits and the kind-help rules reach the planner, the writer,
/// every picture and every check, and other stories are made as before.</summary>
public sealed class SuperheroStoryTests : IAsyncLifetime
{
    private const string EverydayClothes = "show everyday clothes: copy only the face, hair and size";

    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    private TestServices Services(SuperheroBookTests.Recording models) =>
        new(database, new() { ["Spending:ColouringBookLimitInr"] = "1000", ["Spending:StoryBookLimitInr"] = "1000" }, s =>
        {
            s.AddScoped<IImageModel>(_ => models);
            s.AddScoped<IVisionModel>(_ => models);
            s.AddScoped<ITextModel>(_ => models);
        });

    private static async Task<Guid> IdeaAsync(TestServices services, BookType type, bool superheroes, HeroPresence? presence = null, string? series = null)
    {
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();
        return (await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
            new NewIdea(type, "A lost kite on a windy day", "", "helping", "5-7", type == BookType.StoryCollection ? 3 : 12, series, null, HeroPresence: presence, Superheroes: superheroes), "owner")).Id;
    }

    /// <summary>A picture story or comic, from its idea to Gate 2.</summary>
    private static async Task<Guid> MakeAsync(TestServices services, BookType type, bool superheroes, string? series = null)
    {
        var id = await IdeaAsync(services, type, superheroes, series: series);
        using var scope = services.Scope();
        var generator = services.Get<StoryGenerator>(scope);
        await generator.PrepareIdeaAsync(id, null);
        await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(id, "owner", null);
        await generator.GenerateAsync(id);
        await services.Get<BookWorkflow>(scope).ApproveStoryChartAsync(id, "owner");
        await generator.GenerateAsync(id);
        return id;
    }

    private static async Task<Book> BookAsync(TestServices services, Guid id)
    {
        using var scope = services.Scope();
        return await services.Db(scope).Books.AsNoTracking().Include(b => b.Series).Include(b => b.Versions).FirstAsync(b => b.Id == id);
    }

    private static async Task LockAllAsync(TestServices services)
    {
        using var scope = services.Scope();
        var studio = services.Get<CharacterStudio>(scope);
        foreach (var c in (await studio.ListAsync()).Where(c => c.State != CharacterState.Locked).ToList())
        {
            await studio.MakePicturesAsync(c.Id);
            await studio.ApproveAsync(c.Id, "owner");
        }
    }

    [Theory]
    [InlineData(BookType.PictureStory, "story.write", "story.picture", "story.cover-art", "story.vision-check")]
    [InlineData(BookType.Comic, "comic.script", "comic.page-picture", "comic.cover-art", "comic.vision-check")]
    public async Task A_superhero_story_is_planned_written_drawn_and_checked_as_one(BookType type, string write, string picture, string cover, string check)
    {
        var models = new SuperheroBookTests.Recording();
        await using var services = Services(models);
        var id = await MakeAsync(services, type, superheroes: true);

        var book = await BookAsync(services, id);
        Assert.True(book.Superheroes);
        Assert.Equal(Superheroes.SeriesName, book.Series!.Name);
        Assert.Contains("instead of the clothes above", book.CurrentVersion!.Hero);

        foreach (var key in new[] { "story.plan", write })
        {
            var prompt = Assert.Single(models.Texts, r => r.PromptKey == key).Prompt;
            Assert.Contains("teal suit", prompt);
            Assert.Contains("No fighting, no villains", prompt);
            Assert.Contains("A power never solves the problem alone", prompt);
        }

        var pages = models.Images.Where(r => r.PromptKey == picture).ToList();
        Assert.Equal(12, pages.Count);
        Assert.All(pages.Concat(models.Images.Where(r => r.PromptKey is "story.chart" || r.PromptKey == cover)), r => Assert.Contains("teal suit", r.Prompt));

        // The chart, every page and the cover are checked against known superheroes.
        Assert.Equal(12, models.Checks.Count(c => c.PromptKey == check));
        Assert.Equal(2, models.Checks.Count(c => c.PromptKey == "colouring.cover-check"));
        Assert.All(models.Checks, c =>
        {
            Assert.Contains(Superheroes.CheckRule, c.Question);
            Assert.DoesNotContain("{{", c.Question);
        });
    }

    [Fact]
    public async Task A_superhero_collection_gets_the_outfits_and_rules_in_every_story()
    {
        var models = new SuperheroBookTests.Recording();
        await using var services = Services(models);
        var id = await IdeaAsync(services, BookType.StoryCollection, superheroes: true);
        using (var scope = services.Scope())
        {
            var generator = services.Get<CollectionGenerator>(scope);
            await generator.PrepareIdeaAsync(id, null);
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(id, "owner", null);
            await generator.GenerateAsync(id);
            await services.Get<BookWorkflow>(scope).ApproveStoryChartAsync(id, "owner");
            await generator.GenerateAsync(id);
        }

        Assert.Contains("teal suit", (await BookAsync(services, id)).CurrentVersion!.Hero);
        foreach (var key in new[] { "collection.plan", "story.plan", "collection.write-story" })
        {
            Assert.All(models.Texts.Where(r => r.PromptKey == key), r => Assert.Contains("teal suit", r.Prompt));
            Assert.Contains(models.Texts, r => r.PromptKey == key && r.Prompt.Contains("No fighting, no villains", StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData(BookType.PictureStory)]
    [InlineData(BookType.Comic)]
    public async Task Other_stories_are_made_as_before(BookType type)
    {
        var models = new SuperheroBookTests.Recording();
        await using var services = Services(models);
        await MakeAsync(services, type, superheroes: false);

        Assert.DoesNotContain(models.Texts, r => r.Prompt.Contains("No fighting, no villains", StringComparison.Ordinal) || r.Prompt.Contains("teal suit", StringComparison.Ordinal));
        Assert.DoesNotContain(models.Images, r => r.Prompt.Contains("teal suit", StringComparison.Ordinal));
        Assert.DoesNotContain(models.Checks, c => c.Question.Contains(Superheroes.CheckRule, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(BookType.Comic, HeroPresence.None)]
    [InlineData(BookType.HowToDraw, null)]
    public async Task Books_without_the_brothers_inside_are_never_superhero_books(BookType type, HeroPresence? presence)
    {
        await using var services = Services(new());
        var book = await BookAsync(services, await IdeaAsync(services, type, superheroes: true, presence));
        Assert.False(book.Superheroes);
        Assert.Null(book.Series);
    }

    [Fact]
    public async Task Everyday_pictures_give_only_the_faces_until_the_outfit_pictures_are_locked()
    {
        var models = new SuperheroBookTests.Recording();
        await using var services = Services(models);
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SeedAsync();
            await services.Get<CharacterStudio>(scope).SeedAsync();
        }

        await LockAllAsync(services);
        models.Images.Clear();
        var first = await MakeAsync(services, BookType.PictureStory, superheroes: true, series: "Rainy Town");
        var pages = models.Images.Where(r => r.PromptKey == "story.picture").ToList();
        Assert.All(pages, r =>
        {
            Assert.Contains("is Dishu (", r.Prompt);
            Assert.Contains(EverydayClothes, r.Prompt);
        });

        using (var scope = services.Scope())
        {
            await services.Get<CharacterStudio>(scope).AddSuperheroesAsync();
        }

        await LockAllAsync(services);
        models.Images.Clear();

        // The outfit pictures are used although this book is in another series.
        var second = await MakeAsync(services, BookType.PictureStory, superheroes: true, series: "Rainy Town");
        pages = models.Images.Where(r => r.PromptKey == "story.picture").ToList();
        Assert.All(pages, r =>
        {
            Assert.Contains("is Super Dishu (", r.Prompt);
            Assert.Contains("is Captain Ruva (", r.Prompt);
            Assert.DoesNotContain("is Dishu (", r.Prompt);
            Assert.DoesNotContain(EverydayClothes, r.Prompt);
        });

        using (var scope = services.Scope())
        {
            var references = services.Get<CharacterReferences>(scope);
            Assert.True(await references.OutfitsMissingAsync(await BookAsync(services, first)));
            Assert.False(await references.OutfitsMissingAsync(await BookAsync(services, second)));
        }

        // An everyday story keeps the everyday pictures, clothes included, and is asked for in colour.
        models.Images.Clear();
        await MakeAsync(services, BookType.PictureStory, superheroes: false);
        Assert.All(models.Images.Where(r => r.PromptKey == "story.picture"), r =>
        {
            Assert.Contains("is Dishu (", r.Prompt);
            Assert.DoesNotContain("Super Dishu", r.Prompt);
            Assert.DoesNotContain(EverydayClothes, r.Prompt);
            Assert.DoesNotContain("black and white line art", r.Prompt);
        });
    }

    [Fact]
    public async Task A_story_does_not_copy_the_look_of_a_colouring_book_in_its_series()
    {
        var models = new SuperheroBookTests.Recording();
        await using var services = Services(models);
        var colouring = await IdeaAsync(services, BookType.Colouring, superheroes: true);
        using (var scope = services.Scope())
        {
            await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(colouring, null);
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(colouring, "owner", null);
        }

        int Looks() => models.Texts.Count(r => r.PromptKey == "book.visual-bible");
        Assert.Equal(1, Looks());
        await MakeAsync(services, BookType.PictureStory, superheroes: true);
        Assert.Equal(2, Looks());

        // The next picture story in the series shares the first one's look, without paying for a new one.
        await MakeAsync(services, BookType.PictureStory, superheroes: true);
        Assert.Equal(2, Looks());
    }

    [Fact]
    public void The_longest_outfits_leave_room_for_a_comics_other_characters()
    {
        var settings = new BookDefaults { Heroes = new string('a', 500), SuperheroLook = new string('b', 600) };
        Assert.True(settings.HeroesFor(new Book { Superheroes = true }).Length + 800 <= BookVersion.MaxHeroLength);
        Assert.Equal(["Dishu", "Ruva"], StoryRules.HeroNames(new BookDefaults().HeroesFor(new Book { Superheroes = true })));
    }

    [Theory]
    [InlineData("They dress up as Iron Man", false)]
    [InlineData("Captain America waves", false)]
    [InlineData("Super Dishu and Captain Ruva fix the bridge with an iron bar", true)]
    public void Known_superheroes_are_flagged_and_our_own_are_not(string text, bool safe) =>
        Assert.Equal(safe, new ContentSafety().Check(text).Count == 0);

    [Fact]
    public void The_starting_rules_pass_the_apps_limits() =>
        Assert.InRange(Superheroes.DefaultStoryRules.Length, 1, 800);
}
