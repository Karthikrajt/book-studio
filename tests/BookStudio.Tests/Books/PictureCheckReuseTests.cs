using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Stories;
using BookStudio.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Books;

/// <summary>Phase 25, step 2: a picture is checked once, the owner's "accept anyway" stays with it, and a picture
/// that an automatic redraw replaced can be brought back.</summary>
public sealed class PictureCheckReuseTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    /// <summary>Fails the checks of page 3 until <see cref="PassFrom"/> checks were made of it.</summary>
    private sealed class PageThreeFails : IVisionModel
    {
        private int seen;
        public int PassFrom { get; init; } = int.MaxValue;
        public List<string> Questions { get; } = [];
        public List<VisionRequest> Requests { get; } = [];
        public string Provider => "fake";
        public string Model => "strict";
        public string PageThree { get; set; } = "?";
        public decimal EstimateCostUsd(VisionRequest request) => 0;

        public Task<VisionResult> ReviewAsync(VisionRequest request, CancellationToken cancellationToken = default)
        {
            Questions.Add(request.PromptKey);
            Requests.Add(request);
            var pass = !request.Question.Contains(PageThree, StringComparison.Ordinal) || ++seen > PassFrom;
            return Task.FromResult(new VisionResult(pass, pass ? "Fine" : "Ruva has the wrong hair", Model, new AiUsage(), pass ? [] : [PictureIssues.Character]));
        }
    }

    private static async Task Step(TestServices services, Func<IServiceProvider, Task> action)
    {
        using var scope = services.Scope();
        await action(scope.ServiceProvider);
    }

    private static async Task<Book> BookAsync(TestServices services, Guid id)
    {
        using var scope = services.Scope();
        return await TestBooks.LoadAsync(services, scope, id);
    }

    private static Page Three(Book book) => book.CurrentVersion!.Pages.Single(p => p.Number == 3);

    private Task<(TestServices Services, Guid Id)> DraftAsync(BookType type, PageThreeFails vision) => DraftAsync(type, vision, page => vision.PageThree = page);

    private async Task<(TestServices Services, Guid Id)> DraftAsync(BookType type, IVisionModel vision, Action<string> pageThree)
    {
        var services = new TestServices(database, configure: s => s.AddScoped(_ => vision));
        await Step(services, sp => sp.GetRequiredService<PromptLibrary>().SeedAsync());
        Guid id = default;
        await Step(services, async sp => id = (await sp.GetRequiredService<BookWorkflow>().CreateIdeaAsync(new NewIdea(type, "A lost kite", "", "kites", "3-6", 12, null, null), "owner")).Id);
        var story = type == BookType.PictureStory;
        await Step(services, sp => story ? sp.GetRequiredService<StoryGenerator>().PrepareIdeaAsync(id, null) : sp.GetRequiredService<ColouringGenerator>().PrepareIdeaAsync(id, null));
        pageThree(Three(await BookAsync(services, id)).Subject);
        await Step(services, sp => sp.GetRequiredService<BookWorkflow>().ApproveIdeaAsync(id, "owner", null));
        if (story)
        {
            await Step(services, sp => sp.GetRequiredService<StoryGenerator>().GenerateAsync(id));
            await Step(services, sp => sp.GetRequiredService<BookWorkflow>().ApproveStoryChartAsync(id, "owner"));
        }

        await Step(services, sp => story ? sp.GetRequiredService<StoryGenerator>().GenerateAsync(id) : sp.GetRequiredService<ColouringGenerator>().GenerateAsync(id));
        return (services, id);
    }

    [Theory]
    [InlineData(BookType.PictureStory, "story.vision-check")]
    [InlineData(BookType.Colouring, "colouring.vision-check")]
    public async Task Only_a_new_picture_is_checked_and_an_accepted_one_stays_accepted(BookType type, string check)
    {
        var vision = new PageThreeFails();
        var (services, id) = await DraftAsync(type, vision);
        await using var _ = services;

        // Every page once, and page 3 again after its automatic redraw.
        var pages = (await BookAsync(services, id)).CurrentVersion!.Pages.Count;
        Assert.Equal(pages + 1, vision.Questions.Count(q => q == check));
        await Step(services, sp => sp.GetRequiredService<DraftEditor>().OverrideCheckAsync(id, 3, PageCheck.Vision, "The hair is fine", "owner", 1));

        vision.Questions.Clear();
        await Step(services, sp => sp.GetRequiredService<DraftEditor>().RedrawPageAsync(id, 7, null, "bigger kite", now: true, "owner", 1));
        await Step(services, sp => type == BookType.PictureStory ? sp.GetRequiredService<StoryGenerator>().RedoPagesAsync(id) : sp.GetRequiredService<ColouringGenerator>().RedoPagesAsync(id));

        var book = await BookAsync(services, id);
        Assert.Equal(BookStatus.DraftReady, book.Status);
        Assert.Equal(1, vision.Questions.Count(q => q == check));
        Assert.Contains(book.CurrentVersion!.Pages.Single(p => p.Number == 7).Checks, c => c.Name == PageCheck.Vision);
        var accepted = Three(book).Checks.Single(c => c.Name == PageCheck.Vision);
        Assert.True(accepted.Overridden);
        Assert.Equal("The hair is fine", accepted.OverrideNote);
    }

    [Theory]
    [InlineData(BookType.PictureStory)]
    [InlineData(BookType.Colouring)]
    public async Task A_picture_replaced_by_an_automatic_redraw_can_be_brought_back(BookType type)
    {
        var (services, id) = await DraftAsync(type, new PageThreeFails { PassFrom = 1 });
        await using var _ = services;
        var now = Three(await BookAsync(services, id));
        Assert.False(now.Flagged);
        Assert.Equal(AssetOrigins.Automatic, now.Image!.Origin);
        Assert.NotNull(now.Image.Generation!.Reason);
        Assert.Equal("medium", now.Image.Generation.Quality);

        List<PageDrawing> history = [];
        await Step(services, async sp => history = await sp.GetRequiredService<DraftEditor>().PageHistoryAsync(id, 3));
        Assert.Equal(2, history.Count);
        var first = history.Single(d => !d.Current);
        Assert.Equal(AssetOrigins.First, first.Asset.Origin);
        Assert.Contains(first.Checks, c => c is { Failed: true, Detail: "Ruva has the wrong hair" });

        await Step(services, sp => sp.GetRequiredService<DraftEditor>().UseEarlierDrawingAsync(id, 3, first.Asset.Id, "owner", 1));
        var back = Three(await BookAsync(services, id));
        Assert.Equal(first.Asset.Id, back.ImageAssetId);
        Assert.True(back.Flagged);

        // The redrawn picture is still there to go back to.
        await Step(services, async sp => history = await sp.GetRequiredService<DraftEditor>().PageHistoryAsync(id, 3));
        Assert.Equal(2, history.Count);
    }

    [Fact]
    public async Task A_story_page_is_compared_with_the_approved_chart_and_keeps_the_fault_that_was_named()
    {
        var vision = new PageThreeFails();
        var (services, id) = await DraftAsync(BookType.PictureStory, vision);
        await using var _ = services;

        var checks = vision.Requests.Where(r => r.PromptKey == "story.vision-check").ToList();
        Assert.All(checks, r =>
        {
            Assert.Single(r.References!);
            Assert.Contains("picture 2 is story picture chart", r.Question);
            Assert.Contains("Mittu: a small friendly parrot", r.Question);
            Assert.DoesNotContain("{", r.Question);
            Assert.Matches(@"is in the (top|bottom) \d\d% of the picture", r.Question);
        });
        var page = Three(await BookAsync(services, id));
        Assert.Equal([PictureIssues.Character], page.Checks.Single(c => c.Name == PageCheck.Vision).Issues);
        Assert.Contains(page.Checks, c => c is { Name: BookStudio.Infrastructure.Imaging.PictureInspector.FileCheck, Passed: true });
        Assert.Contains(page.Checks, c => c is { Name: BookStudio.Infrastructure.Imaging.PictureInspector.EdgesCheck, Passed: true });
    }

    [Fact]
    public async Task An_automatic_redraw_corrects_the_named_fault_and_sends_the_last_try()
    {
        var (services, id) = await DraftAsync(BookType.PictureStory, new PageThreeFails { PassFrom = 1 });
        await using var _ = services;

        var image = Three(await BookAsync(services, id)).Image!;
        Assert.Equal(AssetOrigins.Automatic, image.Origin);
        Assert.Contains("This was wrong: Ruva has the wrong hair. Look at each character's approved picture again", image.Prompt);
        Assert.DoesNotContain("Leave out every letter", image.Prompt);
        Assert.Contains("Picture 2 is the last try at this picture", image.Prompt);
        Assert.Equal(["story picture chart", "the last try"], image.Generation!.Shown);
        Assert.Equal("Ruva has the wrong hair", image.Generation.Reason);
        Assert.NotNull(image.Generation.Replaced);
    }

    [Fact]
    public async Task A_colouring_page_is_redrawn_with_the_exact_fault_too()
    {
        var (services, id) = await DraftAsync(BookType.Colouring, new PageThreeFails { PassFrom = 1 });
        await using var _ = services;

        var image = Three(await BookAsync(services, id)).Image!;
        Assert.Equal(AssetOrigins.Automatic, image.Origin);
        Assert.Contains("This was wrong: Ruva has the wrong hair. Look at each character's approved picture again", image.Prompt);
        Assert.Equal("Ruva has the wrong hair", image.Generation!.Reason);
    }

    /// <summary>Sends no usable answer about page 3.</summary>
    private sealed class SilentOnPageThree : IVisionModel
    {
        public List<VisionRequest> Asked { get; } = [];
        public string Provider => "fake";
        public string Model => "silent";
        public string PageThree { get; set; } = "?";
        public decimal EstimateCostUsd(VisionRequest request) => 0;

        public Task<VisionResult> ReviewAsync(VisionRequest request, CancellationToken cancellationToken = default)
        {
            var three = request.Question.Contains(PageThree, StringComparison.Ordinal);
            if (three)
            {
                Asked.Add(request);
            }

            return Task.FromResult(new VisionResult(!three, "", Model, new AiUsage()) { Answered = !three });
        }
    }

    [Theory]
    [InlineData(BookType.PictureStory)]
    [InlineData(BookType.Colouring)]
    public async Task A_check_without_an_answer_flags_the_page_and_never_redraws_it(BookType type)
    {
        var vision = new SilentOnPageThree();
        var (services, id) = await DraftAsync(type, vision, page => vision.PageThree = page);
        await using var _ = services;

        var three = Three(await BookAsync(services, id));
        Assert.Equal(AssetOrigins.First, three.Image!.Origin);
        Assert.True(three.Flagged);
        Assert.Equal(PageCheck.NoAnswer, three.Checks.Single(c => c.Name == PageCheck.Vision).Detail);
        Assert.Equal([AiGateway.VisionTokens, AiGateway.VisionTokens * 2], vision.Asked.Select(r => r.MaxOutputTokens));
    }
}
