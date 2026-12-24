using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Comics;
using BookStudio.Core.Money;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Characters;
using BookStudio.Infrastructure.Jobs;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Settings;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Books;

/// <summary>The picture test (Phase 25, step 1): fixed scripts, drawn with the normal drawing code, never publishable,
/// within its own cap, and able to go on after a stop without paying twice.</summary>
public sealed class PictureTestTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    private sealed class CountingImageModel(decimal price = 0.01m) : IImageModel
    {
        private readonly FakeImageModel fake = new(price);
        public List<ImageRequest> Requests { get; } = [];
        public int? FailAfter { get; set; }
        public string Provider => "fake";
        public string Model => "counting";
        public decimal EstimateCostUsd(ImageRequest request) => price;

        public Task<ImageResult> GenerateAsync(ImageRequest request, CancellationToken cancellationToken = default)
        {
            if (Requests.Count >= FailAfter)
            {
                throw new AiServiceException("The service said no.");
            }

            Requests.Add(request);
            return fake.GenerateAsync(request, cancellationToken);
        }
    }

    private async Task<TestServices> ServicesAsync(CountingImageModel images, bool locked = true)
    {
        var services = new TestServices(database, configure: s => s.AddScoped<IImageModel>(_ => images));
        await Step(services, sp => sp.GetRequiredService<PromptLibrary>().SeedAsync());
        if (locked)
        {
            await Step(services, async sp =>
            {
                var studio = sp.GetRequiredService<CharacterStudio>();
                foreach (var (name, description) in CharacterStudio.BrandStarters)
                {
                    var character = await studio.AddAsync(name, description, isBrand: true, null);
                    await studio.MakePicturesAsync(character.Id);
                    await studio.ApproveAsync(character.Id, "owner");
                }
            });
            images.Requests.Clear();
        }

        return services;
    }

    private static async Task Step(TestServices services, Func<IServiceProvider, Task> action)
    {
        using var scope = services.Scope();
        await action(scope.ServiceProvider);
    }

    private static Task StartAsync(TestServices services) => Step(services, sp => sp.GetRequiredService<PictureTest>().StartAsync(PictureTest.After));

    private static async Task RunJobsAsync(TestServices services)
    {
        var queued = services.Jobs.Queued.ToList();
        services.Jobs.Queued.Clear();
        foreach (var job in queued)
        {
            Assert.Equal(nameof(BookJobs.DrawPictureTest), job.Method.Name);
            await Step(services, sp => sp.GetRequiredService<BookJobs>().DrawPictureTest((Guid)job.Args[0], CancellationToken.None));
        }
    }

    private static async Task<List<Book>> BooksAsync(TestServices services)
    {
        using var scope = services.Scope();
        return await services.Get<PictureTest>(scope).BooksAsync(PictureTest.After);
    }

    [Fact]
    public void The_scripts_are_complete_and_safe()
    {
        Assert.Equal(["animal", "fantasy", "superhero", "mystery", "how-to-draw"], PictureTestScripts.All.Select(s => s.Key));
        var safety = new ContentSafety();
        foreach (var script in PictureTestScripts.All)
        {
            Assert.Equal(4, script.Pages.Count);
            Assert.Empty(safety.Check(script.Look.AllText() + " " + string.Join(" ", script.Cast.Select(c => c.Look))));
            foreach (var page in script.Pages)
            {
                Assert.Empty(safety.Check($"{page.Scene} {page.Text} {page.Comic?.Scenes()} {page.Comic?.PlainText()}"));
                Assert.True((page.Comic?.Scenes() ?? page.Scene).Length <= 500);
                if (page.Comic is { } comic)
                {
                    Assert.Equal(comic.Panels.Count, ComicLayouts.For(comic.Layout, comic.Panels.Count).PanelCount);
                }

                if (BookTypes.IsStory(script.Type))
                {
                    Assert.NotEmpty(page.Plan!.Characters);
                    Assert.NotEmpty(page.Plan.Place);
                }
            }
        }
    }

    [Fact]
    public async Task A_set_is_drawn_once_with_the_normal_prompts_and_can_never_be_published()
    {
        var images = new CountingImageModel();
        await using var services = await ServicesAsync(images);
        await StartAsync(services);
        await StartAsync(services);
        Assert.Equal(5, services.Jobs.Queued.Count);
        await RunJobsAsync(services);

        // Four charts and twenty pages: failed checks are shown, never redrawn.
        Assert.Equal(24, images.Requests.Count);
        Assert.Equal(["comic.page-picture", "howtodraw.steps", "story.chart", "story.picture"], images.Requests.Select(r => r.PromptKey).Distinct().Order());
        var books = await BooksAsync(services);
        Assert.Equal(5, books.Count);
        Assert.All(books, b =>
        {
            Assert.True(PictureTest.IsDone(b), b.StatusNote);
            Assert.Equal(BookStatus.Retired, b.Status);
            Assert.False(b.HasPassedAllGates());
            Assert.Throws<InvalidOperationException>(() => b.MoveTo(BookStatus.Queued));
            Assert.All(b.CurrentVersion!.Pages, p => Assert.Contains(p.Checks, c => c.Name == "Vision check"));
            Assert.Contains("page 4: ", b.CurrentVersion.Notes);
            Assert.DoesNotContain(b.CurrentVersion.Pages.SelectMany(p => p.Checks), c => c.Failed && c.Name == "Heroes in the story");
        });

        // Stories get the locked heroes and the chart; the comic with its own characters gets only its chart.
        Assert.All(images.Requests.Where(r => r.PromptKey == "story.picture"), r => Assert.Equal(3, r.ReferenceCount));
        Assert.All(images.Requests.Where(r => r.PromptKey == "comic.page-picture"), r => Assert.Equal(1, r.ReferenceCount));

        // The colours and the light of the book reach its colour pages, and never its line art.
        var animal = PictureTestScripts.All.Single(p => p.Key == "animal").Look;
        Assert.Contains(images.Requests, r => r.PromptKey == "story.picture" && r.Prompt.Contains($"Light: {animal.Lighting}") && r.Prompt.Contains(animal.Palette[0].Hex));
        Assert.DoesNotContain(images.Requests, r => r.PromptKey == "howtodraw.steps" && r.Prompt.Contains("Light: "));

        // Nothing asks the owner to approve a test chart.
        using var scope = services.Scope();
        Assert.Empty(await services.Db(scope).Alerts.ToListAsync());
    }

    [Fact]
    public async Task The_before_set_cannot_be_drawn_with_the_changed_drawing_code()
    {
        var images = new CountingImageModel();
        await using var services = await ServicesAsync(images);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Step(services, sp => sp.GetRequiredService<PictureTest>().StartAsync(PictureTest.Before)));

        // One that was started earlier is not finished with other drawing code either.
        await StartAsync(services);
        var id = (await BooksAsync(services))[0].Id;
        await Step(services, async sp =>
        {
            var db = sp.GetRequiredService<BookStudio.Infrastructure.Data.BookStudioDbContext>();
            (await db.Books.SingleAsync(b => b.Id == id)).CreatedBy = PictureTest.MarkerFor(PictureTest.Before, "animal");
            await db.SaveChangesAsync();
        });
        await Step(services, sp => sp.GetRequiredService<PictureTest>().DrawAsync(id));
        Assert.Empty(images.Requests);
    }

    [Fact]
    public async Task It_waits_until_the_heroes_are_locked()
    {
        var images = new CountingImageModel();
        await using var services = await ServicesAsync(images, locked: false);
        await Assert.ThrowsAsync<InvalidOperationException>(() => StartAsync(services));
        Assert.Empty(services.Jobs.Queued);
        Assert.Empty(await BooksAsync(services));
    }

    [Fact]
    public async Task A_stopped_set_goes_on_without_drawing_a_picture_twice()
    {
        var images = new CountingImageModel();
        await using var services = await ServicesAsync(images);
        images.FailAfter = 3;
        await StartAsync(services);
        await RunJobsAsync(services);
        Assert.All(await BooksAsync(services), b => Assert.True(PictureTest.IsStopped(b)));

        images.FailAfter = null;
        await StartAsync(services);
        await RunJobsAsync(services);
        Assert.Equal(24, images.Requests.Count);
        Assert.All(await BooksAsync(services), b => Assert.True(PictureTest.IsDone(b), b.StatusNote));
    }

    [Fact]
    public async Task A_set_that_could_pass_the_cap_does_not_start()
    {
        // About ₹27 a picture: 24 of them are over the cap.
        var images = new CountingImageModel(0.30m);
        await using var services = await ServicesAsync(images);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => StartAsync(services));
        Assert.Contains("600", error.Message);
        Assert.Empty(images.Requests);
        Assert.Empty(services.Jobs.Queued);
    }

    [Fact]
    public async Task Drawing_stops_at_the_cap()
    {
        var images = new CountingImageModel();
        await using var services = await ServicesAsync(images);
        await StartAsync(services);
        var first = (await BooksAsync(services))[0];
        await Step(services, async sp =>
        {
            var db = sp.GetRequiredService<BookStudio.Infrastructure.Data.BookStudioDbContext>();
            db.Costs.Add(new Cost { BookId = first.Id, Service = "image", Purpose = "earlier pictures", AmountInr = PictureTest.CapInr });
            await db.SaveChangesAsync();
        });
        await RunJobsAsync(services);
        Assert.Empty(images.Requests);
        Assert.All(await BooksAsync(services), b => Assert.Contains("cap", b.StatusNote));
    }

    [Fact]
    public async Task A_normal_book_is_left_alone()
    {
        var images = new CountingImageModel();
        await using var services = await ServicesAsync(images);
        Guid id = default;
        await Step(services, async sp => id = (await sp.GetRequiredService<BookWorkflow>().CreateIdeaAsync(new NewIdea(BookType.PictureStory, "A kite", "Kite", "kites", "4-8", 12, null, null), "owner")).Id);
        await Step(services, sp => sp.GetRequiredService<PictureTest>().DrawAsync(id));
        Assert.Empty(images.Requests);
    }

    [Fact]
    public async Task The_finer_set_draws_two_books_with_its_own_model_and_size()
    {
        var images = new CountingImageModel();
        await using var services = await ServicesAsync(images);
        await Step(services, sp => sp.GetRequiredService<PictureTest>().StartAsync(PictureTest.Finer));
        await RunJobsAsync(services);

        Assert.Equal(10, images.Requests.Count);
        Assert.All(images.Requests, r => Assert.Equal((PictureTest.FinerModel, 2048), (r.Model, Math.Max(r.Width, r.Height))));
        Assert.All(images.Requests, r => Assert.Equal(0, r.Width % 16 + r.Height % 16));

        // The next job draws as Settings says again.
        images.Requests.Clear();
        await StartAsync(services);
        await RunJobsAsync(services);
        Assert.All(images.Requests, r => Assert.Null(r.Model));
    }

    [Fact]
    public async Task Two_finished_sets_are_compared_without_a_name_and_the_answers_are_kept()
    {
        await using var services = await ServicesAsync(new CountingImageModel());
        await StartAsync(services);
        await Step(services, sp => sp.GetRequiredService<PictureTest>().StartAsync(PictureTest.Finer));
        await RunJobsAsync(services);

        using var scope = services.Scope();
        var results = services.Get<PictureTestResults>(scope);
        var both = await results.ComparisonsAsync();
        Assert.Equal(["animal", "superhero"], both.Select(c => c.Script.Key));
        var one = both[0];
        Assert.Equal([0, 1, 2, 3, 4], one.Questions);
        Assert.Equal(one.LeftSet == "B" ? one.FirstBook.Id : one.SecondBook.Id, one.Left.Id);
        Assert.Equal(one.FirstOnLeft, (await results.ComparisonsAsync())[0].FirstOnLeft);

        await results.AnswerAsync(one, 0, "C");
        await results.AnswerAsync(one, 1, "B");
        await results.AnswerAsync(one, 1, PictureTestComparison.Same);
        var answers = await results.AnswersAsync();
        Assert.Equal(2, answers.Count);
        Assert.Equal(new PictureTestScore(0, 1, 1), PictureTestScore.Of(answers.Values, "B", "C"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => results.AnswerAsync(one, 1, "A"));

        var facts = await results.FactsAsync("C", [one.SecondBook]);
        Assert.Equal(5, facts.Pictures);
        Assert.Equal(4, facts.Checked);
        Assert.True(facts.Inr > 0);
    }

    [Fact]
    public async Task A_finished_set_can_be_checked_again_without_drawing()
    {
        var images = new CountingImageModel();
        await using var services = await ServicesAsync(images);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Step(services, sp => sp.GetRequiredService<PictureTest>().RecheckAsync(PictureTest.After)));
        await Step(services, sp => sp.GetRequiredService<PictureTest>().StartAsync(PictureTest.Finer));
        await RunJobsAsync(services);
        images.Requests.Clear();

        await Step(services, sp => sp.GetRequiredService<PictureTest>().RecheckAsync(PictureTest.Finer));
        Assert.Equal(2, services.Jobs.Queued.Count);
        await RunJobsAsync(services);
        Assert.Empty(images.Requests);
        using var scope = services.Scope();
        var books = await services.Get<PictureTest>(scope).BooksAsync(PictureTest.Finer);
        Assert.All(books, b => Assert.True(PictureTest.IsDone(b), b.StatusNote));
        Assert.All(books.SelectMany(b => b.CurrentVersion!.Pages), p => Assert.True(p.PictureChecked));
    }
}
