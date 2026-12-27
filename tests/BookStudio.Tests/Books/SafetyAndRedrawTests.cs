using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Characters;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Settings;
using BookStudio.Infrastructure.Stories;
using BookStudio.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Books;

/// <summary>The three fixes of 27 December 2026: a picture that may be unsafe for children can never be accepted or
/// approved (pages and character pictures); automatic redraws don't use up the owner's redraws; story books start with
/// finer pictures.</summary>
public sealed class SafetyAndRedrawTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    /// <summary>Fails the picture checks of page 3 with the given kinds of fault, until <see cref="PassFrom"/> checks were
    /// made of it.</summary>
    private sealed class PageThreeFails(params string[] issues) : IVisionModel
    {
        private int seen;
        public int PassFrom { get; init; } = int.MaxValue;
        public string PageThree { get; set; } = "?";
        public string Provider => "fake";
        public string Model => "strict";
        public decimal EstimateCostUsd(VisionRequest request) => 0;

        public Task<VisionResult> ReviewAsync(VisionRequest request, CancellationToken cancellationToken = default)
        {
            var pass = !request.Question.Contains(PageThree, StringComparison.Ordinal) || ++seen > PassFrom;
            return Task.FromResult(new VisionResult(pass, pass ? "Fine" : "Something is wrong", Model, new AiUsage(), pass ? [] : issues));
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

    private async Task<(TestServices Services, Guid Id)> DraftAsync(BookType type, PageThreeFails vision)
    {
        var services = new TestServices(database, configure: s => s.AddScoped<IVisionModel>(_ => vision));
        await Step(services, sp => sp.GetRequiredService<PromptLibrary>().SeedAsync());
        Guid id = default;
        await Step(services, async sp => id = (await sp.GetRequiredService<BookWorkflow>().CreateIdeaAsync(new NewIdea(type, "A lost kite", "", "kites", "3-6", 12, null, null), "owner")).Id);
        var story = type == BookType.PictureStory;
        await Step(services, sp => story ? sp.GetRequiredService<StoryGenerator>().PrepareIdeaAsync(id, null) : sp.GetRequiredService<ColouringGenerator>().PrepareIdeaAsync(id, null));
        vision.PageThree = Three(await BookAsync(services, id)).Subject;
        await Step(services, sp => sp.GetRequiredService<BookWorkflow>().ApproveIdeaAsync(id, "owner", null));
        if (story)
        {
            await Step(services, sp => sp.GetRequiredService<StoryGenerator>().GenerateAsync(id));
            await Step(services, sp => sp.GetRequiredService<BookWorkflow>().ApproveStoryChartAsync(id, "owner"));
        }

        await Step(services, sp => story ? sp.GetRequiredService<StoryGenerator>().GenerateAsync(id) : sp.GetRequiredService<ColouringGenerator>().GenerateAsync(id));
        services.Clock.Advance(TimeSpan.FromMinutes(1));
        return (services, id);
    }

    [Theory]
    [InlineData(new[] { PictureIssues.Safety }, false)]
    [InlineData(new[] { PictureIssues.Text, PictureIssues.Safety }, false)]
    [InlineData(new string[0], false)]
    [InlineData(new[] { PictureIssues.Character }, true)]
    [InlineData(new[] { PictureIssues.LineArt, PictureIssues.Text }, true)]
    public void A_failed_picture_check_can_be_accepted_only_when_it_found_nothing_unsafe(string[] issues, bool canAccept)
    {
        var check = new PageCheck { Name = PageCheck.Vision, Passed = false, Detail = "Wrong", Issues = [.. issues] };
        Assert.Equal(canAccept, check.CanOverride);
        Assert.Equal(!canAccept, new Page { Checks = [check] }.BlocksApproval);
    }

    [Fact]
    public void Older_picture_checks_without_kinds_and_unanswered_ones_are_handled_safely()
    {
        // An older check that didn't name its faults may have found something unsafe.
        Assert.False(new PageCheck { Name = PageCheck.Vision, Passed = false, Detail = "Scary face" }.CanOverride);
        // The AI gave no answer: nothing is known to be wrong, so the owner may look and keep it.
        var unanswered = new PageCheck { Name = PageCheck.Vision, Passed = false, Detail = PageCheck.NoAnswer };
        Assert.True(unanswered.CanOverride);
        Assert.False(new Page { Checks = [unanswered] }.BlocksApproval);
        // A plain quality check is still the owner's call.
        Assert.True(new PageCheck { Name = "Enough white space", Passed = false }.CanOverride);
        // The app's own word check is never accepted, and holds the page.
        Assert.True(new Page { Checks = [new PageCheck { Name = "Safe subject", Passed = false }] }.BlocksApproval);
    }

    [Theory]
    [InlineData(BookType.Colouring)]
    [InlineData(BookType.PictureStory)]
    public async Task A_picture_that_failed_for_safety_cannot_be_accepted_or_approved(BookType type)
    {
        var (services, id) = await DraftAsync(type, new PageThreeFails(PictureIssues.Safety));
        await using var _ = services;
        var book = await BookAsync(services, id);
        Assert.Equal(BookStatus.DraftReady, book.Status);
        Assert.True(Three(book).PictureUnsafe);

        var accept = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Step(services, sp => sp.GetRequiredService<DraftEditor>().OverrideCheckAsync(id, 3, PageCheck.Vision, "Looks fine to me", "owner", 1)));
        Assert.Contains("safety", accept.Message, StringComparison.OrdinalIgnoreCase);

        var approve = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Step(services, sp => sp.GetRequiredService<BookWorkflow>().ApproveDraftAsync(id, "owner", null)));
        Assert.Contains("Page 3", approve.Message);
        Assert.Equal(BookStatus.DraftReady, (await BookAsync(services, id)).Status);
    }

    [Theory]
    [InlineData(BookType.Colouring)]
    [InlineData(BookType.PictureStory)]
    public async Task A_picture_that_failed_for_another_reason_can_still_be_accepted_and_approved(BookType type)
    {
        var (services, id) = await DraftAsync(type, new PageThreeFails(PictureIssues.Character));
        await using var _ = services;

        await Step(services, sp => sp.GetRequiredService<DraftEditor>().OverrideCheckAsync(id, 3, PageCheck.Vision, "The hair is fine", "owner", 1));
        Assert.True(Three(await BookAsync(services, id)).Checks.Single(c => c.Name == PageCheck.Vision).Overridden);
        await Step(services, sp => sp.GetRequiredService<BookWorkflow>().ApproveDraftAsync(id, "owner", null));
        Assert.Equal(BookStatus.DraftApproved, (await BookAsync(services, id)).Status);
    }

    [Theory]
    [InlineData(BookType.Colouring)]
    [InlineData(BookType.PictureStory)]
    public async Task An_automatic_redraw_does_not_use_up_the_owners_redraws(BookType type)
    {
        var (services, id) = await DraftAsync(type, new PageThreeFails(PictureIssues.Character) { PassFrom = 1 });
        await using var _ = services;

        var page = Three(await BookAsync(services, id));
        Assert.False(page.Flagged);
        Assert.Equal(AssetOrigins.Automatic, page.Image!.Origin);
        Assert.Equal((0, 1), (page.RedoCount, page.AutoRedoCount));
        Assert.True(page.CanRedo(Page.MaxRedos));
    }

    [Theory]
    [InlineData(BookType.Colouring)]
    [InlineData(BookType.PictureStory)]
    public async Task A_page_that_keeps_failing_is_redrawn_automatically_only_once(BookType type)
    {
        var (services, id) = await DraftAsync(type, new PageThreeFails(PictureIssues.Character));
        await using var _ = services;

        var page = Three(await BookAsync(services, id));
        Assert.True(page.Flagged);
        Assert.Equal((0, Page.MaxAutoRedos), (page.RedoCount, page.AutoRedoCount));
        Assert.False(page.CanAutoRedo(Page.MaxRedos));
        // The owner still has all their redraws.
        Assert.True(page.CanRedo(Page.MaxRedos));
    }

    [Fact]
    public void No_automatic_redraw_when_the_owner_allows_no_redraws_or_locked_the_page()
    {
        Assert.False(new Page().CanAutoRedo(0));
        Assert.False(new Page { Locked = true }.CanAutoRedo(3));
        Assert.True(new Page { RedoCount = Page.MaxRedos }.CanAutoRedo(3));
    }

    /// <summary>Fails every character picture check with the given kinds of fault.</summary>
    private sealed class CharacterCheckFails(params string[] issues) : IVisionModel
    {
        public List<VisionRequest> Requests { get; } = [];
        public string Provider => "fake";
        public string Model => "strict";
        public decimal EstimateCostUsd(VisionRequest request) => 0m;

        public Task<VisionResult> ReviewAsync(VisionRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult(new VisionResult(false, "Not right", Model, new AiUsage(0, 0, 0, 0m), issues));
        }
    }

    [Theory]
    [InlineData(new[] { PictureIssues.Safety }, false)]
    [InlineData(new string[0], false)]
    [InlineData(new[] { PictureIssues.Background }, true)]
    public async Task A_character_picture_that_may_be_unsafe_cannot_be_accepted(string[] issues, bool canAccept)
    {
        var vision = new CharacterCheckFails(issues);
        await using var services = new TestServices(database, configure: s => s.AddScoped<IVisionModel>(_ => vision));
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();
        var studio = services.Get<CharacterStudio>(scope);
        var dishu = await studio.AddAsync("Dishu", "A boy of about 6 in a red polo shirt with an elephant.", isBrand: true, null);
        await studio.MakePicturesAsync(dishu.Id);

        Assert.All(vision.Requests, r => Assert.Equal(PictureIssues.ForCharacterSheet, r.Issues));
        var front = (await studio.PicturesAsync(dishu.Id))["front"];
        Assert.Equal(!canAccept, CharacterStudio.MayBeUnsafe(front));
        if (canAccept)
        {
            await studio.AcceptPictureAsync(dishu.Id, "front", "owner");
            Assert.True((await studio.PicturesAsync(dishu.Id))["front"].CheckPassed);
        }
        else
        {
            var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => studio.AcceptPictureAsync(dishu.Id, "front", "owner"));
            Assert.Contains("safe for children", refused.Message);
            Assert.False((await studio.PicturesAsync(dishu.Id))["front"].CheckPassed);
        }
    }

    [Theory]
    [InlineData(BookType.PictureStory, true, true)]
    [InlineData(BookType.Comic, true, true)]
    [InlineData(BookType.StoryCollection, true, true)]
    [InlineData(BookType.PictureStory, false, false)]
    [InlineData(BookType.Colouring, true, false)]
    public async Task Story_books_start_with_finer_pictures_when_settings_say_so(BookType type, bool setting, bool finer)
    {
        await using var services = new TestServices(database);
        Guid id = default;
        await Step(services, async sp =>
        {
            var store = sp.GetRequiredService<BookDefaultsStore>();
            var settings = await store.GetAsync();
            Assert.True(settings.FinerStoryPictures);
            settings.FinerStoryPictures = setting;
            Assert.Null(await store.SaveAsync(settings));
            id = (await sp.GetRequiredService<BookWorkflow>().CreateIdeaAsync(new NewIdea(type, "A lost kite", "", "kites", "3-6", 12, null, null), "owner")).Id;
        });
        Assert.Equal(finer, (await BookAsync(services, id)).FinerPictures);

        // The owner's own choice for one book wins over the setting.
        await Step(services, async sp => id = (await sp.GetRequiredService<BookWorkflow>().CreateIdeaAsync(new NewIdea(type, "A lost kite", "", "kites", "3-6", 12, null, null, FinerPictures: false), "owner")).Id);
        Assert.False((await BookAsync(services, id)).FinerPictures);
    }
}
