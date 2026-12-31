using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Comics;
using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Stories;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Ai;

/// <summary>A picture that the drawing service's safety filter refuses doesn't hold up the rest of the book: the other pages
/// are drawn, the owner changes what the refused page shows, and the app never sends a refused request again by itself.</summary>
public sealed class PictureRefusalTests : IAsyncLifetime
{
    private const string Refusal = "The AI service answered 400 for images/generations: Your request was rejected by the safety system.";
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    /// <summary>Refuses every request that has one of the given words in it.</summary>
    private sealed class PickyStudio : IImageModel
    {
        private readonly FakeImageModel fake = new(0.05m);
        public List<string> RefusedWords { get; } = [];
        public List<string> Refused { get; } = [];
        public bool HalfPrice { get; init; }
        public int Ordered { get; private set; }
        public string Provider => "fake";
        public string Model => "picky";
        public decimal OvernightPriceShare => HalfPrice ? 0.5m : 1m;
        public decimal EstimateCostUsd(ImageRequest request) => 0.05m;

        public Task<ImageResult> GenerateAsync(ImageRequest request, CancellationToken cancellationToken = default)
        {
            if (RefusedWords.Any(w => request.Prompt.Contains(w, StringComparison.Ordinal)))
            {
                Refused.Add(request.Prompt);
                throw new AiServiceException(Refusal) { SafetyRefused = true, Status = 400 };
            }

            return fake.GenerateAsync(request, cancellationToken);
        }

        public Task<string> OrderAsync(ImageRequest request, CancellationToken cancellationToken = default) => Task.FromResult($"batch_{++Ordered}");

        public Task<ImageOrderCheck> CheckOrderAsync(string orderId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ImageOrderCheck(PictureOrderState.Refused, "Your request was rejected by the safety system."));
    }

    private readonly PickyStudio studio = new();

    private TestServices Services(PickyStudio? other = null) => new(database, configure: s => s.AddSingleton<IImageModel>(other ?? studio));

    private static async Task Step(TestServices services, Func<IServiceProvider, Task> action)
    {
        using var scope = services.Scope();
        await action(scope.ServiceProvider);
    }

    private static async Task<Book> BookAsync(TestServices services, Guid id)
    {
        using var scope = services.Scope();
        return await services.Db(scope).Books.Include(b => b.Versions).ThenInclude(v => v.Pages).SingleAsync(b => b.Id == id);
    }

    private static Task GenerateAsync(TestServices services, Guid id) => Step(services, sp => sp.GetRequiredService<ColouringGenerator>().GenerateAsync(id));

    /// <summary>An approved colouring book whose pages show "scene one", "scene two" and so on.</summary>
    private static async Task<Guid> ApprovedAsync(TestServices services, bool halfPrice = false)
    {
        var id = Guid.Empty;
        await Step(services, sp => sp.GetRequiredService<PromptLibrary>().SeedAsync());
        await Step(services, async sp => id = (await sp.GetRequiredService<BookWorkflow>().CreateIdeaAsync(new NewIdea(BookType.Colouring, "Onam flowers", "Onam", "Onam", "3-6", 12, "", null), "owner")).Id);
        await Step(services, sp => sp.GetRequiredService<ColouringGenerator>().PrepareIdeaAsync(id, null));
        await Step(services, async sp =>
        {
            var db = sp.GetRequiredService<BookStudio.Infrastructure.Data.BookStudioDbContext>();
            var book = await db.Books.Include(b => b.Versions).ThenInclude(v => v.Pages).SingleAsync(b => b.Id == id);
            book.HalfPricePictures = halfPrice;
            foreach (var page in book.CurrentVersion!.Pages)
            {
                page.Subject = $"a garden with flower number {page.Number}.";
            }

            await db.SaveChangesAsync();
        });
        await Step(services, sp => sp.GetRequiredService<BookWorkflow>().ApproveIdeaAsync(id, "owner", null));
        return id;
    }

