using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Characters;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Settings;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Characters;

/// <summary>Reference pictures: four views per character version through the spending guard, each checked, a redraw
/// limit per view, and approval only when every view passed. A locked version's pictures never change.</summary>
public sealed class CharacterPictureTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    private sealed class FailingFirstVision(int failures) : IVisionModel
    {
        private int left = failures;

        public string Provider => "fake";

        public string Model => "failing-first";

        public decimal EstimateCostUsd(VisionRequest request) => 0m;

        public Task<VisionResult> ReviewAsync(VisionRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(Interlocked.Decrement(ref left) >= 0
                ? new VisionResult(false, "Has letters on the shirt.", Model, new AiUsage(0, 0, 0, 0m), [PictureIssues.Text])
                : new VisionResult(true, "Fine.", Model, new AiUsage(0, 0, 0, 0m)));
    }

    private static async Task<Character> DraftAsync(TestServices services)
    {
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();
        return await services.Get<CharacterStudio>(scope).AddAsync("Dishu", "A boy of about 6 in a red polo shirt with an elephant.", isBrand: true, null);
    }

    [Fact]
    public async Task Four_views_are_drawn_and_checked_with_costs_that_belong_to_no_book()
    {
        await using var services = new TestServices(database);
        var dishu = await DraftAsync(services);

        using var scope = services.Scope();
        var studio = services.Get<CharacterStudio>(scope);
        await studio.MakePicturesAsync(dishu.Id);
        await studio.MakePicturesAsync(dishu.Id); // nothing missing: no more calls

        var pictures = await studio.PicturesAsync(dishu.Id);
        Assert.Equal(["front", "side", "full-body", "expressions"], CharacterStudio.Views.Select(v => v.Key).Where(pictures.ContainsKey));
        Assert.All(pictures.Values, a =>
        {
            Assert.Equal((AssetKind.CharacterReference, "character.sheet", true), (a.Kind, a.PromptKey, a.CheckPassed));
            Assert.Null(a.BookId);
            Assert.Contains("A boy of about 6 in a red polo shirt with an elephant.", a.Prompt);
            Assert.True(File.Exists(Path.Combine(services.FilesRoot, a.FilePath)));
        });

        var costs = await services.Db(scope).Costs.ToListAsync();
        Assert.Equal(8, costs.Count); // 4 pictures and 4 checks
        Assert.All(costs, c => Assert.Null(c.BookId));
        Assert.Contains(costs, c => c.Purpose == "character Dishu v1: front");
    }

    [Fact]
    public async Task The_monthly_limit_stops_the_pictures_and_says_why()
    {
        await using var services = new TestServices(database, new()
        {
            ["Ai:FakeCostUsd"] = "1",            // ₹90 a call
            ["Spending:MonthlyLimitInr"] = "100",
        });
        var dishu = await DraftAsync(services);

        using var scope = services.Scope();
        var studio = services.Get<CharacterStudio>(scope);
        var stop = await Assert.ThrowsAsync<InvalidOperationException>(() => studio.MakePicturesAsync(dishu.Id));

        Assert.Contains("limit", stop.Message, StringComparison.OrdinalIgnoreCase);
        Assert.True((await studio.PicturesAsync(dishu.Id)).Count <= 1);
    }

    [Fact]
    public async Task A_view_can_be_redrawn_up_to_the_limit_and_old_pictures_stay()
    {
        await using var services = new TestServices(database);
        var dishu = await DraftAsync(services);

        using var scope = services.Scope();
        var studio = services.Get<CharacterStudio>(scope);
        var store = services.Get<AppSettings>(scope);
        await store.SaveSpendLimitsAsync(await store.GetSpendLimitsAsync() with { MaxRedosPerPage = 2 });
        await studio.MakePicturesAsync(dishu.Id);

        await studio.RedrawAsync(dishu.Id, "front", "bigger smile");
        await studio.RedrawAsync(dishu.Id, "front", null);
        await Assert.ThrowsAsync<InvalidOperationException>(() => studio.RedrawAsync(dishu.Id, "front", null));

        var front = (await studio.PicturesAsync(dishu.Id))["front"];
        Assert.Equal(2, front.RedoCount);
        Assert.Equal(3, await services.Db(scope).Assets.CountAsync(a => a.CharacterId == dishu.Id && a.View == "front"));
        Assert.Contains(await services.Db(scope).Assets.Select(a => a.Prompt).ToListAsync(), p => p.EndsWith("Change from the last try: bigger smile"));
    }

    [Fact]
    public async Task The_owner_can_accept_a_picture_that_failed_its_check()
    {
        await using var services = new TestServices(database, configure: s => s.AddScoped<IVisionModel>(_ => new FailingFirstVision(1)));
        var dishu = await DraftAsync(services);

        using var scope = services.Scope();
        var studio = services.Get<CharacterStudio>(scope);
        await studio.MakePicturesAsync(dishu.Id);
        var failed = (await studio.PicturesAsync(dishu.Id)).Single(p => p.Value.CheckPassed == false);
        var reason = failed.Value.CheckNotes!;
        await Assert.ThrowsAsync<InvalidOperationException>(() => studio.AcceptPictureAsync(dishu.Id, "side", "owner"));

        await studio.AcceptPictureAsync(dishu.Id, failed.Key, "owner");
        var accepted = (await studio.PicturesAsync(dishu.Id))[failed.Key];
        Assert.Equal((failed.Value.Id, true), (accepted.Id, accepted.CheckPassed));
        Assert.StartsWith("Accepted by owner", accepted.CheckNotes);
        Assert.Contains(reason, accepted.CheckNotes);
        await studio.ApproveAsync(dishu.Id, "owner");
        await Assert.ThrowsAsync<InvalidOperationException>(() => studio.AcceptPictureAsync(dishu.Id, failed.Key, "owner"));
    }

    [Fact]
    public async Task A_redraw_after_a_failed_check_says_what_was_wrong()
    {
        await using var services = new TestServices(database, configure: s => s.AddScoped<IVisionModel>(_ => new FailingFirstVision(1)));
        var dishu = await DraftAsync(services);

        using var scope = services.Scope();
        var studio = services.Get<CharacterStudio>(scope);
        await studio.MakePicturesAsync(dishu.Id);
        var failed = (await studio.PicturesAsync(dishu.Id)).Single(p => p.Value.CheckPassed == false);
        await studio.RedrawAsync(dishu.Id, failed.Key, "bigger smile");
        var redrawn = (await studio.PicturesAsync(dishu.Id))[failed.Key];
        Assert.EndsWith($"Change from the last try: bigger smile. The last try was wrong: {failed.Value.CheckNotes}", redrawn.Prompt);
    }

    [Fact]
    public async Task A_failed_check_blocks_approval_until_the_view_is_redrawn()
    {
        await using var services = new TestServices(database, configure: s => s.AddScoped<IVisionModel>(_ => new FailingFirstVision(1)));
        var dishu = await DraftAsync(services);

        using (var scope = services.Scope())
        {
            var studio = services.Get<CharacterStudio>(scope);
            await Assert.ThrowsAsync<InvalidOperationException>(() => studio.ApproveAsync(dishu.Id, "owner")); // no pictures yet
            await studio.MakePicturesAsync(dishu.Id);
        }

        // A new scope makes a new vision model, so count failures across one scope only.
        using (var scope = services.Scope())
        {
            var studio = services.Get<CharacterStudio>(scope);
            var pictures = await studio.PicturesAsync(dishu.Id);
            var failed = Assert.Single(pictures.Values, a => a.CheckPassed == false);
            Assert.Equal("Has letters on the shirt.", failed.CheckNotes);

            var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => studio.ApproveAsync(dishu.Id, "owner"));
            Assert.Contains("didn't pass", refused.Message);
        }
    }

    [Fact]
    public async Task Approving_locks_the_version_and_its_pictures()
    {
        await using var services = new TestServices(database);
        var dishu = await DraftAsync(services);

        using var scope = services.Scope();
        var studio = services.Get<CharacterStudio>(scope);
        await studio.MakePicturesAsync(dishu.Id);
        await studio.ApproveAsync(dishu.Id, "owner");

        var locked = await services.Db(scope).Characters.AsNoTracking().SingleAsync(c => c.Id == dishu.Id);
        Assert.Equal((CharacterState.Locked, "owner"), (locked.State, locked.ApprovedBy));
        Assert.Equal((await studio.PicturesAsync(dishu.Id))["front"].Id, locked.ReferenceAssetId);
        await Assert.ThrowsAsync<InvalidOperationException>(() => studio.RedrawAsync(dishu.Id, "front", null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => studio.MakePicturesAsync(dishu.Id));

        // The next version starts with no pictures of its own.
        var next = await studio.NewVersionAsync(dishu.Id);
        Assert.Empty(await studio.PicturesAsync(next.Id));
    }
}
