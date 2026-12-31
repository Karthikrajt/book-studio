using BookStudio.Core.Activities;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Layout;
using BookStudio.Infrastructure.Listings;
using BookStudio.Infrastructure.Planning;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Settings;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Activities;

/// <summary>Learning books (Phase 55) through the gates with fake AI: only the sheets of small pictures and the cover are paid, every
/// picture is checked against its word, and one can be drawn again for all its pages.</summary>
public sealed class LearningBookTests : IAsyncLifetime
{
    private const string AllParts = "Learning:letters,numbers,words";

    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    /// <summary>The fakes, with the verdict of each picture check chosen by the test.</summary>
    private sealed class Models : IImageModel, IVisionModel
    {
        private readonly FakeImageModel images = new();
        private readonly FakeVisionModel vision = new();

        public string Provider => "fake";
        public string Model => "recording";
        public List<ImageRequest> Images { get; } = [];
        public List<VisionRequest> Checks { get; } = [];

        /// <summary>The faults of a sheet or picture check, by its number (from 0). None: it passes.</summary>
        public Func<int, VisionRequest, string[]> Faults { get; set; } = (_, _) => [];

        public decimal EstimateCostUsd(ImageRequest request) => 0m;
        public decimal EstimateCostUsd(VisionRequest request) => 0m;

        public Task<ImageResult> GenerateAsync(ImageRequest request, CancellationToken cancellationToken = default)
        {
            Images.Add(request);
            return images.GenerateAsync(request, cancellationToken);
        }

        public Task<VisionResult> ReviewAsync(VisionRequest request, CancellationToken cancellationToken = default)
        {
            if (request.PromptKey != "learning.sheet-check")
            {
                return vision.ReviewAsync(request, cancellationToken);
            }

            Checks.Add(request);
            var faults = Faults(Checks.Count - 1, request);
            return Task.FromResult(new VisionResult(faults.Length == 0, faults.Length == 0 ? "" : "It looks like something else.", Model, new AiUsage(0, 0, 0, 0m), faults));
        }

        public int Drawn(string key) => Images.Count(r => r.PromptKey == key);
    }

    private static TestServices Services(TestDatabase database, Models models) => new(database, configure: s =>
    {
        s.AddScoped<IImageModel>(_ => models);
        s.AddScoped<IVisionModel>(_ => models);
    });

