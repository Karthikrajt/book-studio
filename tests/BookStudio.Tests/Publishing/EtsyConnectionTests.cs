using System.Net;
using System.Text;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Identity;
using BookStudio.Infrastructure.Publishing;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Publishing;

/// <summary>The Etsy shop connection: keys saved encrypted by the owner only, the OAuth sign-in with a single-use
/// state, refresh tokens that rotate, real drafts once connected, and a sales import that never counts twice.
/// Etsy itself is a fake: no test calls the real store.</summary>
public sealed class EtsyConnectionTests : IAsyncLifetime
{
    private const string Callback = "https://203.0.113.5/etsy/callback";
    private const string Secret = "s3cretValue99";
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    [Fact]
    public async Task Only_the_owner_saves_keys_and_the_secret_is_stored_encrypted()
    {
        var etsy = new FakeEtsy();
        await using var services = Services(etsy);
        var (admin, other) = await UsersAsync(services);

        using var scope = services.Scope();
        var connection = services.Get<EtsyConnection>(scope);
        Assert.Contains("Only the owner", await connection.SaveKeysAsync("abcdefgh12345678", Secret, other, "Spouse"));
        Assert.Contains("keystring", await connection.SaveKeysAsync("not a key!", Secret, admin, "Owner"));
        Assert.Contains("shared secret", await connection.SaveKeysAsync("abcdefgh12345678", "", admin, "Owner"));
        Assert.Null(await connection.SaveKeysAsync("abcdefgh12345678", Secret, admin, "Owner"));

        var row = await services.Db(scope).Settings.AsNoTracking().SingleAsync(s => s.Key == EtsyConnection.Key);
        Assert.DoesNotContain(Secret, row.Value);
        var view = await connection.GetAsync();
        Assert.True(view.HasKeys);
        Assert.False(view.Connected);
        Assert.Equal("ue99", view.SecretHint);

        // Keeping the same keystring with an empty secret keeps the saved secret.
        Assert.Null(await connection.SaveKeysAsync("abcdefgh12345678", "", admin, "Owner"));
        Assert.True((await connection.GetAsync()).HasKeys);
    }

    [Fact]
    public async Task Connecting_checks_the_state_saves_the_shop_and_the_refresh_token_encrypted()
    {
        var etsy = new FakeEtsy();
        await using var services = Services(etsy);
        var (admin, other) = await UsersAsync(services);

        using var scope = services.Scope();
        var connection = services.Get<EtsyConnection>(scope);
        Assert.Contains("keystring", (await connection.BeginAsync(admin, Callback)).Problem);
        await connection.SaveKeysAsync("abcdefgh12345678", Secret, admin, "Owner");
        Assert.Contains("Only the owner", (await connection.BeginAsync(other, Callback)).Problem);

        var (url, problem) = await connection.BeginAsync(admin, Callback);
        Assert.Null(problem);
        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(new Uri(url!).Query);
        Assert.Equal("abcdefgh12345678", query["client_id"].ToString());
        Assert.Equal(Callback, query["redirect_uri"].ToString());
        Assert.Equal("S256", query["code_challenge_method"].ToString());
        Assert.Contains("transactions_r", query["scope"].ToString());
        var state = query["state"].ToString();

        // A wrong state is refused, and the real one can't be used after that (single use).
        Assert.Contains("Connect Etsy shop again", await connection.CompleteAsync(admin, "Owner", "code-1", "wrong", null, Callback));
        Assert.Contains("Connect Etsy shop again", await connection.CompleteAsync(admin, "Owner", "code-1", state, null, Callback));
        Assert.Empty(etsy.Calls);

        (url, _) = await connection.BeginAsync(admin, Callback);
        state = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(new Uri(url!).Query)["state"].ToString();
        Assert.Null(await connection.CompleteAsync(admin, "Owner", "code-1", state, null, Callback));

        var swap = etsy.Calls.Single(c => c.Path.EndsWith("oauth/token", StringComparison.Ordinal));
        Assert.Contains("grant_type=authorization_code", swap.Body);
        Assert.Contains("code_verifier=", swap.Body);
        Assert.Equal("abcdefgh12345678:" + Secret, etsy.Calls.Single(c => c.Path.Contains("/users/")).ApiKey);

        var view = await connection.GetAsync();
        Assert.True(view.Connected);
        Assert.Equal("4242", view.ShopId);
        Assert.Equal("DhiRuvShop", view.ShopName);
        var row = await services.Db(scope).Settings.AsNoTracking().SingleAsync(s => s.Key == EtsyConnection.Key);
        Assert.DoesNotContain("refresh-1", row.Value);

        // Disconnecting forgets the shop but keeps the keys.
        Assert.Null(await connection.DisconnectAsync(admin, "Owner"));
        view = await connection.GetAsync();
        Assert.False(view.Connected);
        Assert.True(view.HasKeys);
    }

