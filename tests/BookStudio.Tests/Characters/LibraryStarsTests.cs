using BookStudio.Core.Books;
using BookStudio.Core.Characters;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Characters;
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
    public void Only_picture_stories_and_comics_can_star_library_characters() =>
        Assert.All(Enum.GetValues<BookType>(), t => Assert.Equal(t is BookType.PictureStory or BookType.Comic, LibraryStars.CanBe(t)));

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
        Assert.All(models.Checks.Where(c => c.PromptKey == check || c.PromptKey == "colouring.cover-check"), c => Assert.Contains(allowed, c.Question));
        Assert.Contains(models.Checks, c => c.PromptKey == check);
        Assert.All(models.Images, i => Assert.Contains(allowed, i.Prompt));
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
        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateAsync(services, BookType.Colouring, null, five[0]));
        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateAsync(services, BookType.Comic, null, "CHAR-9999"));
    }
}
