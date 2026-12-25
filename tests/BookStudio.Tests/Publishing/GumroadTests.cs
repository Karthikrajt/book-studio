using System.Net;
using System.Text;
using BookStudio.Infrastructure.Identity;
using BookStudio.Infrastructure.Publishing;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Publishing;

/// <summary>Phase 28, US1: the Gumroad token and the test upload. Gumroad is a fake: no test calls the real store.</summary>
public sealed class GumroadTests : IAsyncLifetime
{
    private const string Token = "tokenABCDEFGHIJKLMNOPQRST9876";
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    [Fact]
    public async Task Only_a_token_Gumroad_accepts_is_saved_and_it_is_encrypted()
    {
        var gumroad = new FakeGumroad();
        await using var services = Services(gumroad);
        var (owner, other) = await UsersAsync(services);
        using var scope = services.Scope();
        var connection = services.Get<GumroadConnection>(scope);

        Assert.Contains("Only the owner", await connection.SaveTokenAsync(Token, other, "Spouse"));
        Assert.Contains("doesn't look like", await connection.SaveTokenAsync("two words here, not a token", owner, "Owner"));
        Assert.Empty(gumroad.Calls);
        Assert.Contains("doesn't accept this token", await connection.SaveTokenAsync(Token + "X", owner, "Owner"));
        Assert.False((await connection.GetAsync()).Connected);

        Assert.Null(await connection.SaveTokenAsync($" {Token} ", owner, "Owner"));
        var view = await connection.GetAsync();
        Assert.True(view.Connected);
        Assert.Equal("Dhi-Ruv", view.AccountName);
        Assert.Equal("9876", view.TokenHint);
        var row = await services.Db(scope).Settings.AsNoTracking().SingleAsync(s => s.Key == GumroadConnection.Key);
        Assert.DoesNotContain(Token, row.Value);

        Assert.Contains("Only the owner", await connection.DisconnectAsync(other, "Spouse"));
        Assert.Null(await connection.DisconnectAsync(owner, "Owner"));
        Assert.Null(await connection.TokenAsync());
    }

    [Fact]
    public async Task The_test_upload_makes_a_complete_draft_and_deletes_it()
    {
        var gumroad = new FakeGumroad();
        await using var services = Services(gumroad);
        var owner = await ConnectedAsync(services);
        var report = await RunAsync(services, owner);

        Assert.True(report.Passed, string.Join("; ", report.Steps.Select(s => $"{s.Name}: {s.Problem}")));
        Assert.Equal(7, report.Steps.Count);
        Assert.Contains("files[1]", report.Holds);
        Assert.Empty(gumroad.Products);
        Assert.DoesNotContain(gumroad.Calls, c => c.Path.EndsWith("/enable", StringComparison.Ordinal));
        Assert.Contains("price=500", gumroad.Calls.Single(c => c is { Method: "POST", Path: "/v2/products" }).Body);

        // The file storage never sees the token.
        Assert.Equal(3, gumroad.Calls.Count(c => c.Path.StartsWith("/put/", StringComparison.Ordinal)));
        Assert.All(gumroad.Calls, c => Assert.Equal(!c.Path.StartsWith("/put/", StringComparison.Ordinal), c.HadToken));

        using var scope = services.Scope();
        Assert.True((await services.Get<GumroadConnection>(scope).GetAsync()).LastTest!.Passed);
    }

    [Theory]
    [InlineData("POST /v2/products", "Make a draft product")]
    [InlineData("POST /v2/files/presign", "Upload a PDF")]
    [InlineData("PUT /put/file", "Upload a PDF")]
    [InlineData("POST /v2/files/complete", "Upload a PDF")]
    [InlineData("PUT /v2/products/p1", "Add the PDF to the product")]
    [InlineData("POST /v2/direct_uploads", "Add a cover picture")]
    [InlineData("PUT /put/picture", "Add a cover picture")]
    [InlineData("POST /v2/products/p1/covers", "Add a cover picture")]
    [InlineData("POST /v2/products/p1/thumbnail", "Add the small square picture")]
    [InlineData("GET /v2/products/p1", "Read the product back")]
    public async Task A_failed_step_is_named_and_no_test_product_is_left(string failing, string step)
    {
        var gumroad = new FakeGumroad { Failing = failing };
        await using var services = Services(gumroad);
        var owner = await ConnectedAsync(services);
        var report = await RunAsync(services, owner);

        Assert.False(report.Passed);
        var stopped = Assert.Single(report.Steps, s => s.Problem is not null);
        Assert.Equal(step, stopped.Name);
        Assert.DoesNotContain("signature", stopped.Problem);
        Assert.Empty(gumroad.Products);
    }

    [Fact]
    public async Task A_test_product_that_cannot_be_deleted_is_reported()
    {
        var gumroad = new FakeGumroad { Failing = "DELETE /v2/products/p1" };
        await using var services = Services(gumroad);
        var owner = await ConnectedAsync(services);
        var report = await RunAsync(services, owner);
        Assert.False(report.Passed);
        Assert.Contains("yourself in Gumroad", report.Steps[^1].Problem);
    }

