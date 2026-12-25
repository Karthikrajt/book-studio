using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Identity;
using BookStudio.Infrastructure.Publishing;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Publishing;

/// <summary>Phase 26, US3: an Etsy upload that fails anywhere carries on with the same listing.</summary>
public sealed class EtsyUploadTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    // The uploads in order: the listing, 3 pictures (cover and 2 pages), 2 files (Letter and A4).
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public async Task A_failure_at_any_step_ends_with_one_complete_listing(int failingPost)
    {
        var etsy = new StatefulEtsy { FailAtPost = failingPost };
        await using var services = await ConnectedAsync(etsy);
        var jobId = await QueuedJobAsync(services);

        await RunAsync(services);
        var job = await JobAsync(services, jobId);
        Assert.Equal(PublishJobStatus.Scheduled, job.Status);
        Assert.Contains("500", job.Error);
        Assert.Equal(failingPost > 1, job.StoreId is not null);

        services.Clock.Advance(TimeSpan.FromMinutes(61));
        await RunAsync(services);
        job = await JobAsync(services, jobId);
        Assert.Equal(PublishJobStatus.Submitted, job.Status);
        var listing = Assert.Single(etsy.Listings);
        Assert.Equal(listing.Key.ToString(), job.StoreId);
        Assert.Equal([1, 2, 3], listing.Value.Pictures);
        Assert.Equal(["kite-day-a4.pdf", "kite-day-letter.pdf"], listing.Value.Files.Order());
        Assert.Contains("should_auto_renew=false", etsy.CreateBody);
    }

    [Fact]
    public async Task A_draft_deleted_in_Etsy_is_made_again()
    {
        var etsy = new StatefulEtsy { FailAtPost = 3 };
        await using var services = await ConnectedAsync(etsy);
        var jobId = await QueuedJobAsync(services);
        await RunAsync(services);
        etsy.Listings.Clear();

        services.Clock.Advance(TimeSpan.FromMinutes(61));
        await RunAsync(services);
        Assert.Equal(PublishJobStatus.Submitted, (await JobAsync(services, jobId)).Status);
        Assert.Equal([1, 2, 3], Assert.Single(etsy.Listings).Value.Pictures);
    }

    [Fact]
    public async Task After_three_failures_the_owner_can_try_again_within_the_weekly_limit()
    {
        var etsy = new StatefulEtsy { AlwaysFail = true };
        await using var services = await ConnectedAsync(etsy, new() { ["Stores:1:WeeklyCaps:PrintablePdf"] = "1" });
        var jobId = await QueuedJobAsync(services);
        await Assert.ThrowsAsync<InvalidOperationException>(() => RetryAsync(services, jobId));
        for (var i = 0; i < 3; i++)
        {
            await RunAsync(services);
            services.Clock.Advance(TimeSpan.FromMinutes(61));
        }

        Assert.Equal(PublishJobStatus.Failed, (await JobAsync(services, jobId)).Status);

        // Another book took this week's only place, so the retry waits for next week.
        var other = await QueuedJobAsync(services);
        etsy.AlwaysFail = false;
        await RetryAsync(services, jobId);
        var job = await JobAsync(services, jobId);
        Assert.Equal(PublishJobStatus.Scheduled, job.Status);
        Assert.Equal(0, job.Attempts);
        var week = new StoreRule();
        Assert.Equal(week.WeekStart((await JobAsync(services, other)).ScheduledFor).AddDays(7), week.WeekStart(job.ScheduledFor));
        using var scope = services.Scope();
        Assert.All(await services.Db(scope).PlatformQuotas.Where(q => q.Store == Store.Etsy).ToListAsync(), q => Assert.True(q.Used <= 1));
    }

    [Fact]
    public async Task A_file_too_big_for_the_store_is_named_and_nothing_is_uploaded()
    {
        var etsy = new StatefulEtsy();
        await using var services = await ConnectedAsync(etsy, new() { ["Stores:1:MaxFileMegabytes"] = "1" });
        var jobId = await QueuedJobAsync(services, new byte[2 * 1024 * 1024]);
        await RunAsync(services);
        Assert.Contains("kite-day-letter.pdf is 2 MB", (await JobAsync(services, jobId)).Error);
        Assert.Empty(etsy.Listings);
    }

    [Fact]
    public async Task An_approved_automatic_release_goes_live_and_can_be_taken_off()
    {
        var etsy = new StatefulEtsy();
        await using var services = await ConnectedAsync(etsy);
        var jobId = await QueuedJobAsync(services, goesLive: true);
        await RunAsync(services);
        var job = await JobAsync(services, jobId);
        Assert.Equal(PublishJobStatus.Live, job.Status);
        Assert.Equal("active", etsy.States[long.Parse(job.StoreId!)]);
        using (var scope = services.Scope())
        {
            var alert = await services.Db(scope).Alerts.SingleAsync();
            Assert.Contains($"https://www.etsy.com/listing/{job.StoreId}", alert.Message);
            await services.Get<Publisher>(scope).TakeOffAsync(jobId);
        }

        Assert.Equal("inactive", etsy.States[long.Parse(job.StoreId!)]);
        Assert.NotNull((await JobAsync(services, jobId)).HeldAt);
    }

    [Fact]
    public async Task Without_that_approval_the_listing_stays_a_draft()
    {
        var etsy = new StatefulEtsy();
        await using var services = await ConnectedAsync(etsy);
        await SwitchAsync(services, true);
        var jobId = await QueuedJobAsync(services); // approved without the automatic release on the page
        await RunAsync(services);
        Assert.Equal(PublishJobStatus.Submitted, (await JobAsync(services, jobId)).Status);
        Assert.Equal("draft", Assert.Single(etsy.States).Value);
    }

    [Theory]
    [InlineData(true)] // Etsy did it, but the answer was lost
    [InlineData(false)] // Etsy didn't do it
    public async Task A_failed_answer_to_going_live_is_checked_with_Etsy(bool done)
    {
        var etsy = new StatefulEtsy { FailNextPatch = true, PatchDoneAnyway = done };
        await using var services = await ConnectedAsync(etsy);
        var jobId = await QueuedJobAsync(services, goesLive: true);
        await RunAsync(services);
        Assert.Equal(PublishJobStatus.Scheduled, (await JobAsync(services, jobId)).Status);
        services.Clock.Advance(TimeSpan.FromMinutes(61));
        await RunAsync(services);
        Assert.Equal(PublishJobStatus.Live, (await JobAsync(services, jobId)).Status);
        Assert.Equal("active", Assert.Single(etsy.States).Value);
        Assert.Equal(done ? 1 : 2, etsy.Patches);
    }

    [Theory]
    [InlineData("the AI statement")]
    [InlineData("the PDF")]
    [InlineData("the page previews")]
    public async Task Nothing_goes_live_with_something_missing(string missing)
    {
        var etsy = new StatefulEtsy();
        await using var services = await ConnectedAsync(etsy);
        var jobId = await QueuedJobAsync(services, goesLive: true, without: missing);
        await RunAsync(services);
        var job = await JobAsync(services, jobId);
        Assert.Equal(PublishJobStatus.Submitted, job.Status);
        Assert.Contains(missing, job.Error);
        Assert.Equal("draft", Assert.Single(etsy.States).Value);
    }

    [Fact]
    public async Task A_held_release_waits_until_the_owner_lets_it_go()
    {
        var etsy = new StatefulEtsy();
        await using var services = await ConnectedAsync(etsy);
        var jobId = await QueuedJobAsync(services, goesLive: true);
        await WithPublisherAsync(services, p => p.HoldAsync(jobId));
        services.Clock.Advance(TimeSpan.FromDays(9));
        await RunAsync(services);
        Assert.Empty(etsy.Listings);

        await WithPublisherAsync(services, p => p.ReleaseHoldAsync(jobId));
        Assert.Equal(services.Clock.GetUtcNow(), (await JobAsync(services, jobId)).ScheduledFor);
        await RunAsync(services);
        Assert.Equal(PublishJobStatus.Live, (await JobAsync(services, jobId)).Status);
        await Assert.ThrowsAsync<InvalidOperationException>(() => WithPublisherAsync(services, p => p.HoldAsync(jobId)));
    }

    [Fact]
    public async Task Hold_pressed_during_the_upload_still_stops_it()
    {
        var etsy = new StatefulEtsy();
        await using var services = await ConnectedAsync(etsy);
        var jobId = await QueuedJobAsync(services, goesLive: true);
        etsy.OnFileUpload = () => WithPublisherAsync(services, p => p.HoldAsync(jobId));
        await RunAsync(services);
        Assert.Equal("draft", Assert.Single(etsy.States).Value);
        Assert.Equal(PublishJobStatus.Scheduled, (await JobAsync(services, jobId)).Status);
    }

    [Fact]
    public async Task A_lost_connection_fails_the_release_instead_of_pretending()
    {
        await using var services = new TestServices(database);
        var jobId = await QueuedJobAsync(services, goesLive: true);
        await RunAsync(services);
        var job = await JobAsync(services, jobId);
        Assert.Equal(PublishJobStatus.Scheduled, job.Status);
        Assert.Contains("isn't connected", job.Error);
    }

    [Fact]
    public async Task Gate_3_approves_only_what_it_showed()
    {
        var etsy = new StatefulEtsy();
        await using var services = await ConnectedAsync(etsy, new() { ["Stores:1:KeepAsDraft:0"] = "HowToDraw" });
        var bookId = await BookAsync(services, BookStatus.ListingReady);
        var lesson = await BookAsync(services, BookStatus.ListingReady, BookType.HowToDraw);
        var old = await BookAsync(services, BookStatus.ListingReady, without: "the page previews");
        Assert.False((await PlanAsync(services, bookId)).GoesLive); // off until the owner turns it on

        await SwitchAsync(services, true);
        Assert.True((await PlanAsync(services, bookId)).GoesLive);
        Assert.Contains("guides", (await PlanAsync(services, lesson)).WhyDraft);
        Assert.Contains("previews", (await PlanAsync(services, old)).WhyDraft);

        // The page was opened while the switch was off: it showed a draft, so the approval is refused.
        await Assert.ThrowsAsync<InvalidOperationException>(() => ApproveAsync(services, bookId, false));
        await Assert.ThrowsAsync<InvalidOperationException>(() => ApproveAsync(services, lesson, true));
        await ApproveAsync(services, bookId, true);
        await ApproveAsync(services, lesson, false);
        using var scope = services.Scope();
        var db = services.Db(scope);
        Assert.True((await db.PublishJobs.SingleAsync(j => j.Listing!.BookId == bookId)).AutoRelease);
        Assert.False((await db.PublishJobs.SingleAsync(j => j.Listing!.BookId == lesson)).AutoRelease);
        var gate3 = await db.Approvals.Where(a => a.Gate == 3).ToListAsync();
        Assert.Contains("goes live by itself", gate3.Single(a => a.BookId == bookId).Note);
        Assert.Null(gate3.Single(a => a.BookId == lesson).Note);
    }

    [Fact]
    public async Task Gate_3_refuses_a_live_listing_without_the_AI_statement()
    {
        await using var services = await ConnectedAsync(new StatefulEtsy());
        await SwitchAsync(services, true);
        var bookId = await BookAsync(services, BookStatus.ListingReady, without: "the AI statement");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => ApproveAsync(services, bookId, true));
        Assert.Contains("AI statement", error.Message);
    }

    [Fact]
    public async Task Only_the_owner_can_turn_automatic_release_on()
    {
        await using var services = await ConnectedAsync(new StatefulEtsy());
        using var scope = services.Scope();
        var release = services.Get<StoreRelease>(scope);
        Assert.NotNull(await release.SetSwitchAsync(Store.Etsy, true, "someone-else", "Spouse"));
        Assert.False((await release.GetSwitchAsync(Store.Etsy)).On);
        await SwitchAsync(services, true);
        var saved = await release.GetSwitchAsync(Store.Etsy);
        Assert.True(saved.On);
        Assert.Equal("Owner", saved.By);
        Assert.Equal(services.Clock.GetUtcNow(), saved.At);
    }

    private static async Task WithPublisherAsync(TestServices services, Func<Publisher, Task> action)
    {
        using var scope = services.Scope();
        await action(services.Get<Publisher>(scope));
    }

    private static async Task SwitchAsync(TestServices services, bool on)
    {
        using var scope = services.Scope();
        var owner = await services.Db(scope).Users.SingleAsync();
        Assert.Null(await services.Get<StoreRelease>(scope).SetSwitchAsync(Store.Etsy, on, owner.Id, "Owner"));
    }

    private static async Task<ReleasePlan> PlanAsync(TestServices services, Guid bookId)
    {
        using var scope = services.Scope();
        return await services.Get<StoreRelease>(scope).PlanAsync(await services.Db(scope).Books.Include(b => b.Versions).SingleAsync(b => b.Id == bookId), Store.Etsy);
    }

    private static async Task ApproveAsync(TestServices services, Guid bookId, bool goesLive)
    {
        using var scope = services.Scope();
        await services.Get<BookWorkflow>(scope).ApproveListingAsync(bookId, "owner", null, goesLive ? [Store.Etsy] : []);
    }

    private static async Task RunAsync(TestServices services)
    {
        using var scope = services.Scope();
        await services.Get<Publisher>(scope).RunDueAsync();
    }

    private static async Task RetryAsync(TestServices services, Guid jobId)
    {
        using var scope = services.Scope();
        await services.Get<Publisher>(scope).RetryAsync(jobId);
    }

    private static async Task<PublishJob> JobAsync(TestServices services, Guid id)
    {
        using var scope = services.Scope();
        return await services.Db(scope).PublishJobs.AsNoTracking().SingleAsync(j => j.Id == id);
    }

    private async Task<TestServices> ConnectedAsync(StatefulEtsy etsy, Dictionary<string, string?>? settings = null)
    {
        const string callback = "https://203.0.113.7/etsy/callback";
        var services = new TestServices(database, settings, s => s.AddHttpClient<EtsyConnection>().ConfigurePrimaryHttpMessageHandler(() => etsy));
        using var scope = services.Scope();
        var db = services.Db(scope);
        var owner = new AppUser { UserName = "owner@example.com", DisplayName = "Owner", CreatedAt = DateTimeOffset.UtcNow };
        db.Users.Add(owner);
        await db.SaveChangesAsync();
        var connection = services.Get<EtsyConnection>(scope);
        await connection.SaveKeysAsync("abcdefgh12345678", "sharedsecret", owner.Id, "Owner");
        var (url, _) = await connection.BeginAsync(owner.Id, callback);
        var state = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(new Uri(url!).Query)["state"].ToString();
        Assert.Null(await connection.CompleteAsync(owner.Id, "Owner", "code", state, null, callback));
        etsy.Posts = 0;
        return services;
    }

    /// <summary>A book approved at all three gates with a cover, 2 previews and both PDFs, scheduled for Etsy.</summary>
    private static async Task<Guid> QueuedJobAsync(TestServices services, byte[]? letter = null, bool goesLive = false, string? without = null)
    {
        var bookId = await BookAsync(services, BookStatus.Queued, letter: letter, without: without);
        using var scope = services.Scope();
        await services.Get<Publisher>(scope).ScheduleAsync(bookId, goesLive ? [Store.Etsy] : []);
        return (await services.Db(scope).PublishJobs.SingleAsync(j => j.Listing!.BookId == bookId)).Id;
    }

    /// <summary>A book at Gate 3 or already queued, with its files, less what <paramref name="without"/> names.</summary>
    private static async Task<Guid> BookAsync(TestServices services, BookStatus until, BookType type = BookType.Colouring, byte[]? letter = null, string? without = null)
    {
        const string statement = "Made with the help of AI.";
        using var scope = services.Scope();
        var db = services.Db(scope);
        var files = services.Get<IFileStore>(scope);
        var book = new Book { Title = "Kite Day", Type = type };
        foreach (var status in new[] { BookStatus.IdeaApproved, BookStatus.Generating, BookStatus.DraftReady, BookStatus.DraftApproved, BookStatus.ListingReady })
        {
            book.MoveTo(status);
        }

        for (var gate = 1; gate <= (until == BookStatus.Queued ? 3 : 2); gate++)
        {
            book.Approvals.Add(new Approval { Gate = gate, Decision = ApprovalDecision.Approved, By = "owner" });
        }

        if (until == BookStatus.Queued)
        {
            book.MoveTo(BookStatus.ListingApproved);
            book.MoveTo(BookStatus.Queued);
        }

        book.Versions.Add(new BookVersion { Number = 1, PrintablePdfPath = BookFiles.Printable(book.Id, 1) });
        book.Listings.Add(new Listing
        {
            Store = Store.Etsy,
            Format = BookFormat.PrintablePdf,
            Title = book.Title,
            Description = without == "the AI statement" ? "Pages" : "Pages. " + statement,
            Price = 3,
            AiDisclosure = new AiDisclosure { Statement = statement },
        });
        db.Books.Add(book);
        await db.SaveChangesAsync();
        if (without != "the PDF")
        {
            await files.SaveAsync(BookFiles.Printable(book.Id, 1), letter ?? [1]);
            await files.SaveAsync(BookFiles.Printable(book.Id, 1, PrintableSize.A4), [2]);
        }

        await files.SaveAsync(BookFiles.FrontCover(book.Id, 1), [3]);
        if (without != "the page previews")
        {
            await files.SavePreviewsAsync(book.Id, 1, [[4], [5]]);
        }

        return book.Id;
    }

    /// <summary>Keeps listings, pictures and files like Etsy, and fails when told to.</summary>
    private sealed class StatefulEtsy : HttpMessageHandler
    {
        private long next = 700;

        public Dictionary<long, (List<int> Pictures, List<string> Files)> Listings { get; } = [];
        public int Posts { get; set; }
        public int FailAtPost { get; set; }
        public bool AlwaysFail { get; set; }
        public Dictionary<long, string> States { get; } = [];
        public int Patches { get; private set; }
        public bool FailNextPatch { get; set; }
        public bool PatchDoneAnyway { get; set; }
        public Func<Task>? OnFileUpload { get; set; }
        public string CreateBody { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("oauth/token", StringComparison.Ordinal))
            {
                return Json(new { access_token = "12345678.a", refresh_token = "r", expires_in = 3600 });
            }

            if (path.EndsWith("/users/12345678/shops", StringComparison.Ordinal))
            {
                return Json(new { shop_id = 4242, shop_name = "Shop" });
            }

            var post = request.Method == HttpMethod.Post;
            if (post && (++Posts == FailAtPost || AlwaysFail))
            {
                return new HttpResponseMessage(HttpStatusCode.InternalServerError) { Content = new StringContent("busy") };
            }

            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            if (post && path.EndsWith("/shops/4242/listings", StringComparison.Ordinal))
            {
                CreateBody = body;
                Listings[++next] = ([], []);
                States[next] = "draft";
                return Json(new { listing_id = next });
            }

            if (Regex.Match(path, @"/listings/(\d+)$") is { Success: true } one)
            {
                var id = long.Parse(one.Groups[1].Value);
                if (request.Method == HttpMethod.Patch)
                {
                    Patches++;
                    if (!FailNextPatch || PatchDoneAnyway)
                    {
                        States[id] = body.Split("state=")[1];
                    }

                    if (FailNextPatch)
                    {
                        FailNextPatch = false;
                        throw new HttpRequestException("The connection was lost.");
                    }
                }

                return Json(new { state = States[id] });
            }

            var match = Regex.Match(path, @"/listings/(\d+)/(images|files)$");
            if (!match.Success || !Listings.TryGetValue(long.Parse(match.Groups[1].Value), out var listing))
            {
                return new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("{}") };
            }

            var images = match.Groups[2].Value == "images";
            if (!post)
            {
                return images
                    ? Json(new { results = listing.Pictures.Select(rank => new { rank }) })
                    : Json(new { results = listing.Files.Select(filename => new { filename }) });
            }

            if (images)
            {
                listing.Pictures.Add(int.Parse(Regex.Match(body, @"name=""?rank""?\s+(\d+)").Groups[1].Value));
            }
            else
            {
                if (OnFileUpload is { } act)
                {
                    OnFileUpload = null;
                    await act();
                }

                listing.Files.Add(Regex.Match(body, @"filename=""?([\w.-]+)").Groups[1].Value);
            }

            return Json(new { });
        }

        private static HttpResponseMessage Json(object value) =>
            new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json") };
    }
}
