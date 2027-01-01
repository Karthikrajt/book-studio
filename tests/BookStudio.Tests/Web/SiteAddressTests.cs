using BookStudio.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace BookStudio.Tests.Web;

/// <summary>The gift shop is at the main address and Book Studio under /studio (specs/039-shop-address).</summary>
public sealed class SiteAddressTests : IDisposable
{
    private readonly string shop = Directory.CreateTempSubdirectory("shop-test-").FullName;

    public SiteAddressTests()
    {
        File.WriteAllText(Path.Combine(shop, "index.html"), "the shop");
        Directory.CreateDirectory(Path.Combine(shop, "assets"));
        File.WriteAllText(Path.Combine(shop, "assets", "index-abc.js"), "script");
    }

    public void Dispose() => Directory.Delete(shop, recursive: true);

    [Fact]
    public async Task Main_address_shows_the_shop_and_is_checked_at_every_visit()
    {
        var answer = await Ask("/");
        Assert.Equal((200, "the shop"), (answer.Status, answer.Body));
        Assert.Equal("no-cache", answer.Header("Cache-Control"));
    }

    [Fact]
    public async Task Shop_scripts_are_kept_by_the_browser() =>
        Assert.Contains("immutable", (await Ask("/assets/index-abc.js")).Header("Cache-Control"));

    [Theory]
    [InlineData("/studio/", "/studio|/")]
    [InlineData("/studio/books/3", "/studio|/books/3")]
    [InlineData("/health", "|/health")]
    [InlineData("/health/ready", "|/health/ready")]
    [InlineData("/app-ads.txt", "|/app-ads.txt")]
    [InlineData("/version", "|/version")]
    [InlineData("/api/v1/shop", "|/api/v1/shop")]
    public async Task Book_studio_gets_its_own_requests(string path, string expected) =>
        Assert.Equal(expected, (await Ask(path)).Body);

    [Theory]
    [InlineData("/studio", "", "/studio/")]
    [InlineData("/Studio/books", "", "/studio/books")]
    [InlineData("/books/3/review", "?page=2", "/studio/books/3/review?page=2")]
    [InlineData("/account/login", "", "/studio/account/login")]
    [InlineData("/etsy/callback", "?code=a&state=b", "/studio/etsy/callback?code=a&state=b")]
    public async Task Old_and_short_book_studio_links_are_sent_on(string path, string query, string expected)
    {
        var answer = await Ask(path, query);
        Assert.Equal((302, expected), (answer.Status, answer.Header("Location")));
    }

    [Theory]
    [InlineData("/no-such-page")]
    [InlineData("/bookshelf")]
    [InlineData("/studio2")]
    [InlineData("/_blazor")]
    [InlineData("/app.css")]
    [InlineData("/../secret.txt")]
    public async Task Anything_else_at_the_main_address_never_reaches_book_studio(string path) =>
        Assert.Equal((404, "This page doesn't exist."), ((await Ask(path)).Status, (await Ask(path)).Body));

    [Fact]
    public async Task Without_the_shop_the_main_address_opens_book_studio()
    {
        var answer = await Ask("/", folder: Path.Combine(shop, "missing"));
        Assert.Equal((302, "/studio/"), (answer.Status, answer.Header("Location")));
    }

    private sealed record Answer(int Status, string Body, IHeaderDictionary Headers)
    {
        public string Header(string name) => Headers[name].ToString();
    }

    private async Task<Answer> Ask(string path, string query = "", string? folder = null)
    {
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddResponseCompression()
            .AddSingleton<IWebHostEnvironment>(new TestEnvironment())
            .BuildServiceProvider();
        var app = new ApplicationBuilder(services);
        app.UseShopAndStudio(folder ?? shop);
        // Stands in for Book Studio: says which base and page it was asked for.
        app.Run(http => http.Response.WriteAsync($"{http.Request.PathBase}|{http.Request.Path}"));

        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Method = "GET";
        context.Request.Path = path;
        context.Request.QueryString = new QueryString(query);
        using var body = new MemoryStream();
        context.Response.Body = body;
        await app.Build()(context);
        return new(context.Response.StatusCode, System.Text.Encoding.UTF8.GetString(body.ToArray()), context.Response.Headers);
    }

    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "test";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = "";
        public string EnvironmentName { get; set; } = Environments.Production;
    }
}
