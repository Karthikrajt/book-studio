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

    [Fact]
    public async Task A_live_book_can_be_added_with_its_own_approval_and_nothing_else_changes()
    {
        var gumroad = new Shop();
        await using var services = await ConnectedAsync(gumroad);
        var bookId = await BookAsync(services, store: Store.Etsy);
        using (var scope = services.Scope())
        {
            // Not approved at Gate 3 yet, so it can't be added.
            Assert.Null(await services.Get<SellOnGumroad>(scope).PrepareAsync(bookId));
        }

        await ApproveAsync(services, bookId, []);
        await RunAsync(services); // a pretend Etsy draft
        await WithPublisherAsync(services, p => p.MarkLiveAsync(bookId));
        Assert.Empty(gumroad.Products);

        using (var scope = services.Scope())
        {
            var sell = services.Get<SellOnGumroad>(scope);
            var (listing, plan) = (await sell.PrepareAsync(bookId))!.Value;
            Assert.True(plan.GoesLive);
            Assert.Equal(5m, listing.Price);
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => sell.ApproveAsync(bookId, "No statement", [], 5, true, "owner"));
            Assert.Contains("AI statement", error.Message);
            await Assert.ThrowsAsync<InvalidOperationException>(() => sell.ApproveAsync(bookId, listing.Description, [], 5, false, "owner"));
        }

        using (var scope = services.Scope())
        {
            var sell = services.Get<SellOnGumroad>(scope);
            var (listing, _) = (await sell.PrepareAsync(bookId))!.Value;
            await sell.ApproveAsync(bookId, listing.Description, ["kites"], 6, true, "owner");
        }

        await RunAsync(services);
        var product = Assert.Single(gumroad.Products).Value;
        Assert.True(product.OnSale);
        Assert.Contains("price=600", product.Created);
        using var check = services.Scope();
        var db = services.Db(check);
        var book = await db.Books.Include(b => b.Listings).Include(b => b.Approvals).SingleAsync(b => b.Id == bookId);
        Assert.Equal(BookStatus.Live, book.Status);
        Assert.Equal(3, book.Listings.Single(l => l.Store == Store.Etsy).Price);
        Assert.Contains(book.Approvals, a => a.Gate == 3 && a.Note == "Gumroad added. Gumroad goes live by itself.");
        Assert.Equal(1, (await db.PlatformQuotas.SingleAsync(q => q.Store == Store.Gumroad)).Used);
        Assert.Null(await services.Get<SellOnGumroad>(check).PrepareAsync(bookId)); // only once
    }

    [Fact]
    public async Task Sales_are_counted_once_and_refunds_are_taken_out()
    {
        var gumroad = new Shop();
        await using var services = await ConnectedAsync(gumroad);
        var bookId = await BookAsync(services);
        await ApproveAsync(services, bookId, [Store.Gumroad]);
        await RunAsync(services);
        gumroad.Sales.Add("""{"id":"s1","product_id":"p1","price":500,"quantity":1,"created_at":"2026-12-22T23:30:00Z","email":"buyer@example.com","full_name":"A Buyer","refunded":false}""");
        gumroad.Sales.Add("""{"id":"s2","product_id":"p1","price":1000,"quantity":2,"created_at":"2026-12-22T08:00:00Z"}""");
        gumroad.Sales.Add("""{"id":"s3","product_id":"p1","price":500,"quantity":1,"created_at":"2026-12-21T08:00:00Z","refunded":true}""");
        gumroad.Sales.Add("""{"id":"s4","product_id":"other","price":900,"quantity":1,"created_at":"2026-12-20T08:00:00Z"}""");

        Assert.StartsWith("3 new sale(s) imported; 1 for products", await ImportAsync(services));
        Assert.Equal("No new Gumroad sales.", await ImportAsync(services));
        using (var scope = services.Scope())
        {
            var db = services.Db(scope);
            var sales = await db.Sales.OrderBy(s => s.StoreLineId).ToListAsync();
            Assert.Equal(["s1", "s2", "s4"], sales.Select(s => s.StoreLineId));
            Assert.Equal([bookId, bookId, null], sales.Select(s => s.BookId));
            Assert.Equal((10m, 2, new DateOnly(2026, 12, 22)), (sales[1].Revenue, sales[1].Units, sales[1].Date));
            Assert.All(await db.Alerts.Select(a => a.Message).ToListAsync(), m => Assert.DoesNotContain("uyer", m));
        }

        gumroad.Sales[0] = gumroad.Sales[0].Replace("\"refunded\":false", "\"refunded\":true", StringComparison.Ordinal);
        Assert.Contains("1 refunded sale(s) taken out", await ImportAsync(services));
        using var after = services.Scope();
        Assert.Equal(2, await services.Db(after).Sales.CountAsync());
    }

    private static async Task<string> ImportAsync(TestServices services)
    {
        using var scope = services.Scope();
        return await services.Get<GumroadSalesImporter>(scope).ImportAsync();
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
    private static async Task<Guid> BookAsync(TestServices services, string description = "Pages & more.\n\n" + Statement, Store store = Store.Gumroad)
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
            Store = store, Format = BookFormat.PrintablePdf, Title = book.Title, Description = description, Price = store == Store.Gumroad ? 5 : 3,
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
        public List<string> Sales { get; } = [];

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
                case "sales":
                    // Two sales a page, newest first.
                    Assert.Contains("after=2026-09-24", request.RequestUri.Query);
                    var start = request.RequestUri.Query.Split("page_key=") is [_, var key] ? int.Parse(key, System.Globalization.CultureInfo.InvariantCulture) : 0;
                    var more = start + 2 < Sales.Count ? $",\"next_page_key\":\"{start + 2}\"" : "";
                    return Answer("{\"success\":true,\"sales\":[" + string.Join(',', Sales.Skip(start).Take(2)) + "]" + more + "}");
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
