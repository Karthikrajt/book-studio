using BookStudio.Core.Activities;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Layout;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Activities;

/// <summary>Activity books (Phase 21) through the gates with fake AI: only picture activities and the sticker sheet
/// are paid, every puzzle is made and proved by the app, and the answers are printed at the back.</summary>
public sealed class ActivityBookTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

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

    private static TestServices Services(TestDatabase database, Recording models) => new(database, configure: s =>
    {
        s.AddScoped<IImageModel>(_ => models);
        s.AddScoped<IVisionModel>(_ => models);
        s.AddScoped<ITextModel>(_ => models);
    });

    [Fact]
    public async Task A_mixed_activity_book_is_planned_made_checked_and_laid_out_with_answers()
    {
        var models = new Recording();
        await using var services = Services(database, models);
        Guid id;
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SeedAsync();
            var book = await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
                new NewIdea(BookType.Activity, "Rainy day puzzles", "", "Rainy day", "4-6", 12, null, null), "owner");
            id = book.Id;
            Assert.Null(book.StoryKind);
            await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(id, null);
        }

        // Gate 1: the plan, no pictures yet.
        Assert.Empty(models.Images);
        var plan = Assert.Single(models.Texts, r => r.PromptKey == "activity.page-list");
        Assert.DoesNotContain("{{", plan.Prompt);
        Assert.Contains("1: ", plan.Prompt);
        int paid;
        using (var scope = services.Scope())
        {
            var book = await services.Db(scope).Books.Include(b => b.Versions).ThenInclude(v => v.Pages).FirstAsync(b => b.Id == id);
            var pages = book.CurrentVersion!.Pages;
            Assert.Equal(12, pages.Count);
            var specs = pages.Select(p => ActivitySpec.Parse(p.Text)).ToList();
            Assert.All(specs, Assert.NotNull);
            paid = specs.Count(s => ActivityRules.NeedsPicture(s!.Kind));
            Assert.InRange(paid, 1, (int)(12 * ActivityRules.MaxPaidShare));
            Assert.All(pages, p => Assert.False(string.IsNullOrWhiteSpace(p.Fact))); // the instruction
            Assert.All(pages.Where(p => !ActivityRules.NeedsPicture(ActivitySpec.Parse(p.Text)!.Kind)), p => Assert.False(p.WithHeroes));

            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(id, "owner", null);
            await services.Get<ColouringGenerator>(scope).GenerateAsync(id);
        }

        // One sticker sheet, one drawing per picture page (plus any automatic redraw), no colouring pages.
        Assert.Single(models.Images, r => r.PromptKey == "activity.sticker-sheet");
        Assert.InRange(models.Images.Count(r => r.PromptKey == "activity.picture"), paid, paid * 2);
        Assert.DoesNotContain(models.Images, r => r.PromptKey is "colouring.line-art" or "howtodraw.steps");
        Assert.All(models.Images, r => Assert.DoesNotContain("{{", r.Prompt));
        // App-made pages need no vision check: only the picture pages and the sticker sheet are checked.
        var pictureChecks = models.Checks.Count(c => c.PromptKey == "activity.vision-check");
        Assert.InRange(pictureChecks, paid + 1, paid * 2 + 2);

        using (var scope = services.Scope())
        {
            var book = await services.Db(scope).Books.Include(b => b.Versions).ThenInclude(v => v.Pages).FirstAsync(b => b.Id == id);
            Assert.Equal(BookStatus.DraftReady, book.Status);
            var version = book.CurrentVersion!;
            Assert.All(version.Pages, p => Assert.NotNull(p.ImageAssetId));
            Assert.All(version.Pages, p => Assert.Contains(p.Checks, c => c.Name == "Puzzle works"));
            var free = version.Pages.Where(p => !ActivityRules.NeedsPicture(ActivitySpec.Parse(p.Text)!.Kind)).ToList();
            Assert.All(free, p => Assert.True(p.Checks.Single(c => c.Name == "Puzzle works").Passed, ActivitySpec.Parse(p.Text)!.Proof));
            Assert.All(free, p => Assert.Equal(0, p.RedoCount));

            var answerPages = ActivityRules.AnswerPages(version.Pages);
            Assert.True(answerPages > 0);
            var interior = PdfInspector.Read(await File.ReadAllBytesAsync(Path.Combine(services.FilesRoot, version.InteriorPdfPath!)));
            Assert.Equal(PrintSpec.InteriorPages(version.Pages.Count, blankBacks: true, answerPages), interior.PageCount);
            var printChecks = await services.Get<PrintChecker>(scope).CheckAsync(version, default, BookType.Activity);
            Assert.All(printChecks.Where(c => c.Name.Contains("page count", StringComparison.OrdinalIgnoreCase) || c.Name.StartsWith("Cover size", StringComparison.Ordinal) || c.Name == "Cover: cover size"), c => Assert.True(c.Passed, c.Detail));
            Assert.True(File.Exists(Path.Combine(services.FilesRoot, version.PrintablePdfPath!)));
            if (Environment.GetEnvironmentVariable("ACTIVITY_PREVIEW") is { Length: > 0 } folder)
            {
                File.Copy(Path.Combine(services.FilesRoot, version.InteriorPdfPath!), Path.Combine(folder, "interior.pdf"), true);
            }
        }

        // Gate 2: a new puzzle on an app-made page is free: a new version and picture, no AI call.
        var calls = models.Images.Count + models.Checks.Count + models.Texts.Count;
        using (var scope = services.Scope())
        {
            var book = await services.Db(scope).Books.Include(b => b.Versions).ThenInclude(v => v.Pages).FirstAsync(b => b.Id == id);
            var page = book.CurrentVersion!.Pages.OrderBy(p => p.Number).First(p => !ActivityRules.NeedsPicture(ActivitySpec.Parse(p.Text)!.Kind));
            var (number, before, seed, versionNumber) = (page.Number, page.ImageAssetId, ActivitySpec.Parse(page.Text)!.Seed, book.CurrentVersion.Number);
            await services.Get<DraftEditor>(scope).NewPuzzleAsync(id, number, "owner", 5);

            var after = await services.Db(scope).Books.AsNoTracking().Include(b => b.Versions).ThenInclude(v => v.Pages).FirstAsync(b => b.Id == id);
            var changed = after.CurrentVersion!.Pages.Single(p => p.Number == number);
            Assert.Equal(versionNumber + 1, after.CurrentVersion.Number);
            Assert.NotEqual(before, changed.ImageAssetId);
            Assert.NotEqual(seed, ActivitySpec.Parse(changed.Text)!.Seed);
            Assert.True(changed.Checks.Single(c => c.Name == "Puzzle works").Passed);
            Assert.Contains(after.CurrentVersion.Pages, p => p.Number == number);
        }

        Assert.Equal(calls, models.Images.Count + models.Checks.Count + models.Texts.Count);
    }

    [Fact]
    public async Task A_book_of_only_mazes_draws_no_page_pictures()
    {
        var models = new Recording();
        await using var services = Services(database, models);
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();
        var book = await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
            new NewIdea(BookType.Activity, "Space mazes", "", "Space", "5-7", 10, null, null, StoryKind: "Maze"), "owner");
        Assert.Equal("Maze", book.StoryKind);
        await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(book.Id, null);
        await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(book.Id, "owner", null);
        await services.Get<ColouringGenerator>(scope).GenerateAsync(book.Id);

        Assert.DoesNotContain(models.Images, r => r.PromptKey == "activity.picture");
        Assert.Single(models.Images, r => r.PromptKey == "activity.sticker-sheet");
        var done = await services.Db(scope).Books.AsNoTracking().Include(b => b.Versions).ThenInclude(v => v.Pages).FirstAsync(b => b.Id == book.Id);
        Assert.Equal(BookStatus.DraftReady, done.Status);
        Assert.All(done.CurrentVersion!.Pages, p => Assert.Equal(ActivityKind.Maze, ActivitySpec.Parse(p.Text)!.Kind));
        Assert.Equal(2, ActivityRules.AnswerPages(done.CurrentVersion.Pages));
    }

    [Fact]
    public async Task The_estimate_counts_only_picture_pages()
    {
        await using var services = new TestServices(database, new() { ["Ai:FakeCostUsd"] = "0.05" });
        using var scope = services.Scope();
        var estimator = services.Get<CostEstimator>(scope);
        var free = estimator.EstimateActivityInr(0);
        var twelve = estimator.EstimateActivityInr(12);
        Assert.True(free > 0);
        // Each picture page adds one drawing and one check, with the 30% redraw allowance; nothing else changes.
        Assert.Equal(estimator.EstimateActivityInr(1) - free, (twelve - free) / 12, 2);
    }
}
