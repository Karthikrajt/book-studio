using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using System.Web;
using BookStudio.Core.Shop;
using BookStudio.Infrastructure.Identity;
using BookStudio.Infrastructure.Shop;
using BookStudio.Tests.Support;
using BookStudio.Web.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BookStudio.Tests.Shop;

/// <summary>The whole web app with a throw-away database, a pretend payment company and a pretend Google.</summary>
public sealed class ShopSite : IAsyncLifetime
{
    private readonly TestDatabase database = new();
    private readonly string folder = Directory.CreateTempSubdirectory("shop-site").FullName;
    private WebApplicationFactory<Program> app = null!;
    public FakeGateway Gateway { get; } = new();
    public PretendGoogle Google { get; } = new();
    public int KidsReadsPerMinute { get; init; } = 100000;

    public async Task InitializeAsync()
    {
        await database.InitializeAsync();
        await Google.StartAsync();
        Directory.CreateDirectory(Path.Combine(folder, "shop"));
        await File.WriteAllTextAsync(Path.Combine(folder, "shop", "index.html"), "<html><head><title>The shop</title><meta name=\"description\" content=\"x\" /><meta name=\"robots\" content=\"noindex\" /></head><body>shop</body></html>");
        await File.WriteAllTextAsync(Path.Combine(folder, "shop", "open.html"), "<html data-shop=\"live\"><head><title>The shop</title><meta name=\"description\" content=\"x\" /><meta name=\"robots\" content=\"noindex\" /></head><body>shop</body></html>");
        await File.WriteAllTextAsync(Path.Combine(folder, "shop", "soon.html"), "<html data-shop=\"soon\"><body>only the countdown</body></html>");
        await File.WriteAllTextAsync(Path.Combine(folder, "shop", "soon-celebration.html"), "<html data-shop=\"soon\"><body>only the wish</body></html>");
        foreach (var name in new[] { "index", "open" })
        {
            foreach (var phase in new[] { "countdown", "celebration" }) await File.WriteAllTextAsync(Path.Combine(folder, "shop", $"{name}-{phase}.html"), (await File.ReadAllTextAsync(Path.Combine(folder, "shop", name + ".html"))).Replace("<body>", $"<body>a {phase} ", StringComparison.Ordinal));
        }

        app = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            foreach (var (key, value) in new Dictionary<string, string>
            {
                ["ConnectionStrings:Default"] = database.ConnectionString, ["Files:Root"] = Path.Combine(folder, "files"), ["Ai:Provider"] = "Fake", ["Setup:CodePath"] = Path.Combine(folder, "code.txt"), ["Shop:Path"] = Path.Combine(folder, "shop"),
                ["Shop:StrictPerMinute"] = "100000", ["Kids:SignInsPerMinute"] = "100000", ["Kids:ReadsPerMinute"] = KidsReadsPerMinute.ToString(System.Globalization.CultureInfo.InvariantCulture), ["Shop:razorpay:Enabled"] = "true", ["Shop:razorpay:KeyId"] = "rzp_test_abc", ["Shop:razorpay:KeySecret"] = ShopWorld.KeySecret, ["Shop:razorpay:WebhookSecret"] = ShopWorld.WebhookSecret,
                ["Shop:google:Enabled"] = "true", ["Shop:google:ClientId"] = PretendGoogle.ClientId, ["Shop:google:ClientSecret"] = "secret", ["Shop:google:Authority"] = Google.Address,
            }) b.UseSetting(key, value);
            b.UseEnvironment("Testing");
            b.ConfigureTestServices(s => s.AddSingleton<IPaymentGateway>(Gateway).AddSingleton<Hangfire.IBackgroundJobClient>(new RecordingJobClient())); // No worker runs here.
        });
        await RunAsync(sp => sp.GetRequiredService<ShopSettingsStore>().SaveAsync(ShopWorld.OpenStore()));
        await RunAsync(sp => sp.GetRequiredService<ShopSettingsStore>().SaveNewYearAsync(new NewYearSettings { OnlyCountdown = false })); // Open for everybody, on every day of the year.
    }

    public async Task DisposeAsync()
    {
        await app.DisposeAsync();
        await Google.DisposeAsync();
        await database.DisposeAsync();
        Directory.Delete(folder, recursive: true);
    }

    public async Task RunAsync(Func<IServiceProvider, Task> work)
    {
        using var scope = app.Services.CreateScope();
        await work(scope.ServiceProvider);
    }

    /// <summary>Every address of the admin's API, with a number in place of each name in it.</summary>
    public List<(string Method, string Path)> AdminAddresses() =>
        [.. Addresses("/api/v1/admin/").Select(a => (a.Method, System.Text.RegularExpressions.Regex.Replace(a.Path, @"\{[^}]+\}", Guid.Empty.ToString())))];

    /// <summary>Every address below this one, as it is written in the code.</summary>
    public List<(string Method, string Path)> Addresses(string below) =>
        [.. from endpoint in app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            let path = "/" + endpoint.RoutePattern.RawText!.Trim('/')
            where path.StartsWith(below, StringComparison.Ordinal)
            from method in endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? []
            select (method, path)];

    /// <summary>A browser with its own cookies, that sends what the shop's own pages send.</summary>
    public HttpClient Browser(bool ownHeader = true)
    {
        var http = app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://shop.test"), AllowAutoRedirect = false });
        if (ownHeader) http.DefaultRequestHeaders.Add("X-Requested-With", "shop");
        return http;
    }

    public async Task<HttpClient> StaffAsync(string role, string? email = null)
    {
        email ??= ShopWorld.NewEmail();
        await RunAsync(async sp =>
        {
            var users = sp.GetRequiredService<UserManager<ShopUser>>();
            var user = new ShopUser { UserName = email, Email = email, DisplayName = role, IsStaff = true, EmailConfirmed = true };
            Assert.True((await users.CreateAsync(user, "long enough")).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
        });
        var http = Browser();
        await http.PostAsync("/api/v1/admin/auth/login", new { email, password = "long enough" }, HttpStatusCode.OK);
        return http;
    }

    /// <summary>A browser signed in to Book Studio, as after the password, and the authenticator code unless told otherwise.</summary>
    public async Task<HttpClient> StudioAsync(string email, bool withCode = true)
    {
        var http = Browser();
        await RunAsync(async sp =>
        {
            var users = sp.GetRequiredService<UserManager<AppUser>>();
            var user = new AppUser { UserName = email, Email = email };
            Assert.True((await users.CreateAsync(user, "Long-Enough-Pass-1")).Succeeded);
            var who = await sp.GetRequiredService<IUserClaimsPrincipalFactory<AppUser>>().CreateAsync(user);
            if (withCode) ((ClaimsIdentity)who.Identity!).AddClaim(new Claim(AuthPolicies.AmrClaim, AuthPolicies.MfaValue));
            var cookie = sp.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(IdentityConstants.ApplicationScheme);
            var ticket = new AuthenticationTicket(who, new AuthenticationProperties { IssuedUtc = DateTimeOffset.UtcNow, ExpiresUtc = DateTimeOffset.UtcNow.AddHours(1) }, IdentityConstants.ApplicationScheme);
            http.DefaultRequestHeaders.Add("Cookie", $"{cookie.Cookie.Name}={cookie.TicketDataFormat.Protect(ticket)}");
        });
        return http;
    }

    /// <summary>Goes to Google and back as this person, and says where the shop sends the browser.</summary>
    public async Task<string> GoogleAsync(HttpClient http, string subject, string email, string purpose = "customer", bool verified = true, Action<Dictionary<string, object>>? spoil = null)
    {
        var start = await http.GetAsync($"/api/v1/auth/google/start?for={purpose}");
        var query = HttpUtility.ParseQueryString(start.Headers.Location!.Query);
        Assert.Equal("S256", query["code_challenge_method"]);
        var code = Google.Expect(subject, email, verified, query["nonce"]!, query["code_challenge"]!, spoil);
        return (await http.GetAsync($"/api/v1/auth/google/callback?code={code}&state={Uri.EscapeDataString(query["state"]!)}")).Headers.Location!.ToString();
    }
}

