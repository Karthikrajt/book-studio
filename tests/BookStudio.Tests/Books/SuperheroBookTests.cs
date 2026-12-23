using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Characters;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Settings;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Books;

/// <summary>Superhero books: Dishu and Ruva in their own outfits, kind help only, checked against known superhero
/// looks, drawn from the outfit reference pictures once the owner has locked them.</summary>
public sealed class SuperheroBookTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    [Theory]
    [InlineData("superheroes", "", true)]
    [InlineData("", "Dishu and Ruva get super powers", true)]
    [InlineData("helping", "Super Dishu saves the day", true)]
    [InlineData("nature", "Leaves and rivers", false)]
    public void Superhero_ideas_are_recognised(string theme, string idea, bool expected) =>
        Assert.Equal(expected, Superheroes.IsSuggested(theme, idea));

    [Fact]
    public void The_starting_outfits_are_original_and_safe()
    {
        var safety = new ContentSafety();
        // The rules name what is NOT allowed (fighting, weapons), so only the looks go through the word check.
        foreach (var text in Superheroes.Starters.Select(s => s.Description).Append(Superheroes.DefaultLook))
        {
            Assert.Empty(safety.Check(text));
        }

        Assert.All(Superheroes.Starters, s => Assert.True(s.Description.Length <= 1000));
    }

    [Fact]
    public void The_outfits_are_added_to_the_heroes_only_in_a_superhero_book()
    {
        var settings = new BookDefaults();
        Assert.Equal(settings.Heroes, settings.HeroesFor(new Book()));
        var super = settings.HeroesFor(new Book { Superheroes = true });
        Assert.StartsWith(settings.Heroes, super);
        Assert.Contains("Super Dishu", super);
        Assert.True(super.Length <= BookVersion.MaxHeroLength);
        Assert.Equal("", new BookDefaults { Heroes = "" }.HeroesFor(new Book { Superheroes = true }));
    }

    internal sealed class Recording : IImageModel, IVisionModel, ITextModel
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
            lock (Images)
            {
                Images.Add(request);
            }

            return images.GenerateAsync(request, cancellationToken);
        }

        public Task<VisionResult> ReviewAsync(VisionRequest request, CancellationToken cancellationToken = default)
        {
            lock (Checks)
            {
                Checks.Add(request);
            }

            return vision.ReviewAsync(request, cancellationToken);
        }

        public Task<TextResult> CompleteAsync(TextRequest request, CancellationToken cancellationToken = default)
        {
            lock (Texts)
            {
                Texts.Add(request);
            }

            return text.CompleteAsync(request, cancellationToken);
        }
    }

    private static TestServices Services(TestDatabase database, Recording models) =>
        new(database, new() { ["Spending:ColouringBookLimitInr"] = "1000" }, s =>
        {
            s.AddScoped<IImageModel>(_ => models);
            s.AddScoped<IVisionModel>(_ => models);
            s.AddScoped<ITextModel>(_ => models);
        });

    private static async Task<Guid> MakeAsync(TestServices services, bool superheroes)
    {
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();
        var id = (await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
            new NewIdea(BookType.Colouring, "Helping around town", "", "helping", "4-8", 10, null, null, Superheroes: superheroes), "owner")).Id;
        await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(id, null);
        await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(id, "owner", null);
        await services.Get<ColouringGenerator>(scope).GenerateAsync(id);
        return id;
    }

    [Fact]
    public async Task A_superhero_book_is_planned_drawn_and_checked_as_one()
    {
        var models = new Recording();
        await using var services = Services(database, models);
        var id = await MakeAsync(services, superheroes: true);

        using (var scope = services.Scope())
        {
            var book = await services.Db(scope).Books.Include(b => b.Series).Include(b => b.Versions).FirstAsync(b => b.Id == id);
            Assert.True(book.Superheroes);
            Assert.Equal(HeroPresence.EveryPage, book.HeroPresence);
            Assert.Equal(Superheroes.SeriesName, book.Series!.Name);
            Assert.Contains("Captain Ruva", book.CurrentVersion!.Hero);
        }

        var plan = Assert.Single(models.Texts, r => r.PromptKey == "colouring.page-list");
        Assert.Contains("No fighting, no villains", plan.Prompt);
        Assert.Contains("Super Dishu", plan.Prompt);

        var pages = models.Images.Where(r => r.PromptKey == "colouring.line-art").ToList();
        Assert.Equal(10, pages.Count);
        Assert.All(pages, r => Assert.Contains("teal suit", r.Prompt));
        Assert.Contains("teal suit", Assert.Single(models.Images, r => r.PromptKey == "colouring.cover-art").Prompt);

        Assert.All(models.Checks.Where(c => c.PromptKey is "colouring.vision-check" or "colouring.cover-check"), c =>
        {
            Assert.Contains(Superheroes.CheckRule, c.Question);
            Assert.DoesNotContain("{{", c.Question);
        });
    }

    [Fact]
    public async Task Other_books_read_exactly_as_before()
    {
        var models = new Recording();
        await using var services = Services(database, models);
        await MakeAsync(services, superheroes: false);

        Assert.DoesNotContain("No fighting, no villains", Assert.Single(models.Texts, r => r.PromptKey == "colouring.page-list").Prompt);
        Assert.All(models.Images, r => Assert.DoesNotContain("teal suit", r.Prompt));
        Assert.All(models.Checks, c => Assert.DoesNotContain(Superheroes.CheckRule, c.Question));
    }

    [Fact]
    public async Task The_outfit_characters_are_added_once_as_drafts_and_replace_the_everyday_pictures_once_locked()
    {
        var models = new Recording();
        await using var services = Services(database, models);
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SeedAsync();
            var studio = services.Get<CharacterStudio>(scope);
            await studio.SeedAsync(); // everyday Dishu and Ruva drafts
            Assert.Equal(2, await studio.AddSuperheroesAsync());
            Assert.Equal(0, await studio.AddSuperheroesAsync());
            Assert.Empty(models.Images); // nothing is drawn until the owner asks

            foreach (var c in await studio.ListAsync())
            {
                await studio.MakePicturesAsync(c.Id);
                await studio.ApproveAsync(c.Id, "owner");
            }
        }

        models.Images.Clear();
        await MakeAsync(services, superheroes: true);

        var pages = models.Images.Where(r => r.PromptKey == "colouring.line-art").ToList();
        Assert.All(pages, r =>
        {
            Assert.Contains("Captain Ruva", r.Prompt);
            Assert.Contains("Super Dishu", r.Prompt);
            Assert.DoesNotContain("is Dishu (", r.Prompt);
        });

        // An everyday book still uses the everyday pictures.
        models.Images.Clear();
        await MakeAsync(services, superheroes: false);
        var everyday = models.Images.Where(r => r.PromptKey == "colouring.line-art" && r.References is not null).ToList();
        Assert.NotEmpty(everyday);
        Assert.All(everyday, r => Assert.Contains("is Dishu (", r.Prompt));
    }
}
