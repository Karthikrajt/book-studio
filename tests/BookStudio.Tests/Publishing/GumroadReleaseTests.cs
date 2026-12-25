using System.Net;
using System.Text;
using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Identity;
using BookStudio.Infrastructure.Imaging;
using BookStudio.Infrastructure.Layout;
using BookStudio.Infrastructure.Listings;
using BookStudio.Infrastructure.Publishing;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Publishing;

/// <summary>Phase 28, US2: an approved book goes on sale on Gumroad by itself, once and complete.</summary>
public sealed class GumroadReleaseTests : IAsyncLifetime
{
    private const string Token = "tokenABCDEFGHIJKLMNOPQRST9876";
    private const string Statement = "Made with the help of AI.";
    private static readonly byte[] Png = PngWriter.WriteRgb(30, 40, new byte[30 * 40 * 3], 72);
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    [Fact]
    public async Task An_approved_book_goes_on_sale_with_its_files_and_pictures()
    {
        var gumroad = new Shop();
        await using var services = await ConnectedAsync(gumroad);
        var bookId = await BookAsync(services);
        await ApproveAsync(services, bookId, [Store.Gumroad]);
        await RunAsync(services);

        var product = Assert.Single(gumroad.Products).Value;
        Assert.True(product.OnSale);
        Assert.Equal(["kite-day-letter", "kite-day-a4"], product.Files);
        Assert.Equal(3, product.Covers); // the cover and 2 pages
        Assert.Equal(1, product.Thumbnails);
        Assert.Contains("price=500", product.Created);
        Assert.Contains("<p>Pages &amp; more.</p><p>" + Statement + "</p>", product.Created);
        var job = await JobAsync(services, bookId);
        Assert.Equal(PublishJobStatus.Live, job.Status);
        Assert.Equal("https://shop.example/l/p1", Publisher.ListingUrl(job.Listing!));
        using var scope = services.Scope();
        Assert.Contains(await services.Db(scope).Alerts.ToListAsync(), a => a.Message == "Kite Day is live on Gumroad: https://shop.example/l/p1");
        Assert.Contains("Gumroad goes live by itself", (await services.Db(scope).Approvals.SingleAsync(a => a.Gate == 3)).Note);

        await WithPublisherAsync(services, p => p.TakeOffAsync(job.Id));
        Assert.False(product.OnSale);
    }

    // The calls that change something, in order: the product, 2 files (2 calls each), the file list, 3 pictures and
    // the small one (2 calls each), and putting it on sale.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(10)]
    [InlineData(14)]
    [InlineData(15)]
    public async Task A_failure_at_any_step_ends_with_one_complete_product(int failingCall)
    {
        var gumroad = new Shop();
        await using var services = await ConnectedAsync(gumroad);
        var bookId = await BookAsync(services);
        await ApproveAsync(services, bookId, [Store.Gumroad]);
        gumroad.FailAt = gumroad.Changes + failingCall;
        await RunAsync(services);
        Assert.Equal(PublishJobStatus.Scheduled, (await JobAsync(services, bookId)).Status);

        services.Clock.Advance(TimeSpan.FromMinutes(61));
        await RunAsync(services);
        Assert.Equal(PublishJobStatus.Live, (await JobAsync(services, bookId)).Status);
        var product = Assert.Single(gumroad.Products).Value;
        Assert.True(product.OnSale);
        Assert.Equal((2, 3, 1), (product.Files.Count, product.Covers, product.Thumbnails));
    }

    [Fact]
    public async Task A_product_deleted_in_Gumroad_is_made_again_completely()
    {
        var gumroad = new Shop();
        await using var services = await ConnectedAsync(gumroad);
        var bookId = await BookAsync(services);
        await ApproveAsync(services, bookId, [Store.Gumroad]);
        gumroad.FailAt = gumroad.Changes + 10;
        await RunAsync(services);
        gumroad.Products.Clear();
        services.Clock.Advance(TimeSpan.FromMinutes(61));
        await RunAsync(services);
        var product = Assert.Single(gumroad.Products).Value;
        Assert.Equal((2, 3, 1, true), (product.Files.Count, product.Covers, product.Thumbnails, product.OnSale));
    }