public static class ShopHttp
{
    public static async Task<JsonElement> PostAsync(this HttpClient http, string url, object body, HttpStatusCode expected) => await ReadAsync(await http.PostAsJsonAsync(url, body), expected);

    public static async Task<JsonElement> GetAsync(this HttpClient http, string url, HttpStatusCode expected) => await ReadAsync(await http.GetAsync(url), expected);

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage answer, HttpStatusCode expected)
    {
        var text = await answer.Content.ReadAsStringAsync();
        Assert.True(answer.StatusCode == expected, $"{answer.RequestMessage?.RequestUri}: {(int)answer.StatusCode} {text}");
        return text.Length == 0 ? default : JsonSerializer.Deserialize<JsonElement>(text);
    }
}

/// <summary>Answers like Google's sign-in server, with its own key.</summary>
public sealed class PretendGoogle : IAsyncDisposable
{
    public const string ClientId = "client.apps.test";
    private readonly RSA key = RSA.Create(2048);
    private readonly Dictionary<string, (Dictionary<string, object> Claims, string Challenge)> codes = [];
    private WebApplication? app;
    public string Address { get; private set; } = "";

    public string Expect(string subject, string email, bool verified, string nonce, string challenge, Action<Dictionary<string, object>>? spoil)
    {
        var claims = new Dictionary<string, object> { ["iss"] = Address, ["aud"] = ClientId, ["sub"] = subject, ["email"] = email, ["email_verified"] = verified, ["name"] = "Goo Gle", ["nonce"] = nonce, ["exp"] = DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds() };
        spoil?.Invoke(claims);
        var code = Guid.NewGuid().ToString("N");
        codes[code] = (claims, challenge);
        return code;
    }

