using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Settings;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Books;

/// <summary>Where Dishu and Ruva appear inside a book: every page, the cover and a few pages, or the cover only.
/// Pages without them are drawn and checked with no people; the cover always has them.</summary>
public sealed class HeroPresenceTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    // ---- Rules ----

    [Theory]
    [InlineData("nature", "Leaves, rivers and hills", HeroPresence.SomePages)]
    [InlineData("farm animals", "Animals on a farm", HeroPresence.SomePages)]
    [InlineData("Diwali", "Dishu and Ruva light lamps", HeroPresence.EveryPage)]
    [InlineData("a day at the beach", "Building sandcastles", HeroPresence.CoverOnly)] // no hint: the fallback
    public void The_suggestion_follows_the_theme(string theme, string idea, HeroPresence expected) =>
        Assert.Equal(expected, HeroPresenceRules.Suggest(theme, idea, fallback: HeroPresence.CoverOnly));

    [Theory]
    [InlineData(10, 2)]
    [InlineData(30, 6)]
    [InlineData(4, 2)]
    [InlineData(2, 2)]
    public void A_few_pages_means_about_one_in_five_and_at_least_two(int pages, int expected) =>
        Assert.Equal(expected, HeroPresenceRules.SomePagesCount(pages));

    [Fact]
    public void A_few_pages_always_includes_the_first_and_last_page()
    {
        var flags = HeroPresenceRules.Assign(HeroPresence.SomePages, 30);
        Assert.Equal(30, flags.Count);
        Assert.True(flags[0]);
        Assert.True(flags[^1]);
        Assert.Equal(6, flags.Count(f => f));
    }

    [Fact]
    public void Every_page_and_cover_only_ignore_the_planners_choices()
    {
        bool?[] planned = [true, false, false, true];
        Assert.All(HeroPresenceRules.Assign(HeroPresence.EveryPage, 4, planned), Assert.True);
        Assert.All(HeroPresenceRules.Assign(HeroPresence.CoverOnly, 4, planned), Assert.False);
    }

    [Fact]
    public void Sensible_planner_choices_are_kept_and_others_are_replaced()
    {
        bool?[] sensible = [true, false, false, true, false, false, false, false, false, true];
        Assert.Equal(sensible.Select(f => f!.Value), HeroPresenceRules.Assign(HeroPresence.SomePages, 10, sensible));

        // The heroes on every page is not "a few pages": spread evenly instead.
        var tooMany = Enumerable.Repeat<bool?>(true, 10).ToList();
        Assert.Equal(HeroPresenceRules.Spread(10, 2), HeroPresenceRules.Assign(HeroPresence.SomePages, 10, tooMany));

        // Missing flags, or a last page without the heroes, also fall back.
        bool?[] missing = [true, null, false, true];
        Assert.Equal(HeroPresenceRules.Spread(4, 2), HeroPresenceRules.Assign(HeroPresence.SomePages, 4, missing));
    }

    [Fact]
    public void The_page_list_reads_each_pages_hero_flag()
    {
        var plan = ColouringGenerator.ParsePageList(
            """{"pages": [{"subject": "Dishu waves hello", "withHeroes": true}, {"subject": "a big oak tree", "withHeroes": false}, {"subject": "a river"}]}""", 3);
        Assert.Equal([true, false, null], plan.Pages.Select(p => p.WithHeroes));
    }

    [Fact]
    public void A_page_copy_keeps_its_hero_flag() =>
        Assert.False(new Page { Number = 1, Subject = "a tree", WithHeroes = false }.Copy().WithHeroes);

    // ---- Drawing and checks ----

    private sealed class RecordingModels : IImageModel, IVisionModel
    {
        private readonly FakeImageModel fake = new();
        private readonly FakeVisionModel vision = new();

        public string Provider => "fake";

        public string Model => "recording";

        public List<ImageRequest> Images { get; } = [];

        public List<VisionRequest> Checks { get; } = [];

        public decimal EstimateCostUsd(ImageRequest request) => 0m;

        public decimal EstimateCostUsd(VisionRequest request) => 0m;

        public Task<ImageResult> GenerateAsync(ImageRequest request, CancellationToken cancellationToken = default)
        {
            lock (Images)
            {
                Images.Add(request);
            }

            return fake.GenerateAsync(request, cancellationToken);
        }

        public Task<VisionResult> ReviewAsync(VisionRequest request, CancellationToken cancellationToken = default)
        {
            lock (Checks)
            {
                Checks.Add(request);
            }

            return vision.ReviewAsync(request, cancellationToken);
        }
    }

    private static TestServices Services(TestDatabase database, RecordingModels models) =>
        new(database, configure: s =>
        {
            s.AddScoped<IImageModel>(_ => models);
            s.AddScoped<IVisionModel>(_ => models);
        });

    private static async Task<Guid> PrepareAsync(TestServices services, HeroPresence? presence)
    {
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();
        var id = (await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
            new NewIdea(BookType.Colouring, "Leaves and rivers", "", "nature", "4-8", 10, null, null, HeroPresence: presence), "owner")).Id;
        await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(id, null);
        return id;
    }

    private static async Task GenerateAsync(TestServices services, Guid id)
    {
        using var scope = services.Scope();
        await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(id, "owner", null);
        await services.Get<ColouringGenerator>(scope).GenerateAsync(id);
    }

    private static async Task<Book> BookAsync(TestServices services, Guid id)
    {
        using var scope = services.Scope();
        return await services.Db(scope).Books.Include(b => b.Versions).ThenInclude(v => v.Pages).AsSplitQuery().FirstAsync(b => b.Id == id);
    }

    [Fact]
    public async Task A_nature_book_gets_the_heroes_on_a_few_pages_by_default()
    {
        var models = new RecordingModels();
        await using var services = Services(database, models);
        var book = await BookAsync(services, await PrepareAsync(services, presence: null));

        Assert.Equal(HeroPresence.SomePages, book.HeroPresence);
        var flags = book.CurrentVersion!.Pages.OrderBy(p => p.Number).Select(p => p.WithHeroes).ToList();
        Assert.Equal(HeroPresenceRules.Spread(10, 2), flags);
    }

    [Fact]
    public async Task Pages_without_the_heroes_are_drawn_and_checked_with_no_people_and_the_cover_keeps_them()
    {
        var models = new RecordingModels();
        await using var services = Services(database, models);
        var id = await PrepareAsync(services, HeroPresence.SomePages);
        await GenerateAsync(services, id);

        var pages = models.Images.Where(r => r.PromptKey == "colouring.line-art").ToList();
        Assert.Equal(10, pages.Count);
        var withHeroes = pages.Where(r => r.Prompt.Contains("Dishu", StringComparison.Ordinal)).ToList();
        var themeOnly = pages.Where(r => r.Prompt.Contains(HeroPresenceRules.NoPeopleLine, StringComparison.Ordinal)).ToList();
        Assert.Equal(2, withHeroes.Count);
        Assert.Equal(8, themeOnly.Count);
        Assert.All(themeOnly, r =>
        {
            Assert.DoesNotContain("Dishu", r.Prompt);
            Assert.DoesNotContain("Ruva", r.Prompt);
            Assert.Null(r.References);
            Assert.DoesNotContain("{{", r.Prompt);
        });

        var cover = Assert.Single(models.Images, r => r.PromptKey == "colouring.cover-art");
        Assert.Contains("Dishu", cover.Prompt);

        var checks = models.Checks.Where(c => c.PromptKey == "colouring.vision-check").ToList();
        Assert.Equal(8, checks.Count(c => c.Question.Contains(HeroPresenceRules.NoPeopleRule, StringComparison.Ordinal)));
        Assert.All(checks, c => Assert.DoesNotContain("{{", c.Question));
    }

    [Fact]
    public async Task Every_page_books_are_drawn_with_the_heroes_on_every_page()
    {
        var models = new RecordingModels();
        await using var services = Services(database, models);
        await GenerateAsync(services, await PrepareAsync(services, HeroPresence.EveryPage));

        var pages = models.Images.Where(r => r.PromptKey == "colouring.line-art").ToList();
        Assert.Equal(10, pages.Count);
        Assert.All(pages, r =>
        {
            Assert.Contains("Dishu", r.Prompt);
            Assert.DoesNotContain(HeroPresenceRules.NoPeopleLine, r.Prompt);
        });
        Assert.All(models.Checks, c => Assert.DoesNotContain(HeroPresenceRules.NoPeopleRule, c.Question));
    }

    [Fact]
    public async Task The_page_planner_is_told_where_the_heroes_go()
    {
        var text = new RecordingTextModel();
        await using var services = new TestServices(database, configure: s => s.AddScoped<ITextModel>(_ => text));
        await PrepareAsync(services, HeroPresence.CoverOnly);

        var plan = Assert.Single(text.Requests, r => r.PromptKey == "colouring.page-list");
        Assert.Contains(HeroPresenceRules.PlanText(HeroPresence.CoverOnly, 10), plan.Prompt);
        Assert.Contains("withHeroes", plan.Prompt);
        Assert.DoesNotContain("{{", plan.Prompt);
    }

    private sealed class RecordingTextModel : ITextModel
    {
        private readonly FakeTextModel fake = new();

        public string Provider => "fake";

        public string Model => "recording";

        public List<TextRequest> Requests { get; } = [];

        public decimal EstimateCostUsd(TextRequest request) => 0m;

        public Task<TextResult> CompleteAsync(TextRequest request, CancellationToken cancellationToken = default)
        {
            lock (Requests)
            {
                Requests.Add(request);
            }

            return fake.CompleteAsync(request, cancellationToken);
        }
    }

    // ---- Gate 1 ----

    [Fact]
    public async Task At_gate_1_the_owner_can_change_the_choice_and_single_pages_in_new_versions()
    {
        var models = new RecordingModels();
        await using var services = Services(database, models);
        var id = await PrepareAsync(services, HeroPresence.SomePages);
        var first = (await BookAsync(services, id)).CurrentVersion!.Number;

        using (var scope = services.Scope())
        {
            await services.Get<BookWorkflow>(scope).SetHeroPresenceAsync(id, HeroPresence.CoverOnly, "owner");
        }

        var book = await BookAsync(services, id);
        Assert.Equal(HeroPresence.CoverOnly, book.HeroPresence);
        Assert.Equal(first + 1, book.CurrentVersion!.Number);
        Assert.All(book.CurrentVersion.Pages, p => Assert.False(p.WithHeroes));
        // The old version is never overwritten.
        Assert.Equal(2, book.Versions.Single(v => v.Number == first).Pages.Count(p => p.WithHeroes));

        using (var scope = services.Scope())
        {
            await services.Get<BookWorkflow>(scope).ToggleHeroesAsync(id, 3, "owner");
        }

        book = await BookAsync(services, id);
        Assert.Equal(first + 2, book.CurrentVersion!.Number);
        Assert.Equal([3], book.CurrentVersion.Pages.Where(p => p.WithHeroes).Select(p => p.Number));

        using (var scope = services.Scope())
        {
            var edits = await services.Db(scope).HumanEdits.Where(e => e.BookId == id && e.Field == "Heroes").ToListAsync();
            Assert.Equal(2, edits.Count);
        }
    }

    [Fact]
    public async Task The_choice_can_not_change_after_gate_1()
    {
        var models = new RecordingModels();
        await using var services = Services(database, models);
        var id = await PrepareAsync(services, HeroPresence.SomePages);
        await GenerateAsync(services, id);

        using var scope = services.Scope();
        await Assert.ThrowsAsync<InvalidOperationException>(() => services.Get<BookWorkflow>(scope).SetHeroPresenceAsync(id, HeroPresence.EveryPage, "owner"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => services.Get<BookWorkflow>(scope).ToggleHeroesAsync(id, 1, "owner"));
    }

    [Fact]
    public async Task The_settings_default_is_used_when_the_theme_gives_no_hint()
    {
        var models = new RecordingModels();
        await using var services = Services(database, models);
        using var scope = services.Scope();
        var store = services.Get<BookDefaultsStore>(scope);
        Assert.Null(await store.SaveAsync((await store.GetAsync()) with { DefaultHeroPresence = HeroPresence.EveryPage }));

        var book = await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
            new NewIdea(BookType.Colouring, "A happy birthday party", "", "birthday", "4-8", 10, null, null), "owner");
        Assert.Equal(HeroPresence.EveryPage, book.HeroPresence);
    }
}