    [Fact]
    public async Task Only_the_owner_can_run_the_test_and_a_new_token_needs_a_new_test()
    {
        var gumroad = new FakeGumroad();
        await using var services = Services(gumroad);
        var owner = await ConnectedAsync(services);
        await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(services, "someone-else"));
        await RunAsync(services, owner);
        using var scope = services.Scope();
        var connection = services.Get<GumroadConnection>(scope);
        Assert.Null(await connection.SaveTokenAsync(Token, owner, "Owner"));
        Assert.Null((await connection.GetAsync()).LastTest);
    }

    private TestServices Services(FakeGumroad gumroad) =>
        new(database, null, s => s.AddHttpClient<GumroadConnection>().ConfigurePrimaryHttpMessageHandler(() => gumroad));

    private static async Task<(string Owner, string Other)> UsersAsync(TestServices services)
    {
        using var scope = services.Scope();
        var db = services.Db(scope);
        var owner = new AppUser { UserName = "owner@example.com", DisplayName = "Owner", CreatedAt = DateTimeOffset.UtcNow.AddDays(-1) };
        var other = new AppUser { UserName = "other@example.com", DisplayName = "Spouse", CreatedAt = DateTimeOffset.UtcNow };
        db.Users.AddRange(owner, other);
        await db.SaveChangesAsync();
        return (owner.Id, other.Id);
    }

    private static async Task<string> ConnectedAsync(TestServices services)
    {
        var (owner, _) = await UsersAsync(services);
        using var scope = services.Scope();
        Assert.Null(await services.Get<GumroadConnection>(scope).SaveTokenAsync(Token, owner, "Owner"));
        return owner;
    }

    private static async Task<GumroadTestReport> RunAsync(TestServices services, string userId)
    {
        using var scope = services.Scope();
        return await services.Get<GumroadUploadTest>(scope).RunAsync(userId);
    }

    /// <summary>Remembers products like Gumroad does. A failing call answers 200 with "success": false, as Gumroad
    /// often does; the file storage answers 403.</summary>
    private sealed class FakeGumroad : HttpMessageHandler
    {
        public string? Failing { get; init; }
        public HashSet<string> Products { get; } = [];
        public List<(string Method, string Path, string Body, bool HadToken)> Calls { get; } = [];
        private int files;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            var body = request.Content is null ? "" : Uri.UnescapeDataString(await request.Content.ReadAsStringAsync(cancellationToken));
            var token = request.Headers.Authorization?.Parameter;
            Calls.Add((request.Method.Method, path, body, token is not null));
            var call = $"{request.Method.Method} {path}";
            if (path.StartsWith("/put/", StringComparison.Ordinal))
            {
                var stored = new HttpResponseMessage(call == Failing ? HttpStatusCode.Forbidden : HttpStatusCode.OK);
                stored.Headers.TryAddWithoutValidation("ETag", "\"etag-1\"");
                return stored;
            }

            if (token != Token)
            {
                return new HttpResponseMessage(HttpStatusCode.Unauthorized);
            }

            if (call == Failing)
            {
                return Answer("""{"success":false,"message":"It broke."}""");
            }

            switch (call)
            {
                case "GET /v2/user":
                    return Answer("""{"success":true,"user":{"name":"Dhi-Ruv"}}""");
                case "POST /v2/products":
                    Products.Add("p1");
                    return Answer("""{"success":true,"product":{"id":"p1","published":false}}""");
                case "POST /v2/files/presign":
                    return Answer("""{"success":true,"upload_id":"u1","key":"k1","file_url":"https://files.example/raw","parts":[{"part_number":1,"presigned_url":"https://files.example/put/file?signature=x"}]}""");
                case "POST /v2/files/complete":
                    Assert.Contains("parts[][part_number]=1&parts[][etag]=\"etag-1\"", body);
                    return Answer("""{"success":true,"file_url":"https://files.example/done.pdf"}""");
                case "PUT /v2/products/p1":
                    Assert.Contains("files[][url]=https://files.example/done.pdf", body);
                    files = 1;
                    return Answer("""{"success":true,"product":{"id":"p1"}}""");
                case "POST /v2/direct_uploads":
                    return Answer("""{"signed_id":"blob-1","direct_upload":{"url":"https://files.example/put/picture?signature=x","headers":{"Content-Type":"image/png","Content-MD5":"abc"}}}""");
                case "POST /v2/products/p1/covers" or "POST /v2/products/p1/thumbnail":
                    Assert.Contains("signed_blob_id=blob-1", body);
                    return Answer("""{"success":true}""");
                case "GET /v2/products/p1":
                    return Answer("""{"success":true,"product":{"id":"p1","published":false,"files":[FILES]}}""".Replace("FILES", files == 1 ? "{}" : "", StringComparison.Ordinal));
                case "DELETE /v2/products/p1":
                    Products.Remove("p1");
                    return Answer("""{"success":true}""");
                default:
                    return new HttpResponseMessage(HttpStatusCode.NotFound);
            }
        }

        private static HttpResponseMessage Answer(string json) => new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }
}
