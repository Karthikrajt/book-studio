using System.Security.Claims;
using BookStudio.Infrastructure.Publishing;

namespace BookStudio.Web.Auth;

/// <summary>The two stops of the Etsy sign-in: /etsy/connect sends the owner to Etsy, and Etsy sends them back to
/// /etsy/callback with a one-time code. Both need the owner's full sign-in (password and authenticator), like every
/// page, and the connection itself checks that it is the admin account.</summary>
public static class EtsyEndpoints
{
    public static IEndpointRouteBuilder MapEtsyEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/etsy/connect", async (HttpContext http, EtsyConnection etsy, CancellationToken cancellationToken) =>
        {
            var (url, problem) = await etsy.BeginAsync(UserId(http), Callback(http), cancellationToken);
            return url is not null ? Results.Redirect(url) : Results.LocalRedirect("~/settings?etsy=" + (problem?.StartsWith("Only", StringComparison.Ordinal) == true ? "owner-only" : "keys-missing") + "#etsy");
        });

        endpoints.MapGet(EtsyConnection.CallbackPath, async (HttpContext http, EtsyConnection etsy, string? code, string? state, string? error, CancellationToken cancellationToken) =>
        {
            var by = http.User.Identity?.Name ?? "owner";
            var problem = await etsy.CompleteAsync(UserId(http), by, code, state, error, Callback(http), cancellationToken);
            return Results.LocalRedirect(problem is null ? "~/settings?etsy=connected#etsy" : "~/settings?etsy=failed#etsy");
        });

        return endpoints;
    }

    /// <summary>The callback address the owner registers with Etsy, such as https://203.0.113.5/etsy/callback.
    /// It has no /studio in it, so an address registered before the move still works: it is sent on.</summary>
    public static string Callback(HttpContext http) => $"{http.Request.Scheme}://{http.Request.Host}{EtsyConnection.CallbackPath}";

    private static string UserId(HttpContext http) => http.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
}
