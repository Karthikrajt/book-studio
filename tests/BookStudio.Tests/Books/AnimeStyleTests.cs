using BookStudio.Core.Ai;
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

namespace BookStudio.Tests.Books;

public sealed class AnimeStyleTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    private const string Style = "Original anime-style";
    private static readonly ClassicStory JungleBook = ClassicStoryFile.Load().All.Single(s => s.Id == "STORY-015");
    private static readonly List<string> Stars = [.. StoryLibrary.Stars(JungleBook, ClassicCharacterFile.Load(), new ContentSafety()).Select(c => c.Id)];

    private TestServices Services(RecordingModels models) =>
        new(database, new() { ["Spending:ColouringBookLimitInr"] = "1000", ["Spending:StoryBookLimitInr"] = "1000" }, s =>
        {
            s.AddScoped<IImageModel>(_ => models);
            s.AddScoped<IVisionModel>(_ => models);
            s.AddScoped<ITextModel>(_ => models);
        });

    /// <summary>What New book sends for The Jungle Book, or for a book without an old tale.</summary>
    private static async Task<Book> CreateAsync(TestServices services, BookType type, string ages = "6-8", bool anime = true, bool tale = true, string? series = null)
    {
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();
        return await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
            new NewIdea(type, tale ? StoryLibrary.Idea([JungleBook]) : "Farm animals", "", "the jungle", ages, 12, series, null, HeroPresence: HeroPresence.EveryPage,
                LibraryCharacters: tale ? Stars : null, Friends: true, LibraryStories: tale ? [JungleBook.Id] : null, AnimeStyle: anime), "owner");
    }

    [Theory]
    [InlineData(BookType.Colouring, "6-8", true)]
    [InlineData(BookType.ColourByExample, "6-8", true)]
    [InlineData(BookType.Comic, "6-8", true)]
    [InlineData(BookType.Colouring, GrownUps.AgeRange, false)]
    [InlineData(BookType.Comic, GrownUps.AgeRange, false)]
    [InlineData(BookType.PictureStory, "6-8", false)]
    [InlineData(BookType.HowToDraw, "6-8", false)]
    [InlineData(BookType.StoryCollection, "6-8", false)]
    [InlineData(BookType.Activity, "6-8", false)]
    public void Only_childrens_comics_and_colouring_books_can_have_the_style(BookType type, string ages, bool expected) =>
        Assert.Equal(expected, AnimeStyle.CanBe(type, ages));

    [Fact]
    public async Task Only_a_book_about_an_old_tale_gets_the_style()
    {
        await using var services = Services(new RecordingModels());

        Assert.False((await CreateAsync(services, BookType.Colouring, tale: false)).AnimeStyle);
        Assert.False((await CreateAsync(services, BookType.Colouring, GrownUps.AgeRange)).AnimeStyle);
        var without = await CreateAsync(services, BookType.Colouring, anime: false);
        Assert.False(without.AnimeStyle);
        Assert.Equal(HeroPresence.CoverOnly, without.HeroPresence);
        var book = await CreateAsync(services, BookType.Colouring);
        Assert.True(book.AnimeStyle);
        Assert.Equal(HeroPresence.None, book.HeroPresence);
        Assert.Null(book.FriendsLook);
    }

    [Theory]
    [InlineData(BookType.Colouring, "colouring.line-art")]
    [InlineData(BookType.ColourByExample, "example.picture")]
    public async Task A_colouring_book_is_drawn_and_checked_in_the_style_without_the_brothers(BookType type, string prompt)
    {
        var models = new RecordingModels();
        await using var services = Services(models);
        var id = (await CreateAsync(services, type)).Id;
        using (var scope = services.Scope())
        {
            await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(id, null);
            var workflow = services.Get<BookWorkflow>(scope);
            await Assert.ThrowsAsync<InvalidOperationException>(() => workflow.ToggleHeroesAsync(id, 1, "owner"));
            await Assert.ThrowsAsync<InvalidOperationException>(() => workflow.SetHeroPresenceAsync(id, HeroPresence.EveryPage, "owner"));
            await workflow.ApproveIdeaAsync(id, "owner", null);
            await services.Get<ColouringGenerator>(scope).GenerateAsync(id);
        }

        using var read = services.Scope();
        var book = await services.Db(read).Books.Include(b => b.Versions).ThenInclude(v => v.Pages).FirstAsync(b => b.Id == id);
        // The whole style is kept: the look of the book has room for 400 letters.
        Assert.StartsWith((await services.Get<PromptLibrary>(read).GetAsync("anime.style")).Text, book.CurrentVersion!.VisualBible!.Style);
        var pages = models.Images.Where(r => r.PromptKey == prompt).ToList();
        Assert.Equal(12, pages.Count);
        Assert.Contains(models.Images, r => r.PromptKey == "colouring.cover-art");
        Assert.All(models.Images, r =>
        {
            Assert.Contains(Style, r.Prompt);
            Assert.DoesNotContain("elephant on", r.Prompt);
            Assert.DoesNotContain("Dishu", r.Prompt);
        });
        var checks = models.Checks.Where(c => c.PromptKey.EndsWith("vision-check", StringComparison.Ordinal) || c.PromptKey == "colouring.cover-check").ToList();
        Assert.NotEmpty(checks);
        Assert.All(checks, c => Assert.Contains(AnimeStyle.CheckRule, c.Question));
    }

    [Fact]
    public async Task A_comic_is_drawn_and_checked_in_the_style()
    {
        var models = new RecordingModels();
        await using var services = Services(models);
        var id = (await CreateAsync(services, BookType.Comic)).Id;
        using (var scope = services.Scope())
        {
            var stories = services.Get<StoryGenerator>(scope);
            await stories.PrepareIdeaAsync(id, null);
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(id, "owner", null);
            await stories.GenerateAsync(id);
            await services.Get<BookWorkflow>(scope).ApproveStoryChartAsync(id, "owner");
            await stories.GenerateAsync(id);
        }

        var pages = models.Images.Where(r => r.PromptKey == "comic.page-picture").ToList();
        Assert.Equal(12, pages.Count);
        Assert.All(pages, r => Assert.Contains(Style, r.Prompt));
        Assert.Contains("Dishu and Ruva are not in this comic", models.Texts.First(t => t.PromptKey == "comic.script").Prompt);
        var checks = models.Checks.Where(c => c.PromptKey == "comic.vision-check").ToList();
        Assert.NotEmpty(checks);
        Assert.All(checks, c => Assert.Contains(AnimeStyle.CheckRule, c.Question));
    }

    [Fact]
    public async Task The_style_does_not_spread_to_other_books_of_the_series()
    {
        var models = new RecordingModels();
        await using var services = Services(models);
        var first = (await CreateAsync(services, BookType.Colouring, series: "Jungle days")).Id;
        var second = (await CreateAsync(services, BookType.Colouring, anime: false, series: "Jungle days")).Id;
        using var scope = services.Scope();
        await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(first, null);
        await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(first, "owner", null);
        await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(second, null);

        var plain = await services.Db(scope).Books.Include(b => b.Versions).FirstAsync(b => b.Id == second);
        Assert.DoesNotContain(Style, plain.CurrentVersion!.VisualBible!.Style);
    }
}
