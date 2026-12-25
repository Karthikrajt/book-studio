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
    private static async Task<Guid> QueuedJobAsync(TestServices services, byte[]? letter = null)
    {
        using var scope = services.Scope();
        var db = services.Db(scope);
        var files = services.Get<IFileStore>(scope);
        var book = new Book { Title = "Kite Day", Type = BookType.Colouring };
        foreach (var status in new[] { BookStatus.IdeaApproved, BookStatus.Generating, BookStatus.DraftReady, BookStatus.DraftApproved, BookStatus.ListingReady, BookStatus.ListingApproved })
        {
            book.MoveTo(status);
        }

        for (var gate = 1; gate <= 3; gate++)
        {
            book.Approvals.Add(new Approval { Gate = gate, Decision = ApprovalDecision.Approved, By = "owner" });
        }

        book.MoveTo(BookStatus.Queued);
        book.Versions.Add(new BookVersion { Number = 1, PrintablePdfPath = BookFiles.Printable(book.Id, 1) });
        book.Listings.Add(new Listing { Store = Store.Etsy, Format = BookFormat.PrintablePdf, Title = book.Title, Description = "Pages", Price = 3 });
        db.Books.Add(book);
        await db.SaveChangesAsync();
        await files.SaveAsync(BookFiles.Printable(book.Id, 1), letter ?? [1]);
        await files.SaveAsync(BookFiles.Printable(book.Id, 1, PrintableSize.A4), [2]);
        await files.SaveAsync(BookFiles.FrontCover(book.Id, 1), [3]);
        await files.SavePreviewsAsync(book.Id, 1, [[4], [5]]);
        await services.Get<Publisher>(scope).ScheduleAsync(book.Id);
        return (await db.PublishJobs.SingleAsync(j => j.Listing!.BookId == book.Id)).Id;
    }

    /// <summary>Keeps listings, pictures and files like Etsy, and fails when told to.</summary>
    private sealed class StatefulEtsy : HttpMessageHandler
    {
        private long next = 700;

        public Dictionary<long, (List<int> Pictures, List<string> Files)> Listings { get; } = [];
        public int Posts { get; set; }
        public int FailAtPost { get; set; }
        public bool AlwaysFail { get; set; }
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
                return Json(new { listing_id = next });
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
                listing.Files.Add(Regex.Match(body, @"filename=""?([\w.-]+)").Groups[1].Value);
            }

            return Json(new { });
        }

        private static HttpResponseMessage Json(object value) =>
            new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json") };
    }
}
