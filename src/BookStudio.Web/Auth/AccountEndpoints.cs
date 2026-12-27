using BookStudio.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace BookStudio.Web.Auth;

/// <summary>Sign-in endpoints that must run as plain HTTP requests (they change the sign-in cookie).</summary>
public static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder endpoints)
    {
        // Sign out. A form post with an antiforgery token, so another site can't sign you out.
        endpoints.MapPost("/account/logout", async (SignInManager<AppUser> signInManager, [FromForm] string? returnUrl) =>
        {
            await signInManager.SignOutAsync();
            return TypedResults.LocalRedirect("~/account/login");
        }).RequireAuthorization(AuthPolicies.PasswordOnly);

        return endpoints;
    }

    /// <summary>Only Book Studio's own addresses are followed after sign-in, so a link can't send you to another site.</summary>
    public static string SafeReturnUrl(string? returnUrl) =>
        returnUrl is not null && returnUrl.StartsWith(SiteAddress.Studio + "/", StringComparison.Ordinal) && !returnUrl.Contains('\\')
            ? returnUrl
            : SiteAddress.Studio + "/";
}
