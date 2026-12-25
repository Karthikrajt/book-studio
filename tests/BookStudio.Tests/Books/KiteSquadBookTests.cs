using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Characters;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Stories;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Books;

public class KiteSquadRulesTests
{
    [Fact]
    public void Only_comics_and_colouring_books_can_star_the_team()
    {
        BookType[] can = [BookType.Colouring, BookType.ColourByExample, BookType.Comic];
        Assert.All(Enum.GetValues<BookType>(), t => Assert.Equal(can.Contains(t), KiteSquad.CanBe(t)));
    }

    [Theory]
    [InlineData("Sky Kite Squad at the lake", true)]
    [InlineData("an anime colouring book", true)]
    [InlineData("flying a kite", false)]
    public void An_idea_that_asks_for_the_team_is_recognised(string idea, bool expected) =>
        Assert.Equal(expected, KiteSquad.IsSuggested(null, idea));

    [Fact]
    public void The_drawing_style_is_added_once()
    {
        var once = KiteSquad.InStyle(new VisualBible { Style = "Bright." }, "Anime style.");
        Assert.Equal("Anime style. Bright.", once.Style);
        Assert.Equal(once, KiteSquad.InStyle(once, "Anime style."));
    }

    [Fact]
    public void The_starting_looks_are_safe_and_fit_everywhere()
    {
        var safety = new BookStudio.Core.Books.ContentSafety();
        Assert.All(KiteSquad.Starters, s =>
        {
            Assert.Empty(safety.Check($"{s.Name} {s.Description}"));
            Assert.InRange(s.Description.Length, 10, Character.MaxDescriptionLength);
        });
        Assert.True(string.Join(" ", KiteSquad.Starters.Append(KiteSquad.Pet).Select(s => $"{s.Name}: {s.Description}.")).Length <= BookVersion.MaxHeroLength);
    }
}