    /// <summary>The signed statement a phone gets from Google directly.</summary>
    public string Statement(string subject, string email, string nonce, bool verified = true, Action<Dictionary<string, object>>? spoil = null)
    {
        codes.Remove(Expect(subject, email, verified, nonce, "", spoil), out var asked);
        asked.Claims["jti"] = Guid.NewGuid().ToString(); // Google never makes the same statement twice.
        return Sign(asked.Claims);
    }

    private string Sign(Dictionary<string, object> claims)
    {
        using var other = RSA.Create(2048);
        var signer = new SigningCredentials(new RsaSecurityKey(claims.Remove("forged") ? other : key) { KeyId = "k1", CryptoProviderFactory = new CryptoProviderFactory { CacheSignatureProviders = false } }, SecurityAlgorithms.RsaSha256);
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(JsonSerializer.Serialize(claims), signer);
    }

    public async Task StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        app = builder.Build();
        app.MapGet("/.well-known/openid-configuration", () => Results.Json(new { issuer = Address, authorization_endpoint = Address + "/auth", token_endpoint = Address + "/token", jwks_uri = Address + "/keys" }));
        app.MapGet("/keys", () => { var p = key.ExportParameters(false); return Results.Json(new { keys = new[] { new { kty = "RSA", use = "sig", alg = "RS256", kid = "k1", n = Base64UrlEncoder.Encode(p.Modulus), e = Base64UrlEncoder.Encode(p.Exponent) } } }); });
        app.MapPost("/token", async (HttpRequest request) =>
        {
            var form = await request.ReadFormAsync();
            var known = codes.Remove(form["code"].ToString(), out var asked);
            if (!known || Base64UrlEncoder.Encode(SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(form["code_verifier"].ToString()))) != asked.Challenge) return Results.Json(new { error = "invalid_grant" }, statusCode: 400);
            return Results.Json(new { access_token = "x", id_token = Sign(asked.Claims) });
        });
        await app.StartAsync();
        Address = app.Urls.First();
    }

    public async ValueTask DisposeAsync()
    {
        if (app is not null) await app.DisposeAsync();
        key.Dispose();
    }
}
