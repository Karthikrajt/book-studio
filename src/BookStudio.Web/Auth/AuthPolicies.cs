using System.Security.Claims;

namespace BookStudio.Web.Auth;

/// <summary>Sign-in rules. Every page needs a signed-in user who also passed the authenticator code.</summary>
public static class AuthPolicies
{
    /// <summary>Signed in with a password only. Used for the authenticator set-up page.</summary>
    public const string PasswordOnly = "PasswordOnly";

    /// <summary>The claim Identity adds after a two-factor sign-in.</summary>
    public const string AmrClaim = "amr";
    public const string MfaValue = "mfa";

    /// <summary>True when the user signed in with both the password and the authenticator code.</summary>
    public static bool HasPassedTwoFactor(ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true && user.HasClaim(AmrClaim, MfaValue);
}