public class KiteSquadBookTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    private static readonly string[] Children = [.. KiteSquad.Starters.Select(s => s.Name)];

    private sealed class Recording : IImageModel, IVisionModel, ITextModel
    {
        private readonly FakeImageModel images = new();
        private readonly FakeVisionModel vision = new();
        private readonly FakeTextModel text = new();

        public string Provider => "fake";

        public string Model => "recording";

        public List<ImageRequest> Images { get; } = [];

        public List<VisionRequest> Checks { get; } = [];

        public List<TextRequest> Texts { get; } = [];

        public decimal EstimateCostUsd(ImageRequest request) => 0m;

        public decimal EstimateCostUsd(VisionRequest request) => 0m;

        public decimal EstimateCostUsd(TextRequest request) => 0m;

        public Task<ImageResult> GenerateAsync(ImageRequest request, CancellationToken cancellationToken = default)
        {
            Images.Add(request);
            return images.GenerateAsync(request, cancellationToken);
        }

        public Task<VisionResult> ReviewAsync(VisionRequest request, CancellationToken cancellationToken = default)
        {
            Checks.Add(request);
            return vision.ReviewAsync(request, cancellationToken);
        }

        public Task<TextResult> CompleteAsync(TextRequest request, CancellationToken cancellationToken = default)
        {
            Texts.Add(request);
            return text.CompleteAsync(request, cancellationToken);
        }
    }

    private TestServices Services(Recording models) =>
        new(database, new() { ["Spending:ColouringBookLimitInr"] = "1000", ["Spending:StoryBookLimitInr"] = "1000" }, s =>
        {
            s.AddScoped<IImageModel>(_ => models);
            s.AddScoped<IVisionModel>(_ => models);
            s.AddScoped<ITextModel>(_ => models);
        });

    /// <summary>The tests share a database but not their files, so each starts without the others' books and characters.</summary>
    private static async Task ClearAsync(TestServices services)
    {
        using var scope = services.Scope();
        await services.Db(scope).Database.ExecuteSqlRawAsync("TRUNCATE \"Books\", \"Characters\", \"Assets\", \"Series\" CASCADE");
    }

    private static async Task LockTeamAsync(TestServices services)
    {
        await ClearAsync(services);
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();
        var studio = services.Get<CharacterStudio>(scope);
        await studio.SeedAsync();
        await studio.AddKiteSquadAsync();
        foreach (var c in await studio.ListAsync())
        {
            if (c.CanChange)
            {
                await studio.MakePicturesAsync(c.Id);
                await studio.ApproveAsync(c.Id, "owner");
            }
        }
    }

    private static async Task<Guid> IdeaAsync(TestServices services, BookType type)
    {
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();
        return (await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
            new NewIdea(type, "The kite festival", "", "kites", KiteSquad.AgeRange, 12, null, null, Superheroes: true, KiteSquad: true), "owner")).Id;
    }

    [Theory]
    [InlineData(BookType.Colouring, "colouring.line-art")]
    [InlineData(BookType.ColourByExample, "example.picture")]
    public async Task A_colouring_page_is_drawn_from_the_children_it_names_only(BookType type, string prompt)
    {
        var models = new Recording();
        await using var services = Services(models);
        await LockTeamAsync(services);
        models.Images.Clear();
        models.Checks.Clear();
        var id = await IdeaAsync(services, type);
        using (var scope = services.Scope())
        {
            await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(id, null);
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(id, "owner", null);
            await services.Get<ColouringGenerator>(scope).GenerateAsync(id);
        }

        using var read = services.Scope();
        var book = await services.Db(read).Books.Include(b => b.Series).Include(b => b.Versions).ThenInclude(v => v.Pages).FirstAsync(b => b.Id == id);
        Assert.True(book.KiteSquad);
        Assert.False(book.Superheroes);
        Assert.Equal(HeroPresence.None, book.HeroPresence);
        Assert.Equal(KiteSquad.SeriesName, book.Series!.Name);
        var bible = book.CurrentVersion!.VisualBible!;
        Assert.StartsWith("Original anime-style", bible.Style);
        Assert.Equal([.. Children, KiteSquad.Pet.Name], bible.Characters.Select(c => c.Name));

        var drawn = models.Images.Where(r => r.PromptKey == prompt).ToList();
        Assert.NotEmpty(drawn);
        Assert.All(book.CurrentVersion.Pages, page =>
        {
            var named = Children.Where(page.Subject.Contains).ToList();
            Assert.Equal(named.Count > 0, page.WithHeroes);
            var request = drawn.First(r => r.Prompt.Contains($"{page.Subject}.", StringComparison.Ordinal));
            Assert.Contains("Original anime-style", request.Prompt);
            Assert.All(Children, child => Assert.Equal(named.Contains(child), request.Prompt.Contains(child, StringComparison.Ordinal)));
            Assert.Equal(named.Count == 0 ? 0 : 2, request.ReferenceCount);
        });
        Assert.All(models.Images, r => Assert.DoesNotContain("elephant", r.Prompt));

        // Every child is on the cover, with a picture of each.
        var cover = models.Images.First(r => r.PromptKey == "colouring.cover-art");
        Assert.All(Children, child => Assert.Contains($"is {child} (", cover.Prompt));
        Assert.All(models.Checks.Where(c => c.PromptKey.EndsWith("vision-check", StringComparison.Ordinal) || c.PromptKey == "colouring.cover-check"), c => Assert.Contains(KiteSquad.CheckRule, c.Question));
    }

    [Fact]
    public async Task A_comic_stars_the_team_without_Dishu_and_Ruva()
    {
        var models = new Recording();
        await using var services = Services(models);
        await LockTeamAsync(services);
        models.Images.Clear();
        models.Checks.Clear();
        var id = await IdeaAsync(services, BookType.Comic);
        using (var scope = services.Scope())
        {
            var stories = services.Get<StoryGenerator>(scope);
            await stories.PrepareIdeaAsync(id, null);
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(id, "owner", null);
            await stories.GenerateAsync(id);
            await services.Get<BookWorkflow>(scope).ApproveStoryChartAsync(id, "owner");
            await stories.GenerateAsync(id);
        }

        using var read = services.Scope();
        var book = await services.Db(read).Books.Include(b => b.Versions).ThenInclude(v => v.Pages).FirstAsync(b => b.Id == id);
        Assert.Equal(HeroPresence.None, book.HeroPresence);
        Assert.Equal(Children, book.CurrentVersion!.VisualBible!.Characters.Take(5).Select(c => c.Name));
        Assert.All(models.Texts.Where(t => t.PromptKey is "story.plan" or "comic.script"), t => Assert.Contains("hill town where everyone flies kites", t.Prompt));

        var chart = Assert.Single(models.Images, r => r.PromptKey == "story.chart");
        Assert.All(Children, child => Assert.Contains($"is {child} (", chart.Prompt));
        var pages = models.Images.Where(r => r.PromptKey == "comic.page-picture").ToList();
        Assert.Equal(12, pages.Count);
        Assert.All(pages, r =>
        {
            Assert.Contains("Original anime-style", r.Prompt);
            Assert.InRange(r.ReferenceCount, 2, CharacterReferences.MaxSquadPictures + 1);
        });
        Assert.All(models.Images, r => Assert.DoesNotContain("elephant", r.Prompt));
        Assert.All(models.Checks.Where(c => c.PromptKey == "comic.vision-check"), c => Assert.Contains(KiteSquad.CheckRule, c.Question));
    }

    [Fact]
    public async Task The_team_is_added_once_as_drafts_and_the_owners_names_and_looks_are_used()
    {
        var models = new Recording();
        await using var services = Services(models);
        await ClearAsync(services);
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SeedAsync();
            var studio = services.Get<CharacterStudio>(scope);
            Assert.Equal(5, await studio.AddKiteSquadAsync());
            Assert.Equal(0, await studio.AddKiteSquadAsync());
            Assert.Empty(models.Images); // nothing is drawn until the owner asks

            var nila = (await studio.ListAsync()).Single(c => c.Name == "Nila");
            await studio.UpdateDraftAsync(nila.Id, "Meenu", "an Indian girl of 8 with a green dress and short hair");
            await studio.MakePicturesAsync(nila.Id);
            Assert.All(models.Images, r => Assert.Contains("Original anime-style", r.Prompt));
        }

        var id = await IdeaAsync(services, BookType.Colouring);
        using (var scope = services.Scope())
        {
            await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(id, null);
            var book = await services.Db(scope).Books.Include(b => b.Versions).ThenInclude(v => v.Pages).FirstAsync(b => b.Id == id);
            Assert.Contains("Meenu: an Indian girl of 8 with a green dress", book.CurrentVersion!.Hero);
            Assert.DoesNotContain("Nila", book.CurrentVersion.Hero);
            Assert.True(await services.Get<CharacterReferences>(scope).SquadPicturesMissingAsync(book));

            // Dishu and Ruva can't be put in by hand.
            var workflow = services.Get<BookWorkflow>(scope);
            await Assert.ThrowsAsync<InvalidOperationException>(() => workflow.ToggleHeroesAsync(id, 1, "owner"));
            await Assert.ThrowsAsync<InvalidOperationException>(() => workflow.SetHeroPresenceAsync(id, HeroPresence.EveryPage, "owner"));
        }
    }
}