    [Fact]
    public async Task Without_a_payout_method_the_book_stays_a_draft_and_says_what_to_do()
    {
        var gumroad = new Shop { NoPayout = true };
        await using var services = await ConnectedAsync(gumroad);
        var bookId = await BookAsync(services);
        await ApproveAsync(services, bookId, [Store.Gumroad]);
        for (var i = 0; i < 3; i++)
        {
            await RunAsync(services);
            services.Clock.Advance(TimeSpan.FromMinutes(61));
        }

        var job = await JobAsync(services, bookId);
        Assert.Equal(PublishJobStatus.Failed, job.Status);
        Assert.Contains("Add PayPal", job.Error);
        Assert.False(Assert.Single(gumroad.Products).Value.OnSale);

        gumroad.NoPayout = false;
        await WithPublisherAsync(services, p => p.RetryAsync(job.Id));
        await RunAsync(services);
        Assert.True(Assert.Single(gumroad.Products).Value.OnSale);
    }

    [Fact]
    public async Task With_the_switch_off_the_book_stops_as_a_finished_draft()
    {
        var gumroad = new Shop();
        await using var services = await ConnectedAsync(gumroad, switchOn: false);
        var bookId = await BookAsync(services);
        await Assert.ThrowsAsync<InvalidOperationException>(() => ApproveAsync(services, bookId, [Store.Gumroad]));
        await ApproveAsync(services, bookId, []);
        await RunAsync(services);
        Assert.Equal(PublishJobStatus.Submitted, (await JobAsync(services, bookId)).Status);
        var product = Assert.Single(gumroad.Products).Value;
        Assert.False(product.OnSale);
        Assert.Equal(2, product.Files.Count);
    }

