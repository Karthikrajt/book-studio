using System.Diagnostics;
using System.Threading.RateLimiting;
using BookStudio.Core.Kids;
using BookStudio.Infrastructure.Kids;
using BookStudio.Web.Shop;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.RateLimiting;

namespace BookStudio.Web.Kids;

/// <summary>The API of the kids' phone app, under /api/mobile. It reads no cookies, so a browser signed in to the shop or
/// to Book Studio opens nothing here (docs/kids-app/E-API-SPECIFICATION.md).</summary>
public static class KidsApi
{
    public const string Root = "/api/mobile";
    public const string ReadLimit = "kids-read", SignInLimit = "kids-sign-in", SaveLimit = "kids-save";

    public static void AddKidsApi(this WebApplicationBuilder builder)
    {
        // Many families share one internet address on India's phone networks, so this is high.
        var perMinute = builder.Configuration.GetValue("Kids:ReadsPerMinute", 600);
        var saves = builder.Configuration.GetValue("Kids:SavesPerMinute", 300);
        var signIns = builder.Configuration.GetValue("Kids:SignInsPerMinute", 30);
        builder.Services.Configure<RateLimiterOptions>(o =>
        {
            o.AddPolicy(ReadLimit, http => PerAddress(http, perMinute));
            o.AddPolicy(SaveLimit, http => PerAddress(http, saves));
            o.AddPolicy(SignInLimit, http => PerAddress(http, signIns));
        });
    }

    private static RateLimitPartition<string> PerAddress(HttpContext http, int perMinute) => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions { PermitLimit = perMinute, Window = TimeSpan.FromMinutes(1) });

    public static bool IsKidsApi(this HttpContext http) => http.Request.Path.StartsWithSegments(Root);

    /// <summary>An answer that something didn't work: a fixed word for the app and a sentence for people.</summary>
    public static IResult Problem(int status, string code, string message) =>
        Results.Problem(message, statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code });

    public static IResult TooFast(HttpContext http)
    {
        http.Response.Headers.RetryAfter = "60";
        return Problem(StatusCodes.Status429TooManyRequests, "slow_down", "Too many requests. Please wait a minute.");
    }

    /// <summary>For everything under /api/mobile: answers in JSON, never a page, and a failure never shows its inside.</summary>
    public static void UseKidsApi(this IApplicationBuilder app) => app.Use(async (http, next) =>
    {
        if (!http.IsKidsApi())
        {
            await next(http);
            return;
        }

        if (http.Features.Get<IStatusCodePagesFeature>() is { } pages)
        {
            pages.Enabled = false;
        }

        var headers = http.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.CacheControl = "no-store"; // An address whose answer may be kept says so itself.
        headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
        try
        {
            await next(http);
        }
        catch (BadHttpRequestException bad) when (!http.Response.HasStarted)
        {
            await Problem(bad.StatusCode, "invalid", "The server couldn't read this request.").ExecuteAsync(http);
        }
        catch (Exception ex) when (!http.Response.HasStarted && !http.RequestAborted.IsCancellationRequested)
        {
            http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("BookStudio.Kids").LogError(ex, "{Method} {Path} failed", http.Request.Method, http.Request.Path);
            await Problem(StatusCodes.Status500InternalServerError, "broken", $"Something went wrong here. Please try again. (Number for support: {Activity.Current?.TraceId.ToString() ?? http.TraceIdentifier})").ExecuteAsync(http);
        }
    });

    public static void MapKidsApi(this WebApplication app)
    {
        // Advertisers look at the address given in the store for who may sell places in the app.
        app.MapGet("/app-ads.txt", async (KidsSettingsStore store, CancellationToken cancellationToken) =>
            (await store.GetAsync(cancellationToken)).AppAds is { } text ? Results.Text(text) : Results.NotFound())
            .AllowAnonymous().RequireRateLimiting(ReadLimit).ExcludeFromDescription();

        var api = app.MapGroup(Root + "/v1").AllowAnonymous().RequireRateLimiting(ReadLimit).ExcludeFromDescription();
        api.MapGet("/config", ConfigAsync);
        api.MapKidsAccounts();
        api.MapKidsLibrary();
        api.MapKidsGames();
        api.MapKidsSync();
        api.MapKidsArtworks();
        api.Map("/{**rest}", () => Problem(StatusCodes.Status404NotFound, "not_found", "There is nothing here."));
    }

    /// <summary>An app the owner no longer supports is asked to update. What is on the phone still opens.</summary>
    public static TBuilder ForNewEnoughApps<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            var settings = await http.RequestServices.GetRequiredService<KidsSettingsStore>().GetAsync(http.RequestAborted);
            return settings.IsTooOld(http.Request.Headers["App-Version"]) ? Problem(StatusCodes.Status426UpgradeRequired, "update_app", "Please update the app.") : await next(context);
        });

    private static async Task<IResult> ConfigAsync(KidsSettingsStore store, GoogleSignIn google, TimeProvider clock, CancellationToken cancellationToken)
    {
        var settings = await store.GetAsync(cancellationToken);
        return Results.Ok(new
        {
            AccountRule = settings.AccountRule.ToString().ToLowerInvariant(),
            GoogleClientId = settings.AccountRule == AccountRule.Off ? null : await google.ClientIdAsync(cancellationToken),
            settings.MinAppVersion,
            ServerTime = clock.GetUtcNow(),
            settings.PhoneVoice,
            Features = new[] { "standard" },
            Badges = BadgeRules.All,
            Ads = new { On = settings.AdPlacesNow.Count > 0, Places = settings.AdPlacesNow, MinSecondsBetween = settings.SecondsBetweenAds },
        });
    }
}