    [Fact]
    public async Task Drafts_are_real_once_connected_and_the_newest_refresh_token_is_kept()
    {
        var etsy = new FakeEtsy();
        await using var services = Services(etsy);
        var (admin, _) = await UsersAsync(services);
        var listing = new Listing { Title = "Onam colouring", Description = "Pages", Price = 3, Keywords = ["onam"], Store = Store.Etsy, Format = BookFormat.PrintablePdf };

        using (var scope = services.Scope())
        {
            var draft = await services.Get<EtsyClient>(scope).CreateDraftAsync(listing, new ListingFiles(null, "x.pdf", null));
            Assert.False(draft.Live);
            Assert.Empty(etsy.Calls);
            await ConnectAsync(services, scope, admin);
        }

        using (var scope = services.Scope())
        {
            var draft = await services.Get<EtsyClient>(scope).CreateDraftAsync(listing, new ListingFiles([1, 2, 3], "x.pdf", [4, 5]));
            Assert.True(draft.Live);
            Assert.Equal("777", draft.StoreId);
            Assert.Contains(etsy.Calls, c => c.Path.EndsWith("/shops/4242/listings", StringComparison.Ordinal) && c.Body.Contains("type=download"));
            Assert.Contains(etsy.Calls, c => c.Path.EndsWith("/listings/777/files", StringComparison.Ordinal));
            Assert.Contains(etsy.Calls, c => c.Path.EndsWith("/listings/777/images", StringComparison.Ordinal));
        }

        using (var scope = services.Scope())
        {
            // The refresh token from the last call (rotated by Etsy) is the one used next.
            await services.Get<EtsyClient>(scope).CreateDraftAsync(listing, new ListingFiles(null, "x.pdf", null));
            var refreshes = etsy.Calls.Where(c => c.Body.Contains("grant_type=refresh_token")).ToList();
            Assert.Contains("refresh_token=refresh-2", refreshes[^1].Body);
        }
    }

    [Fact]
    public async Task Sales_are_imported_once_and_linked_to_the_book()
    {
        var etsy = new FakeEtsy();
        await using var services = Services(etsy);
        var (admin, _) = await UsersAsync(services);
        var bookId = await TestBooks.DraftAsync(services);

        using (var scope = services.Scope())
        {
            Assert.Contains("isn't connected", await services.Get<EtsySalesImporter>(scope).ImportAsync());
            var db = services.Db(scope);
            db.Listings.Add(new Listing { BookId = bookId, Store = Store.Etsy, Format = BookFormat.PrintablePdf, Title = "t", StoreListingId = "555" });
            await db.SaveChangesAsync();
            await ConnectAsync(services, scope, admin);
        }

        using (var scope = services.Scope())
        {
            var note = await services.Get<EtsySalesImporter>(scope).ImportAsync();
            Assert.Contains("2 new order line(s)", note);
            Assert.Contains("1 for listings not made in Book Studio", note);
        }

        using (var scope = services.Scope())
        {
            Assert.Equal("No new Etsy sales.", await services.Get<EtsySalesImporter>(scope).ImportAsync());
            var sales = await services.Db(scope).Sales.AsNoTracking().OrderBy(s => s.StoreLineId).ToListAsync();
            Assert.Equal(2, sales.Count);
            var ours = sales.Single(s => s.StoreItemId == "555");
            Assert.Equal(bookId, ours.BookId);
            Assert.Equal(2, ours.Units);
            Assert.Equal(6.00m, ours.Revenue);
            Assert.Equal("USD", ours.Currency);
            Assert.Equal(new DateOnly(2026, 12, 20), ours.Date);
            Assert.True(ours.RevenueInr > ours.Revenue);
            Assert.Null(sales.Single(s => s.StoreItemId == "999").BookId);
            Assert.NotNull((await services.Get<EtsyConnection>(scope).GetAsync()).LastSalesImportAt);
        }
    }