    [Fact]
    public async Task Gate_3_refuses_a_release_it_did_not_show_or_without_the_AI_statement()
    {
        var gumroad = new Shop();
        await using var services = await ConnectedAsync(gumroad);
        var bookId = await BookAsync(services, description: "Pages");
        await Assert.ThrowsAsync<InvalidOperationException>(() => ApproveAsync(services, bookId, []));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => ApproveAsync(services, bookId, [Store.Gumroad]));
        Assert.Contains("AI statement to the Gumroad description", error.Message);
        Assert.Empty(gumroad.Products);
    }

    [Fact]
    public async Task The_switch_needs_a_test_upload_that_worked()
    {
        var gumroad = new Shop();
        await using var services = await ConnectedAsync(gumroad, switchOn: false, tested: false);
        using var scope = services.Scope();
        var release = services.Get<StoreRelease>(scope);
        var owner = (await services.Db(scope).Users.SingleAsync()).Id;
        Assert.Contains("Try an upload first", await release.SetSwitchAsync(Store.Gumroad, true, owner, "Owner"));
        Assert.True((await services.Get<GumroadUploadTest>(scope).RunAsync(owner)).Passed);
        Assert.Null(await release.SetSwitchAsync(Store.Gumroad, true, owner, "Owner"));
        Assert.False((await release.GetSwitchAsync(Store.Etsy)).On); // each store has its own switch
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Books_get_a_Gumroad_listing_only_when_it_is_connected(bool connected)
    {
        await using var services = connected ? await ConnectedAsync(new Shop()) : new TestServices(database, Rules);
        Guid bookId;
        using (var scope = services.Scope())
        {
            var db = services.Db(scope);
            await services.Get<BookStudio.Infrastructure.Prompts.PromptLibrary>(scope).SeedAsync();
            var book = new Book { Title = "Kite Day", Type = BookType.Colouring };
            To(book, BookStatus.DraftApproved);
            book.Versions.Add(new BookVersion { Number = 1 });
            db.Books.Add(book);
            await db.SaveChangesAsync();
            bookId = book.Id;
            await services.Get<ListingBuilder>(scope).BuildAsync(bookId);
        }

        using var check = services.Scope();
        var listing = await services.Db(check).Listings.SingleOrDefaultAsync(l => l.BookId == bookId && l.Store == Store.Gumroad);
        Assert.Equal(connected, listing is not null);
        if (listing is not null)
        {
            Assert.Equal(5m, listing.Price);
            Assert.True(Publisher.HasAiStatement(listing));
        }
    }

    private static readonly Dictionary<string, string?> Rules = new()
    {
        ["Stores:2:Store"] = "Gumroad",
        ["Stores:2:WeeklyCaps:PrintablePdf"] = "8",
        ["Stores:2:Formats:0"] = "PrintablePdf",
        ["Stores:2:HasApi"] = "true",
    };

    private async Task<TestServices> ConnectedAsync(Shop gumroad, bool switchOn = true, bool tested = true)
    {
        var services = new TestServices(database, Rules, s => s.AddHttpClient<GumroadConnection>().ConfigurePrimaryHttpMessageHandler(() => gumroad));
        using var scope = services.Scope();
        var db = services.Db(scope);
        var owner = new AppUser { UserName = "owner@example.com", DisplayName = "Owner", CreatedAt = DateTimeOffset.UtcNow };
        db.Users.Add(owner);
        await db.SaveChangesAsync();
        var connection = services.Get<GumroadConnection>(scope);
        Assert.Null(await connection.SaveTokenAsync(Token, owner.Id, "Owner"));
        if (tested)
        {
            await connection.SaveTestAsync(new GumroadTestReport(services.Clock.GetUtcNow(), [new("All", null)], null));
        }

        if (switchOn)
        {
            Assert.Null(await services.Get<StoreRelease>(scope).SetSwitchAsync(Store.Gumroad, true, owner.Id, "Owner"));
        }

        return services;
    }

    /// <summary>A book waiting at Gate 3 with a Gumroad listing, its cover, 2 previews and both PDFs.</summary>
    private static async Task<Guid> BookAsync(TestServices services, string description = "Pages & more.\n\n" + Statement)
    {
        using var scope = services.Scope();
        var db = services.Db(scope);
        var files = services.Get<IFileStore>(scope);
        var book = new Book { Title = "Kite Day", Type = BookType.Colouring };
        To(book, BookStatus.ListingReady);
        book.Approvals.Add(new Approval { Gate = 1, Decision = ApprovalDecision.Approved, By = "owner" });
        book.Approvals.Add(new Approval { Gate = 2, Decision = ApprovalDecision.Approved, By = "owner" });
        book.Versions.Add(new BookVersion { Number = 1, PrintablePdfPath = BookFiles.Printable(book.Id, 1) });
        book.Listings.Add(new Listing
        {
            Store = Store.Gumroad, Format = BookFormat.PrintablePdf, Title = book.Title, Description = description, Price = 5,
            AiDisclosure = new AiDisclosure { Statement = Statement },
        });
        db.Books.Add(book);
        await db.SaveChangesAsync();
        await files.SaveAsync(BookFiles.Printable(book.Id, 1), [1]);
        await files.SaveAsync(BookFiles.Printable(book.Id, 1, PrintableSize.A4), [2]);
        await files.SaveAsync(BookFiles.FrontCover(book.Id, 1), Png);
        await files.SavePreviewsAsync(book.Id, 1, [Png, Png]);
        return book.Id;
    }

    private static void To(Book book, BookStatus until)
    {
        foreach (var status in new[] { BookStatus.IdeaApproved, BookStatus.Generating, BookStatus.DraftReady, BookStatus.DraftApproved, BookStatus.ListingReady }.Where(s => s <= until))
        {
            book.MoveTo(status);
        }
    }

    private static async Task ApproveAsync(TestServices services, Guid bookId, List<Store> shown)
    {
        using var scope = services.Scope();
        await services.Get<BookWorkflow>(scope).ApproveListingAsync(bookId, "owner", null, shown);
    }

    private static Task RunAsync(TestServices services) => WithPublisherAsync(services, p => p.RunDueAsync());

    private static async Task WithPublisherAsync(TestServices services, Func<Publisher, Task> action)
    {
        using var scope = services.Scope();
        await action(services.Get<Publisher>(scope));
    }

    private static async Task<PublishJob> JobAsync(TestServices services, Guid bookId)
    {
        using var scope = services.Scope();
        return await services.Db(scope).PublishJobs.AsNoTracking().Include(j => j.Listing).SingleAsync(j => j.Listing!.BookId == bookId);
    }

    private sealed class Product
    {
        public string Created { get; init; } = "";
        public bool OnSale { get; set; }
        public List<string> Files { get; set; } = [];
        public int Covers { get; set; }
        public int Thumbnails { get; set; }
    }

    /// <summary>Keeps products like Gumroad. Every call that changes something is counted and can be made to fail.</summary>
    private sealed class Shop : HttpMessageHandler
    {
        private int next;
        public Dictionary<string, Product> Products { get; } = [];
        public int Changes { get; private set; }
        public int FailAt { get; set; }
        public bool NoPayout { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/put")
            {
                var stored = new HttpResponseMessage(HttpStatusCode.OK);
                stored.Headers.TryAddWithoutValidation("ETag", "\"e\"");
                return stored;
            }

            var body = request.Content is null ? "" : Uri.UnescapeDataString((await request.Content.ReadAsStringAsync(cancellationToken)).Replace('+', ' '));
            if (request.Method != HttpMethod.Get && ++Changes == FailAt)
            {
                return Answer("""{"success":false,"message":"Busy"}""");
            }

            var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries); // v2, products, id, action
            switch (parts[1])
            {
                case "user":
                    return Answer("""{"success":true,"user":{"name":"Shop"}}""");
                case "files":
                    return Answer(parts[2] == "presign"
                        ? """{"success":true,"upload_id":"u","key":"k","parts":[{"part_number":1,"presigned_url":"https://files.example/put"}]}"""
                        : """{"success":true,"file_url":"https://files.example/f"}""");
                case "direct_uploads":
                    return Answer("""{"signed_id":"b","direct_upload":{"url":"https://files.example/put","headers":{}}}""");
            }

            if (parts.Length == 2)
            {
                Products[$"p{++next}"] = new Product { Created = body };
                return Answer("""{"success":true,"product":{"id":"ID"}}""".Replace("ID", $"p{next}", StringComparison.Ordinal));
            }

            if (!Products.TryGetValue(parts[2], out var product))
            {
                return Answer("""{"success":false,"message":"The product was not found."}""");
            }

            switch (parts.Length == 4 ? parts[3] : request.Method.Method)
            {
                case "PUT":
                    product.Files = body.Split('&').Where(p => p.StartsWith("files[][name]=", StringComparison.Ordinal)).Select(p => p.Split('=')[1]).ToList();
                    break;
                case "covers":
                    product.Covers++;
                    break;
                case "thumbnail":
                    product.Thumbnails++;
                    break;
                case "enable" when NoPayout:
                    return Answer("""{"success":false,"message":"You must connect at least one payment method before you can publish this product for sale."}""");
                case "enable":
                    product.OnSale = true;
                    break;
                case "disable":
                    product.OnSale = false;
                    break;
                case "DELETE":
                    Products.Remove(parts[2]);
                    break;
            }

            return Answer("""{"success":true,"product":{"id":"ID","published":ON,"short_url":"https://shop.example/l/ID"}}"""
                .Replace("ID", parts[2], StringComparison.Ordinal).Replace("ON", product.OnSale ? "true" : "false", StringComparison.Ordinal));
        }

        private static HttpResponseMessage Answer(string json) => new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }
}