    [Fact]
    public async Task The_other_pages_are_drawn_and_a_new_description_lets_the_book_go_on()
    {
        studio.RefusedWords.Add("flower number 4.");
        await using var services = Services();
        var id = await ApprovedAsync(services);
        await GenerateAsync(services, id);

        var stopped = await BookAsync(services, id);
        Assert.Equal(BookStatus.Generating, stopped.Status);
        Assert.StartsWith("Stopped:", stopped.StatusNote);
        Assert.Contains("page 4", stopped.StatusNote);
        Assert.True(PictureRefusal.IsNote(stopped.StatusNote));
        Assert.DoesNotContain("Settings →", stopped.StatusNote);
        Assert.Equal([4], stopped.CurrentVersion!.Pages.Where(p => p.ImageAssetId is null).Select(p => p.Number));

        // The job queue may run the step again; the refused request is not sent again.
        await GenerateAsync(services, id);
        Assert.Single(studio.Refused);

        await Step(services, sp => sp.GetRequiredService<RefusedPictures>().ChangeAsync(id, new Dictionary<int, IReadOnlyList<string>> { [4] = ["a basket of marigolds"] }, "owner", 20));
        await GenerateAsync(services, id);

        var ready = await BookAsync(services, id);
        Assert.Equal(BookStatus.DraftReady, ready.Status);
        Assert.Equal("a basket of marigolds", ready.CurrentVersion!.Pages.Single(p => p.Number == 4).Subject);
        Assert.DoesNotContain(ready.CurrentVersion.Pages, p => p.ImageAssetId is null || p.Checks.Any(c => c.Name == PageCheck.Refused));
        // The earlier version is kept as it was.
        Assert.Equal("a garden with flower number 4.", ready.Versions.Single(v => v.Number == stopped.CurrentVersion.Number).Pages.Single(p => p.Number == 4).Subject);
        using var scope = services.Scope();
        Assert.Single(await services.Db(scope).HumanEdits.Where(e => e.BookId == id && e.Field == "Page 4 picture").ToListAsync());
        Assert.Equal(12, await services.Db(scope).Costs.CountAsync(c => c.BookId == id && c.Purpose.StartsWith("line art page")));
    }

    [Fact]
    public async Task Trying_again_sends_the_request_once_more_and_many_refusals_stop_early()
    {
        studio.RefusedWords.Add("flower number");
        await using var services = Services();
        var id = await ApprovedAsync(services);
        await GenerateAsync(services, id);
        Assert.Equal(PictureRefusal.MaxPages, studio.Refused.Count);
        Assert.Contains("pages 1, 2 and 3", (await BookAsync(services, id)).StatusNote);

        studio.RefusedWords.Clear();
        await Step(services, sp => sp.GetRequiredService<BookWorkflow>().ResumeAsync(id));
        await GenerateAsync(services, id);
        Assert.Equal(BookStatus.DraftReady, (await BookAsync(services, id)).Status);
    }

