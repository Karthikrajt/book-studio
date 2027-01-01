using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BookStudio.Core.Shop;
using BookStudio.Infrastructure.Shop;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace BookStudio.Web.Shop;

/// <summary>Sign-in with Google, done by the server: the browser is only sent to Google and back with a one-time code. The
/// server swaps the code for Google's signed statement and checks its signature, issuer, audience, time and nonce. Nothing
/// the browser says about who someone is counts.</summary>
public sealed class GoogleSignIn(
    IntegrationStore integrations, ShopSettingsStore settings, UserManager<ShopUser> users, IHttpClientFactory clients, IDataProtectionProvider protection, IConfiguration configuration,
    ShopDbContext db, ShopLog log, TimeProvider clock)
{
    public const string Client = "google", Provider = "Google", CallbackPath = "/api/v1/auth/google/callback";
    private const string CookieName = "shop.google";

    /// <summary>What the trip to Google is for.</summary>
    public enum Purpose
    {
        Customer,
        Admin,
        Mailbox,
    }

    private sealed record Trip(string State, string Nonce, string Verifier, Purpose Purpose, DateTimeOffset Until);

    /// <summary>Who Google says this is.</summary>
    public sealed record Person(string Subject, string Email, bool EmailVerified, string Name, string? Picture, string? HostedDomain, string? RefreshToken);

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, ConfigurationManager<OpenIdConnectConfiguration>> Known = new();

    private IDataProtector Protector => protection.CreateProtector("BookStudio.Shop.Google.v1");

    public async Task<string> BeginAsync(HttpContext http, Purpose purpose, CancellationToken cancellationToken)
    {
        var google = await integrations.GetAsync(IntegrationStore.Google, cancellationToken);
        google.EnsureReady();
        var trip = new Trip(Random(), Random(), Random(), purpose, clock.GetUtcNow().AddMinutes(10));
        http.Response.Cookies.Append(CookieName, Protector.Protect(JsonSerializer.Serialize(trip)), CookieRules(http));
        var query = new Dictionary<string, string?>
        {
            ["client_id"] = google["ClientId"], ["redirect_uri"] = await CallbackAsync(http, cancellationToken), ["response_type"] = "code", ["state"] = trip.State, ["nonce"] = trip.Nonce,
            ["scope"] = purpose == Purpose.Mailbox ? $"openid email {MailSender.GmailScope}" : "openid email profile",
            ["code_challenge"] = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(trip.Verifier))), ["code_challenge_method"] = "S256",
            ["prompt"] = purpose == Purpose.Mailbox ? "consent" : "select_account",
        };
        if (purpose == Purpose.Mailbox)
        {
            query["access_type"] = "offline";
        }

        return QueryHelpers.AddQueryString((await DiscoverAsync(cancellationToken)).AuthorizationEndpoint, query);
    }

    /// <summary>The visitor is back from Google. Throws when anything doesn't fit.</summary>
    public async Task<(Purpose Purpose, Person Person)> FinishAsync(HttpContext http, string? code, string? state, string? error, CancellationToken cancellationToken)
    {
        var trip = Read(http.Request.Cookies[CookieName]);
        http.Response.Cookies.Delete(CookieName, CookieRules(http));
        if (trip is null || trip.Until < clock.GetUtcNow() || state is null || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(state), Encoding.UTF8.GetBytes(trip.State)))
        {
            throw new GoogleProblem(trip?.Purpose ?? Purpose.Customer, "expired");
        }

        if (error is not null || string.IsNullOrEmpty(code))
        {
            throw new GoogleProblem(trip.Purpose, "cancelled");
        }

        try
        {
            var google = await integrations.GetAsync(IntegrationStore.Google, cancellationToken);
            google.EnsureReady();
            var discovery = await DiscoverAsync(cancellationToken);
            var answer = await clients.CreateClient(Client).JsonAsync(new HttpRequestMessage(HttpMethod.Post, discovery.TokenEndpoint)
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["code"] = code, ["client_id"] = google["ClientId"], ["client_secret"] = google["ClientSecret"], ["redirect_uri"] = await CallbackAsync(http, cancellationToken), ["grant_type"] = "authorization_code", ["code_verifier"] = trip.Verifier,
                }),
            }, Provider, cancellationToken);
            var claims = await ValidateAsync(answer.At("id_token").Text() ?? "", google["ClientId"], trip.Nonce, discovery);
            await integrations.NoteAsync(IntegrationStore.Google, null, cancellationToken);
            return (trip.Purpose, PersonOf(claims, answer.At("refresh_token").Text()));
        }
        catch (Exception ex) when (ex is IntegrationException or SecurityTokenException or ShopRuleException or InvalidOperationException)
        {
            await integrations.NoteAsync(IntegrationStore.Google, ex is IntegrationException or ShopRuleException ? ex.Message : "Google's answer couldn't be checked.", cancellationToken);
            throw new GoogleProblem(trip.Purpose, "failed");
        }
    }

    /// <summary>Who signed in on a phone. The app gets Google's statement itself, made out to the same client as the website's,
    /// and here it passes the same checks. Null: the statement isn't valid.</summary>
    public async Task<Person?> OnPhoneAsync(string idToken, string nonce, CancellationToken cancellationToken)
    {
        var google = await integrations.GetAsync(IntegrationStore.Google, cancellationToken);
        google.EnsureReady();
        try
        {
            return PersonOf(await ValidateAsync(idToken, google["ClientId"], nonce, await DiscoverAsync(cancellationToken)), null);
        }
        catch (SecurityTokenException)
        {
            return null;
        }
    }

    /// <summary>The client the phone asks Google's statement for: its public number, or null while Google isn't connected.</summary>
    public async Task<string?> ClientIdAsync(CancellationToken cancellationToken)
    {
        var google = await integrations.GetAsync(IntegrationStore.Google, cancellationToken);
        return google.Ready ? google["ClientId"] : null;
    }

    private static Person PersonOf(ClaimsIdentity claims, string? refreshToken) => new(
        claims.FindFirst("sub")!.Value, claims.FindFirst("email")?.Value.ToLowerInvariant() ?? "", string.Equals(claims.FindFirst("email_verified")?.Value, "true", StringComparison.OrdinalIgnoreCase),
        claims.FindFirst("name")?.Value ?? "", claims.FindFirst("picture")?.Value, claims.FindFirst("hd")?.Value, refreshToken);

    private static async Task<ClaimsIdentity> ValidateAsync(string token, string clientId, string nonce, OpenIdConnectConfiguration discovery)
    {
        var result = await new JsonWebTokenHandler { MapInboundClaims = false }.ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuers = [discovery.Issuer, discovery.Issuer.Replace("https://", "", StringComparison.Ordinal)], ValidAudience = clientId, IssuerSigningKeys = discovery.SigningKeys,
            ValidateIssuer = true, ValidateAudience = true, ValidateLifetime = true, ValidateIssuerSigningKey = true, RequireSignedTokens = true, RequireExpirationTime = true, ValidAlgorithms = [SecurityAlgorithms.RsaSha256], ClockSkew = TimeSpan.FromMinutes(2),
        });
        if (!result.IsValid || result.ClaimsIdentity.FindFirst("nonce")?.Value != nonce || result.ClaimsIdentity.FindFirst("sub") is null)
        {
            throw new SecurityTokenException("Google's statement isn't valid.", result.Exception);
        }

        return result.ClaimsIdentity;
    }

    /// <summary>The customer account of a Google account: found by Google's fixed number for the person, never by email
    /// alone. When the email already has an account, its owner first signs in with the password and links it there.</summary>
    public async Task<ShopUser> CustomerAsync(Person person, string? signedInAs, CancellationToken cancellationToken)
    {
        if (await users.FindByLoginAsync(Provider, person.Subject) is { } known)
        {
            if (known.Blocked) throw new GoogleProblem(Purpose.Customer, "blocked");
            if (signedInAs is not null && known.Id != signedInAs) throw new GoogleProblem(Purpose.Customer, "used");
            return known;
        }

        if (!person.EmailVerified || person.Email.Length == 0)
        {
            throw new GoogleProblem(Purpose.Customer, "unverified");
        }

        if (signedInAs is not null && await users.FindByIdAsync(signedInAs) is { } me)
        {
            await LinkAsync(me, person);
            return me;
        }

        if (await users.FindByEmailAsync(person.Email) is not null)
        {
            throw new GoogleProblem(Purpose.Customer, "link");
        }

        var user = new ShopUser { UserName = person.Email, Email = person.Email, EmailConfirmed = true, DisplayName = ShopDb.Short(person.Name.Length > 0 ? person.Name : person.Email, 100), PictureUrl = ShippingService.WebAddress(person.Picture), CreatedAt = clock.GetUtcNow() };
        await db.InTransactionAsync(async () =>
        {
            ShopAccounts.Ensure(await users.CreateAsync(user));
            await LinkAsync(user, person);
        }, cancellationToken);
        return user;
    }

    /// <summary>A team member's account. It must exist already, made by someone who manages the team: a Google account alone
    /// never opens the admin portal.</summary>
    public async Task<ShopUser> StaffAsync(Person person, string? ip, CancellationToken cancellationToken)
    {
        var domains = (await settings.GetAsync(cancellationToken)).AdminGoogleDomains;
        var user = await users.FindByLoginAsync(Provider, person.Subject);
        var allowed = domains.Count == 0 || (person.HostedDomain is { } hd && domains.Contains(hd, StringComparer.OrdinalIgnoreCase));
        if (user is null && allowed && person.EmailVerified && await users.FindByEmailAsync(person.Email) is { IsStaff: true, Blocked: false } invited)
        {
            // Someone in charge typed this address, and Google says the address is theirs.
            await LinkAsync(invited, person);
            invited.EmailConfirmed = true;
            await users.UpdateAsync(invited);
            user = invited;
        }

        if (user is not { IsStaff: true, Blocked: false } || !allowed)
        {
            log.Audit(person.Email, "Sign-in refused", "Admin portal", "Google account isn't on the team", ip);
            await db.SaveChangesAsync(cancellationToken);
            throw new GoogleProblem(Purpose.Admin, "not-allowed");
        }

        return user;
    }

    private async Task LinkAsync(ShopUser user, Person person) => ShopAccounts.Ensure(await users.AddLoginAsync(user, new UserLoginInfo(Provider, person.Subject, Provider)));

    /// <summary>The address to register with Google.</summary>
    public async Task<string> CallbackAsync(HttpContext http, CancellationToken cancellationToken)
    {
        var site = (await settings.GetAsync(cancellationToken)).SiteUrl;
        return (site.Length > 0 ? site : $"{http.Request.Scheme}://{http.Request.Host}") + CallbackPath;
    }

    /// <summary>Checks that Google can be reached and knows the client. Only a real sign-in proves the rest.</summary>
    public async Task TestAsync(HttpContext http, CancellationToken cancellationToken)
    {
        var google = await integrations.GetAsync(IntegrationStore.Google, cancellationToken);
        google.EnsureReady();
        var answer = new HttpRequestMessage(HttpMethod.Post, (await DiscoverAsync(cancellationToken)).TokenEndpoint)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["code"] = "connection-test", ["client_id"] = google["ClientId"], ["client_secret"] = google["ClientSecret"], ["redirect_uri"] = await CallbackAsync(http, cancellationToken), ["grant_type"] = "authorization_code" }),
        };
        using var response = await clients.CreateClient(Client).SendAsync(answer, cancellationToken);
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!text.Contains("invalid_grant", StringComparison.Ordinal)) // Right client, made-up code.
        {
            throw new IntegrationException(text.Contains("redirect_uri", StringComparison.Ordinal) ? "Google doesn't know the callback address. Add it to the client in Google Cloud." : "Google doesn't accept this client ID and secret.", passing: false);
        }
    }

    private async Task<OpenIdConnectConfiguration> DiscoverAsync(CancellationToken cancellationToken)
    {
        // Another address only through the server's own settings, for tests with a stand-in.
        var authority = configuration["Shop:google:Authority"] ?? "https://accounts.google.com";
        var manager = Known.GetOrAdd(authority, a => new ConfigurationManager<OpenIdConnectConfiguration>($"{a}/.well-known/openid-configuration", new OpenIdConnectConfigurationRetriever(), new HttpDocumentRetriever { RequireHttps = a.StartsWith("https", StringComparison.Ordinal) }));
        try
        {
            return await manager.GetConfigurationAsync(cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            throw new IntegrationException("Google can't be reached right now.", passing: true, ex);
        }
    }

    private Trip? Read(string? cookie)
    {
        try
        {
            return cookie is null ? null : JsonSerializer.Deserialize<Trip>(Protector.Unprotect(cookie));
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException)
        {
            return null;
        }
    }

    private static CookieOptions CookieRules(HttpContext http) => new() { HttpOnly = true, Secure = http.Request.IsHttps, SameSite = SameSiteMode.Lax, Path = "/api/v1/auth/google", MaxAge = TimeSpan.FromMinutes(10) };

    private static string Random() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
}

/// <summary>Signing in with Google didn't work out. The reason is a short word the page turns into a sentence.</summary>
public sealed class GoogleProblem(GoogleSignIn.Purpose purpose, string reason) : Exception(reason)
{
    public GoogleSignIn.Purpose Purpose => purpose;
}