    private static async Task<Guid> MakeAsync(TestServices services, string kind, bool generate = true)
    {
        Guid id;
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SeedAsync();
            var book = await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
                new NewIdea(BookType.Activity, "Learn to write on the farm", "", "Farm", "3-5", 10, null, null, Language: "Tamil", StoryKind: kind), "owner");
            id = book.Id;
            await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(id, null);
        }

        if (generate)
        {
            await GenerateAsync(services, id);
        }

        return id;
    }

    private static async Task GenerateAsync(TestServices services, Guid id)
    {
        using var scope = services.Scope();
        await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(id, "owner", null);
        await services.Get<ColouringGenerator>(scope).GenerateAsync(id);
    }

    private static async Task<Book> LoadAsync(TestServices services, Guid id)
    {
        using var scope = services.Scope();
        return await services.Db(scope).Books.AsNoTracking().Include(b => b.Listings).Include(b => b.Versions).ThenInclude(v => v.Pages).AsSplitQuery().FirstAsync(b => b.Id == id);
    }

    private static List<Page> PagesWith(Book book, string word) => [.. book.CurrentVersion!.Pages.Where(p => DraftEditor.SmallPictureWords(book.CurrentVersion, p).Contains(word)).OrderBy(p => p.Number)];

    [Fact]
    public async Task A_whole_learning_book_goes_through_the_gates_with_three_sheets_and_a_cover()
    {
        var models = new Models();
        await using var services = Services(database, models);
        var id = await MakeAsync(services, AllParts, generate: false);

        // Gate 1: every page is planned and no picture is paid for.
        var book = await LoadAsync(services, id);
        Assert.Empty(models.Images);
        Assert.Equal((100, "English", HeroPresence.CoverOnly, "Learning book"), (book.PageCount, book.Language, book.HeroPresence, book.TypeLabel));
        Assert.Equal(100, book.CurrentVersion!.Pages.Count);
        Assert.All(book.CurrentVersion.Pages, p => Assert.False(p.Flagged, string.Join("; ", p.Checks.Where(c => !c.Passed).Select(c => $"{p.Number} {p.Subject}: {c.Detail}"))));
        // "hen house" breaks the rules, so B gets the app's own word.
        Assert.Equal(["B is for Bee", "b is for bee"], PagesWith(book, "bee").Take(2).Select(p => p.Name));

        await GenerateAsync(services, id);
        Assert.Equal((3, 0, 1), (models.Drawn("activity.sticker-sheet"), models.Drawn("learning.picture"), models.Images.Count(r => r.PromptKey == "colouring.cover-art")));
        Assert.Equal(3, models.Checks.Count);
        Assert.All(models.Images, r => Assert.DoesNotContain("{{", r.Prompt));
        Assert.All(models.Checks, r => Assert.DoesNotContain("{{", r.Question));
        Assert.Contains("1 apple, 2 bee, 3 cat", models.Checks[0].Question);
        book = await LoadAsync(services, id);
        var version = book.CurrentVersion!;
        Assert.Equal(BookStatus.DraftReady, book.Status);
        Assert.All(version.Pages, p => Assert.False(p.Flagged, string.Join("; ", p.Checks.Where(c => !c.Passed).Select(c => $"{p.Number}: {c.Detail}"))));

        // Printed on both sides in one KDP price step, with a cover that fits (the spine too).
        var file = Path.Combine(services.FilesRoot, version.InteriorPdfPath!);
        Assert.Equal(LearningRules.PrintedPages(LearningParts.All), PdfInspector.Read(await File.ReadAllBytesAsync(file)).PageCount);
        using (var scope = services.Scope())
        {
            var print = await services.Get<PrintChecker>(scope).CheckAsync(version, default, book.Type, book.StoryKind);
            Assert.All(print.Where(c => c.Name.Contains("page count", StringComparison.OrdinalIgnoreCase) || c.Name.StartsWith("Cover size", StringComparison.Ordinal) || c.Name == "Cover: cover size"), c => Assert.True(c.Passed, c.Detail));
            await services.Get<BookWorkflow>(scope).ApproveDraftAsync(id, "owner", null);
        }

        // Gate 3: its own price, and AI disclosure as for every book.
        using (var scope = services.Scope())
        {
            await services.Get<ListingBuilder>(scope).BuildAsync(id);
        }

        book = await LoadAsync(services, id);
        Assert.Equal(BookStatus.ListingReady, book.Status);
        var kdp = Assert.Single(book.Listings, l => l.Store == Store.Kdp);
        Assert.Equal(9.99m, kdp.Price);
        Assert.False(string.IsNullOrWhiteSpace(kdp.AiDisclosure.Statement));
        using (var scope = services.Scope())
        {
            await services.Get<BookWorkflow>(scope).ApproveListingAsync(id, "owner", null);
        }

        book = await LoadAsync(services, id);
        Assert.Contains(book.Status, new[] { BookStatus.ListingApproved, BookStatus.Queued });
    }

    [Fact]
    public async Task A_wrong_picture_gets_one_more_sheet_then_flags_its_pages_until_it_is_drawn_again()
    {
        var models = new Models();
        await using var services = Services(database, models);
        var id = await MakeAsync(services, "Learning:numbers", generate: false);
        var book = await LoadAsync(services, id);
        var words = ColouringGenerator.StickerNames(book.CurrentVersion!);
        var twice = words.Where(w => PagesWith(book, w).Count == 2).ToList();
        var (word, first, second) = (twice[0], words.IndexOf(twice[1]) + 1, words.IndexOf(twice[2]) + 1);
        models.Faults = (n, _) => n < 2 ? [$"picture-{(n == 0 ? first : second)}", $"picture-{words.IndexOf(word) + 1}"] : [];
        await GenerateAsync(services, id);

        // Two of the words are each right on one of the two sheets. Only one is wrong on both.
        Assert.Equal(2, models.Drawn("activity.sticker-sheet"));
        book = await LoadAsync(services, id);
        Assert.Equal(BookStatus.DraftReady, book.Status);
        var pages = PagesWith(book, word);
        Assert.Equal(pages.Select(p => p.Number), book.CurrentVersion!.Pages.Where(p => p.Flagged).Select(p => p.Number).Order());
        Assert.Contains($"\"{word}\"", pages[0].Checks.Single(c => !c.Passed).Detail);
        Assert.True(pages[0].Checks.Single(c => !c.Passed).CanOverride);

        // The owner asks for a new one on both pages: one paid picture, which goes on both.
        var before = book.CurrentVersion.Pages.ToDictionary(p => p.Number, p => p.ImageAssetId);
        using (var scope = services.Scope())
        {
            var editor = services.Get<DraftEditor>(scope);
            await Assert.ThrowsAsync<InvalidOperationException>(() => editor.RedrawSmallPictureAsync(id, pages[0].Number, "no such word", "", true, "owner", 1));
            await editor.RedrawSmallPictureAsync(id, pages[1].Number, word, "make it rounder", false, "owner", 1);
            await editor.RedrawSmallPictureAsync(id, pages[0].Number, word, "make it rounder", true, "owner", 1);
        }

        using (var scope = services.Scope())
        {
            await services.Get<ColouringGenerator>(scope).RedoPagesAsync(id);
        }

        var drawn = Assert.Single(models.Images, r => r.PromptKey == "learning.picture");
        Assert.Contains("make it rounder", drawn.Prompt);
        Assert.Contains(word, drawn.Prompt);
        book = await LoadAsync(services, id);
        var after = book.CurrentVersion!.Pages.ToDictionary(p => p.Number);
        Assert.DoesNotContain(after.Values, p => p.Flagged || p.RedoRequested);
        Assert.Equal(pages.Select(p => p.Number), after.Values.Where(p => p.ImageAssetId != before[p.Number]).Select(p => p.Number).Order());
        Assert.Equal(1, after.Values.Sum(p => p.RedoCount));

        // The owner's own picture costs nothing. A locked page keeps the old one, and the owner is told.
        var paid = models.Images.Count + models.Checks.Count;
        var mine = await new FakeImageModel().GenerateAsync(new ImageRequest("x", "my own picture", 600, 600));
        using (var scope = services.Scope())
        {
            var editor = services.Get<DraftEditor>(scope);
            await editor.LockPagesAsync(id, [pages[1].Number], true);
            Assert.Contains($"Page {pages[1].Number} is locked", await editor.ReplaceSmallPictureAsync(id, pages[0].Number, word, mine.Png, "owner", 1));
        }

        Assert.Equal(paid, models.Images.Count + models.Checks.Count);
        var last = (await LoadAsync(services, id)).CurrentVersion!.Pages.ToDictionary(p => p.Number);
        Assert.NotEqual(after[pages[0].Number].ImageAssetId, last[pages[0].Number].ImageAssetId);
        Assert.Equal(after[pages[1].Number].ImageAssetId, last[pages[1].Number].ImageAssetId);
    }

    [Fact]
    public async Task An_unsafe_picture_blocks_Gate_2_and_is_never_used_where_any_picture_would_do()
    {
        var models = new Models { Faults = (_, _) => ["picture-4", "safety"] };
        await using var services = Services(database, models);
        var id = await MakeAsync(services, "Learning:numbers");
        Assert.Equal(2, models.Drawn("activity.sticker-sheet"));
        var book = await LoadAsync(services, id);
        var flagged = book.CurrentVersion!.Pages.Where(p => p.Flagged).ToList();
        Assert.NotEmpty(flagged);
        Assert.All(flagged, p => Assert.Equal(ActivityKind.TraceNumber, ActivitySpec.Parse(p.Text)!.Kind));
        Assert.All(flagged, p => Assert.False(p.Checks.Single(c => !c.Passed).CanOverride));
        using (var scope = services.Scope())
        {
            await Assert.ThrowsAnyAsync<InvalidOperationException>(() => services.Get<BookWorkflow>(scope).ApproveDraftAsync(id, "owner", null));
        }
    }

    [Fact]
    public async Task A_learning_book_needs_a_part_and_has_its_own_price_pages_words_and_estimate()
    {
        await using var services = new TestServices(database, new() { ["Ai:FakeCostUsd"] = "0.05" });
        using var scope = services.Scope();
        await Assert.ThrowsAsync<InvalidOperationException>(() => services.Get<BookWorkflow>(scope).CreateIdeaAsync(
            new NewIdea(BookType.Activity, "Learn", "", "Farm", "3-5", 10, null, null, StoryKind: "Learning:"), "owner"));

        var estimator = services.Get<CostEstimator>(scope);
        var learning = new Book { Type = BookType.Activity, StoryKind = AllParts, PageCount = 100 };
        var numbers = new Book { Type = BookType.Activity, StoryKind = "Learning:numbers", PageCount = 30 };
        Assert.Equal(estimator.EstimateActivityInr(0), estimator.EstimateInr(numbers, 0));
        Assert.True(estimator.EstimateInr(learning, 0) > estimator.EstimateInr(numbers, 0));
        Assert.True(estimator.EstimateInr(learning, 0) < estimator.EstimateInr(new Book { Type = BookType.Activity, PageCount = 80 }, 0));

        var profit = services.Get<ProfitCalculator>(scope);
        Assert.Equal(9.99m, (await profit.ForTypeAsync(BookType.Activity, 100, AllParts)).First(p => p.Store == Store.Kdp).PriceUsd);
        Assert.Equal(6.99m, (await profit.ForTypeAsync(BookType.Activity, 30)).First(p => p.Store == Store.Kdp).PriceUsd);

        var texts = new BookTexts();
        Assert.Equal(texts.LearningCoverLabel, texts.For(learning).CoverLabel);
        Assert.Equal(texts.ActivityCoverLabel, texts.For(new Book { Type = BookType.Activity }).CoverLabel);
        Assert.Equal(texts.CoverLabel, texts.For(new Book()).CoverLabel);
    }
}
