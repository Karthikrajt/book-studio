using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Characters;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Settings;
using BookStudio.Infrastructure.Stories;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Characters;

/// <summary>Pages and covers are drawn with the locked characters' reference pictures: a brand book gets the brand
/// characters, a series book its series' characters, a book keeps the versions it started with, and a book without
/// locked characters is drawn exactly as before.</summary>
public sealed class CharacterReferenceDrawingTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    private sealed class RecordingImageModel : IImageModel
    {
        private readonly FakeImageModel fake = new();

        public string Provider => "fake";

        public string Model => "recording";

        public List<ImageRequest> Requests { get; } = [];

        public decimal EstimateCostUsd(ImageRequest request) => 0.01m + request.ReferenceCount * 0.009m;

        public Task<ImageResult> GenerateAsync(ImageRequest request, CancellationToken cancellationToken = default)
        {
            lock (Requests)
            {
                Requests.Add(request);
            }

            return fake.GenerateAsync(request, cancellationToken);
        }
    }

    private static TestServices Services(TestDatabase database, RecordingImageModel images) =>
        new(database, new() { ["Spending:ColouringBookLimitInr"] = "1000", ["Spending:StoryBookLimitInr"] = "1000" }, s => s.AddScoped<IImageModel>(_ => images));

    private static async Task SeedAsync(TestServices services)
    {
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();
    }

    /// <summary>Adds a character, makes its four pictures and locks it.</summary>
    private static async Task<Character> LockedAsync(TestServices services, string name, bool isBrand, string? series = null)
    {
        using var scope = services.Scope();
        var studio = services.Get<CharacterStudio>(scope);
        var character = await studio.AddAsync(name, $"{name}, a cheerful child in a bright shirt.", isBrand, series);
        await studio.MakePicturesAsync(character.Id);
        await studio.ApproveAsync(character.Id, "owner");
        return character;
    }

    private static async Task ChangeDefaultsAsync(TestServices services, Func<BookDefaults, BookDefaults> change)
    {
        using var scope = services.Scope();
        var store = services.Get<BookDefaultsStore>(scope);
        Assert.Null(await store.SaveAsync(change(await store.GetAsync())));
    }

    private static async Task<Guid> PrepareAsync(TestServices services, string? series = null)
    {
        using var scope = services.Scope();
        var id = (await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
            new NewIdea(BookType.Colouring, "Kites", "", "kites", "4-8", 4, series, null, HeroPresence: HeroPresence.EveryPage), "owner")).Id;
        await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(id, null);
        return id;
    }

    private static async Task<List<Asset>> GenerateAsync(TestServices services, Guid id)
    {
        using (var scope = services.Scope())
        {
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(id, "owner", null);
            await services.Get<ColouringGenerator>(scope).GenerateAsync(id);
        }

        using (var scope = services.Scope())
        {
            var book = await services.Db(scope).Books.FirstAsync(b => b.Id == id);
            Assert.Equal(BookStatus.DraftReady, book.Status);
            return await services.Db(scope).Assets.Where(a => a.BookId == id && (a.Kind == AssetKind.LineArt || a.Kind == AssetKind.Cover)).ToListAsync();
        }
    }

    private static List<ImageRequest> Drawings(RecordingImageModel images) =>
        images.Requests.Where(r => r.PromptKey is "colouring.line-art" or "colouring.cover-art").ToList();

    [Fact]
    public async Task A_brand_books_pages_and_cover_carry_the_locked_brand_characters()
    {
        var images = new RecordingImageModel();
        await using var services = Services(database, images);
        await SeedAsync(services);
        var dishu = await LockedAsync(services, "Dishu", isBrand: true);
        var ruva = await LockedAsync(services, "Ruva", isBrand: true);
        await LockedAsync(services, "Mira", isBrand: false, series: "Other series"); // not this book's

        var assets = await GenerateAsync(services, await PrepareAsync(services));

        var pages = Drawings(images).Where(r => r.PromptKey == "colouring.line-art").ToList();
        Assert.NotEmpty(pages);
        Assert.All(pages, r =>
        {
            Assert.Equal(2, r.ReferenceCount); // one full-body picture each, the owner's choice
            Assert.Contains("picture 1 is Dishu (full body); picture 2 is Ruva (full body)", r.Prompt);
            Assert.Contains("black and white line art", r.Prompt);
            Assert.DoesNotContain("Mira", r.Prompt);
            Assert.DoesNotContain("{{", r.Prompt);
        });

        var cover = Assert.Single(Drawings(images), r => r.PromptKey == "colouring.cover-art");
        Assert.Equal(2, cover.ReferenceCount);
        Assert.Contains("in full colour", cover.Prompt);

        // The pictures sent are the characters' own full-body pictures.
        using (var scope = services.Scope())
        {
            var dishuBody = (await services.Get<CharacterStudio>(scope).PicturesAsync(dishu.Id))["full-body"];
            Assert.Equal(await File.ReadAllBytesAsync(Path.Combine(services.FilesRoot, dishuBody.FilePath)), pages[0].References![0]);
        }

        Assert.All(assets, a => Assert.Equal($"{dishu.Id},{ruva.Id}", a.ReferenceCharacterIds));
    }

    [Fact]
    public async Task A_book_without_locked_characters_is_drawn_exactly_as_before()
    {
        var images = new RecordingImageModel();
        await using var services = Services(database, images);
        await SeedAsync(services);
        using (var scope = services.Scope())
        {
            await services.Get<CharacterStudio>(scope).SeedAsync(); // Dishu and Ruva as drafts: not used
        }

        var assets = await GenerateAsync(services, await PrepareAsync(services));

        Assert.NotEmpty(Drawings(images));
        Assert.All(Drawings(images), r =>
        {
            Assert.Null(r.References);
            Assert.DoesNotContain("reference pictures", r.Prompt);
            Assert.DoesNotContain("{{", r.Prompt);
        });
        Assert.All(assets, a => Assert.Null(a.ReferenceCharacterIds));
    }

    [Fact]
    public async Task A_book_keeps_the_character_versions_it_started_with()
    {
        var images = new RecordingImageModel();
        await using var services = Services(database, images);
        await SeedAsync(services);
        await ChangeDefaultsAsync(services, d => d with { SampleAtGate1 = true });
        var first = await LockedAsync(services, "Dishu", isBrand: true);
        var id = await PrepareAsync(services); // the Gate 1 sample is drawn with version 1

        using (var scope = services.Scope())
        {
            var studio = services.Get<CharacterStudio>(scope);
            var next = await studio.NewVersionAsync(first.Id);
            await studio.MakePicturesAsync(next.Id);
            await studio.ApproveAsync(next.Id, "owner");
        }

        var assets = await GenerateAsync(services, id);
        Assert.All(assets, a => Assert.Equal(first.Id.ToString(), a.ReferenceCharacterIds));

        // A new book uses the newest locked version.
        var newer = await GenerateAsync(services, await PrepareAsync(services));
        Assert.All(newer, a => Assert.NotEqual(first.Id.ToString(), a.ReferenceCharacterIds));
    }

    [Fact]
    public async Task A_book_drawn_before_any_character_was_locked_keeps_its_look()
    {
        var images = new RecordingImageModel();
        await using var services = Services(database, images);
        await SeedAsync(services);
        await ChangeDefaultsAsync(services, d => d with { SampleAtGate1 = true });
        var id = await PrepareAsync(services); // the Gate 1 sample is drawn before Dishu is locked
        await LockedAsync(services, "Dishu", isBrand: true);

        var assets = await GenerateAsync(services, id);

        Assert.All(Drawings(images), r => Assert.Null(r.References));
        Assert.All(assets, a => Assert.Null(a.ReferenceCharacterIds));
    }

    [Fact]
    public async Task A_series_book_without_brand_heroes_uses_only_its_series_characters()
    {
        var images = new RecordingImageModel();
        await using var services = Services(database, images);
        await SeedAsync(services);
        await ChangeDefaultsAsync(services, d => d with { Heroes = "" });
        await LockedAsync(services, "Dishu", isBrand: true);
        var mira = await LockedAsync(services, "Mira", isBrand: false, series: "Mira's Garden");

        var assets = await GenerateAsync(services, await PrepareAsync(services, series: "Mira's Garden"));

        Assert.All(Drawings(images), r =>
        {
            Assert.Equal(1, r.ReferenceCount);
            Assert.Contains("picture 1 is Mira (full body)", r.Prompt);
            Assert.DoesNotContain("Dishu", r.Prompt);
        });
        Assert.All(assets, a => Assert.Equal(mira.Id.ToString(), a.ReferenceCharacterIds));
    }

    [Fact]
    public async Task The_settings_count_sets_the_pictures_per_page_and_the_cover_always_gets_one()
    {
        var images = new RecordingImageModel();
        await using var services = Services(database, images);
        await SeedAsync(services);
        await LockedAsync(services, "Dishu", isBrand: true);
        await LockedAsync(services, "Ruva", isBrand: true);

        await ChangeDefaultsAsync(services, d => d with { CharacterPicturesPerPage = 2 });
        await GenerateAsync(services, await PrepareAsync(services));
        Assert.All(Drawings(images), r =>
        {
            Assert.Equal(4, r.ReferenceCount);
            Assert.Contains("picture 2 is Dishu (front)", r.Prompt);
        });

        images.Requests.Clear();
        await ChangeDefaultsAsync(services, d => d with { CharacterPicturesPerPage = 0 });
        var assets = await GenerateAsync(services, await PrepareAsync(services));
        Assert.All(Drawings(images).Where(r => r.PromptKey == "colouring.line-art"), r => Assert.Null(r.References));
        Assert.Equal(2, Assert.Single(Drawings(images), r => r.PromptKey == "colouring.cover-art").ReferenceCount);
        Assert.All(assets, a => Assert.NotNull(a.ReferenceCharacterIds));
    }

    [Fact]
    public async Task The_gate_1_estimate_counts_the_reference_pictures()
    {
        var images = new RecordingImageModel();
        await using var services = Services(database, images);
        await SeedAsync(services);
        var id = await PrepareAsync(services);

        using var scope = services.Scope();
        var book = await services.Db(scope).Books.Include(b => b.Versions).ThenInclude(v => v.Pages).ThenInclude(p => p.Image).AsSplitQuery().FirstAsync(b => b.Id == id);
        Assert.Equal((0, 0), await services.Get<CharacterReferences>(scope).CountAsync(book));

        var estimator = services.Get<CostEstimator>(scope);
        var plain = estimator.EstimateBookInr(book);
        var withPictures = estimator.EstimateBookInr(book, referencesPerPage: 2, referencesOnCover: 2);
        var gateway = services.Get<AiGateway>(scope);
        // Every page with a 30% redraw allowance, plus the cover, each picture at $0.009.
        var expected = gateway.ToInr((book.PageCount * 1.3m + 1) * 2 * 0.009m);
        Assert.InRange(withPictures - plain, expected - 0.02m, expected + 0.02m);
    }

    [Fact]
    public async Task The_gate_1_count_matches_the_locked_characters()
    {
        var images = new RecordingImageModel();
        await using var services = Services(database, images);
        await SeedAsync(services);
        await LockedAsync(services, "Dishu", isBrand: true);
        await LockedAsync(services, "Ruva", isBrand: true);
        await LockedAsync(services, "Kiki", isBrand: true);

        using var scope = services.Scope();
        var id = (await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
            new NewIdea(BookType.Colouring, "Kites", "", "kites", "4-8", 4, null, null, HeroPresence: HeroPresence.EveryPage), "owner")).Id;
        var book = await services.Db(scope).Books.Include(b => b.Versions).ThenInclude(v => v.Pages).ThenInclude(p => p.Image).AsSplitQuery().FirstAsync(b => b.Id == id);
        Assert.Equal((3, 3), await services.Get<CharacterReferences>(scope).CountAsync(book));
    }

    [Fact]
    public async Task A_story_page_is_drawn_from_the_pictures_of_who_is_on_it()
    {
        var images = new RecordingImageModel();
        await using var services = Services(database, images);
        await SeedAsync(services);
        var dishu = await LockedAsync(services, "Dishu", isBrand: true);
        var ruva = await LockedAsync(services, "Ruva", isBrand: true);

        async Task<Guid> IdeaAsync()
        {
            using var scope = services.Scope();
            var book = await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
                new NewIdea(BookType.PictureStory, "Dishu and Ruva lose their kite", "", "Kites", "3-6", 12, null, null), "owner");
            await services.Get<StoryGenerator>(scope).PrepareIdeaAsync(book.Id, null);
            return book.Id;
        }

        var id = await IdeaAsync();
        using (var scope = services.Scope())
        {
            var version = (await TestBooks.LoadAsync(services, scope, id)).CurrentVersion!;
            Assert.Equal("Mittu", Assert.Single(version.VisualBible!.OwnCast).Name); // from the story plan
            version.Pages.Single(p => p.Number == 1).Subject = "Ruva hugs Mittu on the step";
            version.Pages.Single(p => p.Number == 2).Subject = "Dishu and Ruva wave from the gate";
            await services.Db(scope).SaveChangesAsync();
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(id, "owner", null);
        }

        foreach (var approve in new[] { false, true })
        {
            using var scope = services.Scope();
            if (approve)
            {
                await services.Get<BookWorkflow>(scope).ApproveStoryChartAsync(id, "owner");
            }

            await services.Get<StoryGenerator>(scope).GenerateAsync(id);
        }

        var chart = Assert.Single(images.Requests, r => r.PromptKey == "story.chart");
        Assert.Contains("Mittu: a small friendly parrot", chart.Prompt);
        var alone = Assert.Single(images.Requests, r => r.PromptKey == "story.picture" && r.Prompt.Contains("Ruva hugs Mittu"));
        Assert.Contains("picture 1 is Ruva (full body); picture 2 is Ruva (front)", alone.Prompt);
        Assert.Contains("Picture 3 is the story chart", alone.Prompt);
        Assert.Contains("this picture shows Ruva and Mittu, each once", alone.Prompt);
        Assert.Equal(3, alone.ReferenceCount);
        Assert.Contains("\nFeeling: happy.", alone.Prompt);
        Assert.Contains("\nTime of day: early morning.", alone.Prompt);
        Assert.Contains("\nView: a wide view", alone.Prompt);
        Assert.DoesNotContain("{", alone.Prompt);
        var both = Assert.Single(images.Requests, r => r.PromptKey == "story.picture" && r.Prompt.Contains("wave from the gate"));
        Assert.Contains("picture 1 is Dishu (full body); picture 2 is Ruva (full body)", both.Prompt);
        Assert.Equal(3, both.ReferenceCount); // the same number, so the same cost

        using (var scope = services.Scope())
        {
            var page = (await TestBooks.LoadAsync(services, scope, id)).CurrentVersion!.Pages.Single(p => p.Number == 1);
            Assert.Equal(["Ruva (full body)", "Ruva (front)", "story picture chart"], page.Image!.Generation!.Shown);
            // The whole cast stays recorded, so later pages keep the same character versions.
            Assert.Equal($"{dishu.Id},{ruva.Id}", page.Image.ReferenceCharacterIds);
        }
    }

    [Fact]
    public async Task A_new_look_keeps_the_storys_own_characters()
    {
        await using var services = Services(database, new RecordingImageModel());
        await SeedAsync(services);
        using var scope = services.Scope();
        var id = (await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
            new NewIdea(BookType.PictureStory, "Dishu and Ruva lose their kite", "", "Kites", "3-6", 12, null, null), "owner")).Id;
        await services.Get<StoryGenerator>(scope).PrepareIdeaAsync(id, null);
        await services.Get<ColouringGenerator>(scope).RedoVisualBibleAsync(id, "softer");

        using var after = services.Scope();
        var version = (await TestBooks.LoadAsync(services, after, id)).CurrentVersion!;
        Assert.Contains("softer", version.Notes);
        Assert.Equal([VisualBible.BrandHeroesName, "Mittu"], version.VisualBible!.Characters.Select(c => c.Name));
    }

    private sealed class RecordingVisionModel : IVisionModel
    {
        public List<VisionRequest> Requests { get; } = [];
        public string Provider => "fake";
        public string Model => "recording";
        public decimal EstimateCostUsd(VisionRequest request) => 0;

        public Task<VisionResult> ReviewAsync(VisionRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult(new VisionResult(true, "Fine", Model, new AiUsage()));
        }
    }

    [Fact]
    public async Task A_colouring_pages_check_sees_the_locked_characters_and_ignores_their_colours()
    {
        var vision = new RecordingVisionModel();
        await using var services = new TestServices(database, new() { ["Spending:ColouringBookLimitInr"] = "1000" }, s => s.AddScoped<IVisionModel>(_ => vision));
        await SeedAsync(services);
        await LockedAsync(services, "Dishu", isBrand: true);
        await GenerateAsync(services, await PrepareAsync(services));

        var checks = vision.Requests.Where(r => r.PromptKey == "colouring.vision-check").ToList();
        Assert.NotEmpty(checks);
        Assert.All(checks, r =>
        {
            Assert.NotEmpty(r.References!);
            Assert.Contains("picture 2 is Dishu", r.Question);
            Assert.Contains("compare only the hairstyle, face and clothes", r.Question);
            Assert.Equal(PictureIssues.ForLineArt, r.Issues);
        });
    }
}
