using System.Security.Claims;
using BookStudio.Web.Auth;

namespace BookStudio.Tests.Auth;

public sealed class SignInTests : IDisposable
{
    private readonly string dir = Directory.CreateTempSubdirectory("bookstudio-setup").FullName;

    [Fact]
    public void Setup_code_is_created_once_and_matches_ignoring_case_and_spaces()
    {
        var setupCode = new SetupCode(Path.Combine(dir, "setup-code.txt"));
        setupCode.EnsureExists();
        var code = File.ReadAllText(setupCode.FilePath).Trim();

        setupCode.EnsureExists();
        Assert.Equal(code, File.ReadAllText(setupCode.FilePath).Trim());
        Assert.Equal(10, code.Length);
        Assert.True(setupCode.Matches(code));
        Assert.True(setupCode.Matches(" " + code.ToLowerInvariant().Insert(5, " ") + " "));
        Assert.False(setupCode.Matches("WRONGCODE1"));
        Assert.False(setupCode.Matches(""));
    }

    [Fact]
    public void Setup_code_stops_working_after_it_is_deleted()
    {
        var setupCode = new SetupCode(Path.Combine(dir, "setup-code.txt"));
        setupCode.EnsureExists();
        var code = File.ReadAllText(setupCode.FilePath).Trim();

        setupCode.Delete();

        Assert.False(setupCode.Matches(code));
    }

    [Theory]
    [InlineData(null, "/studio/")]
    [InlineData("", "/studio/")]
    [InlineData("/studio/books/3", "/studio/books/3")]
    [InlineData("/", "/studio/")]
    [InlineData("/studio/\\evil.example", "/studio/")]
    [InlineData("https://evil.example", "/studio/")]
    [InlineData("//evil.example", "/studio/")]
    [InlineData("/\\evil.example", "/studio/")]
    public void Return_address_after_sign_in_stays_on_this_site(string? returnUrl, string expected) =>
        Assert.Equal(expected, AccountEndpoints.SafeReturnUrl(returnUrl));

    [Fact]
    public void Password_alone_is_not_enough()
    {
        var passwordOnly = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "a")], "cookie"));
        var withCode = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, "a"), new Claim(AuthPolicies.AmrClaim, AuthPolicies.MfaValue)], "cookie"));

        Assert.False(AuthPolicies.HasPassedTwoFactor(passwordOnly));
        Assert.True(AuthPolicies.HasPassedTwoFactor(withCode));
        Assert.False(AuthPolicies.HasPassedTwoFactor(new ClaimsPrincipal(new ClaimsIdentity())));
    }

    public void Dispose() => Directory.Delete(dir, recursive: true);
}