    [Fact]
    public async Task An_unsafe_or_empty_or_unchanged_description_is_not_saved()
    {
        studio.RefusedWords.Add("flower number 4.");
        await using var services = Services();
        var id = await ApprovedAsync(services);
        await GenerateAsync(services, id);
        var versions = (await BookAsync(services, id)).Versions.Count;
        foreach (var text in new[] { "", "a man with a gun", "a garden with flower number 4." })
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => Step(services, sp => sp.GetRequiredService<RefusedPictures>().ChangeAsync(id, new Dictionary<int, IReadOnlyList<string>> { [4] = [text] }, "owner")));
        }

        // A page that was not refused can't be changed here.
        await Assert.ThrowsAsync<InvalidOperationException>(() => Step(services, sp => sp.GetRequiredService<RefusedPictures>().ChangeAsync(id, new Dictionary<int, IReadOnlyList<string>> { [5] = ["a kite"] }, "owner")));
        Assert.Equal(versions, (await BookAsync(services, id)).Versions.Count);
    }

    [Fact]
    public async Task A_refused_redraw_keeps_the_earlier_picture_and_is_not_counted()
    {
        await using var services = Services();
        var id = await ApprovedAsync(services);
        await GenerateAsync(services, id);
        var before = (await BookAsync(services, id)).CurrentVersion!.Pages.Single(p => p.Number == 2);

        studio.RefusedWords.Add("something odd");
        await Step(services, async sp =>
        {
            var db = sp.GetRequiredService<BookStudio.Infrastructure.Data.BookStudioDbContext>();
            var book = await db.Books.Include(b => b.Versions).ThenInclude(v => v.Pages).SingleAsync(b => b.Id == id);
            var page = book.CurrentVersion!.Pages.Single(p => p.Number == 2);
            (page.RedoRequested, page.RedoSubject) = (true, "something odd");
            book.MoveTo(BookStatus.Generating);
            await db.SaveChangesAsync();
        });
        await Step(services, sp => sp.GetRequiredService<ColouringGenerator>().RedoPagesAsync(id));

        var after = await BookAsync(services, id);
        var kept = after.CurrentVersion!.Pages.Single(p => p.Number == 2);
        Assert.Equal(BookStatus.DraftReady, after.Status);
        Assert.Contains("page 2", after.StatusNote);
        Assert.Equal((before.ImageAssetId, before.Subject, before.RedoCount), (kept.ImageAssetId, kept.Subject, kept.RedoCount));
        Assert.False(kept.RedoRequested);
    }

    [Fact]
    public async Task A_refused_cover_picture_does_not_stop_the_book()
    {
        studio.RefusedWords.Add("front cover");
        await using var services = Services();
        var id = await ApprovedAsync(services);
        await GenerateAsync(services, id);
        var book = await BookAsync(services, id);
        Assert.Equal(BookStatus.DraftReady, book.Status);
        Assert.Null(book.CurrentVersion!.CoverArtAssetId);
        Assert.Equal(1, book.CurrentVersion.CoverPageNumber);
    }

    [Theory]
    [InlineData(BookType.PictureStory)]
    [InlineData(BookType.Comic)]
    public async Task A_story_or_comic_goes_on_after_a_new_description_too(BookType type)
    {
        studio.RefusedWords.Add("an odd scene");
        await using var services = Services();
        var id = Guid.Empty;
        await Step(services, sp => sp.GetRequiredService<PromptLibrary>().SeedAsync());
        await Step(services, async sp => id = (await sp.GetRequiredService<BookWorkflow>().CreateIdeaAsync(new NewIdea(type, "A lost kite", "", "kites", "3-6", 12, null, null), "owner")).Id);
        await Step(services, sp => sp.GetRequiredService<StoryGenerator>().PrepareIdeaAsync(id, null));
        await Step(services, sp => sp.GetRequiredService<BookWorkflow>().ApproveIdeaAsync(id, "owner", null));
        await Step(services, sp => sp.GetRequiredService<StoryGenerator>().GenerateAsync(id));
        await Step(services, sp => sp.GetRequiredService<BookWorkflow>().ApproveStoryChartAsync(id, "owner"));
        await Step(services, async sp =>
        {
            var db = sp.GetRequiredService<BookStudio.Infrastructure.Data.BookStudioDbContext>();
            var page = (await db.Books.Include(b => b.Versions).ThenInclude(v => v.Pages).SingleAsync(b => b.Id == id)).CurrentVersion!.Pages.Single(p => p.Number == 3);
            page.Subject = "an odd scene";
            if (ComicPageSpec.Parse(page.Text) is { } comic)
            {
                page.Text = (comic with { Panels = [.. comic.Panels.Select((p, i) => i == 0 ? p with { Scene = "an odd scene" } : p)] }).ToJson();
            }

            await db.SaveChangesAsync();
        });
        await Step(services, sp => sp.GetRequiredService<StoryGenerator>().GenerateAsync(id));

        var stopped = await BookAsync(services, id);
        var refused = Assert.Single(PictureRefusal.Pages(stopped.CurrentVersion));
        Assert.Equal(3, refused.Number);
        Assert.Equal(stopped.CurrentVersion!.Pages.Count - 1, stopped.CurrentVersion.Pages.Count(p => p.ImageAssetId is not null));

        var scenes = StoryWords.Scenes(refused);
        scenes[0] = "Dishu holds a red kite in the park";
        await Step(services, sp => sp.GetRequiredService<RefusedPictures>().ChangeAsync(id, new Dictionary<int, IReadOnlyList<string>> { [3] = scenes }, "owner"));
        await Step(services, sp => sp.GetRequiredService<StoryGenerator>().GenerateAsync(id));
        var ready = await BookAsync(services, id);
        Assert.Equal(BookStatus.DraftReady, ready.Status);
        Assert.Equal(scenes, StoryWords.Scenes(ready.CurrentVersion!.Pages.Single(p => p.Number == 3)));
    }

    [Fact]
    public async Task A_refused_half_price_picture_is_not_sent_again_at_the_normal_price()
    {
        var overnight = new PickyStudio { HalfPrice = true };
        await using var services = Services(overnight);
        var id = await ApprovedAsync(services, halfPrice: true);
        await GenerateAsync(services, id);
        overnight.RefusedWords.Add("flower number");
        await GenerateAsync(services, id);
        Assert.Empty(overnight.Refused);
        Assert.True(PictureRefusal.IsNote((await BookAsync(services, id)).StatusNote));
        using var scope = services.Scope();
        Assert.Equal(PictureRefusal.MaxPages, await services.Db(scope).PictureOrders.CountAsync(o => o.BookId == id && o.UsedAt != null));
    }

    [Theory]
    [InlineData("Your request was rejected by the safety system.", true)]
    [InlineData("""{"error":{"code":"moderation_blocked","message":"No"}}""", true)]
    [InlineData("The model `x` does not exist", false)]
    [InlineData(null, false)]
    public void A_content_refusal_is_told_apart_from_a_settings_problem(string? problem, bool refused) =>
        Assert.Equal(refused, PictureRefusal.IsRefusal(problem));
}