    private static async Task ConnectAsync(TestServices services, IServiceScope scope, string admin)
    {
        var connection = services.Get<EtsyConnection>(scope);
        await connection.SaveKeysAsync("abcdefgh12345678", Secret, admin, "Owner");
        var (url, _) = await connection.BeginAsync(admin, Callback);
        var state = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(new Uri(url!).Query)["state"].ToString();
        Assert.Null(await connection.CompleteAsync(admin, "Owner", "code-1", state, null, Callback));
    }

    private TestServices Services(FakeEtsy etsy) => new(database, configure: s =>
        s.AddHttpClient<EtsyConnection>().ConfigurePrimaryHttpMessageHandler(() => etsy));

    private static async Task<(string Admin, string Other)> UsersAsync(TestServices services)
    {
        using var scope = services.Scope();
        var db = services.Db(scope);
        var first = new AppUser { UserName = "owner@example.com", DisplayName = "Owner", CreatedAt = DateTimeOffset.UtcNow.AddDays(-2) };
        var second = new AppUser { UserName = "spouse@example.com", DisplayName = "Spouse", CreatedAt = DateTimeOffset.UtcNow };
        db.Users.AddRange(first, second);
        await db.SaveChangesAsync();
        return (first.Id, second.Id);
    }

    /// <summary>Answers like Etsy: tokens (a new refresh token each time), the user's shop, a new listing and two paid orders.</summary>
    private sealed class FakeEtsy : HttpMessageHandler
    {
        private int refreshes;

        public List<(string Path, string Body, string? ApiKey)> Calls { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            var path = request.RequestUri!.AbsolutePath;
            Calls.Add((path, body, request.Headers.TryGetValues("x-api-key", out var keys) ? keys.Single() : null));
            var json = path switch
            {
                _ when path.EndsWith("oauth/token", StringComparison.Ordinal) && body.Contains("authorization_code") =>
                    """{"access_token":"12345678.access-a","refresh_token":"refresh-1","expires_in":3600}""",
                _ when path.EndsWith("oauth/token", StringComparison.Ordinal) =>
                    $$"""{"access_token":"12345678.access-b","refresh_token":"refresh-{{++refreshes + 1}}","expires_in":3600}""",
                "/v3/application/users/12345678/shops" => """{"shop_id":4242,"shop_name":"DhiRuvShop"}""",
                "/v3/application/shops/4242/listings" => """{"listing_id":777}""",
                "/v3/application/shops/4242/receipts" => """
                    {"count":1,"results":[{"receipt_id":1,"created_timestamp":1797724800,"transactions":[
                      {"transaction_id":9001,"listing_id":555,"quantity":2,"price":{"amount":300,"divisor":100,"currency_code":"USD"},"paid_timestamp":1797760800},
                      {"transaction_id":9002,"listing_id":999,"quantity":1,"price":{"amount":450,"divisor":100,"currency_code":"USD"}}
                    ]}]}
                    """,
                _ => "{}",
            };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }
    }
}
