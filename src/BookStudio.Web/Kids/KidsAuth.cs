using System.Text.Json;
using BookStudio.Core.Kids;
using BookStudio.Infrastructure.Kids;
using BookStudio.Infrastructure.Shop;
using BookStudio.Web.Shop;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Web.Kids;

/// <summary>Signing in to the kids' app, for grown-ups only and never needed. The phone sends Google's signed statement;
/// what else it says about who someone is counts for nothing.</summary>
public static class KidsAuth
{
    public sealed record Device(string? Name, string? Platform);

    public sealed record GoogleRequest(string? IdToken, string? Nonce, bool Adult, string? ConsentVersion, Device? Device);

    public sealed record DeleteRequest(string? IdToken, string? Nonce);

    public sealed record RefreshRequest(string? RefreshToken);

    public static void MapKidsAccounts(this RouteGroupBuilder api)
    {
        api.MapPost("/auth/google", GoogleAsync).RequireRateLimiting(KidsApi.SignInLimit).ForNewEnoughApps();
        api.MapPost("/auth/refresh", RefreshAsync).RequireRateLimiting(KidsApi.SignInLimit);
        api.MapPost("/auth/logout", async (HttpContext http, KidsSessions sessions, bool? all, CancellationToken ct) =>
        {
            await sessions.EndAsync(http.Session(), all == true, ct);
            return Results.NoContent();
        }).NeedsAccount();
        api.MapGet("/me", MeAsync).NeedsAccount();
        api.MapDelete("/me", DeleteAsync).RequireRateLimiting(KidsApi.SignInLimit).NeedsAccount();
        api.MapPut("/me/preferences", PreferencesAsync).NeedsAccount();
    }

    /// <summary>The session of this request. Only where <see cref="NeedsAccount"/> stands.</summary>
    public static KidsSession Session(this HttpContext http) => (KidsSession)http.Items[typeof(KidsSession)]!;

    public static TBuilder NeedsAccount<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            var header = http.Request.Headers.Authorization.ToString();
            var (session, expired) = header.StartsWith("Bearer ", StringComparison.Ordinal)
                ? await http.RequestServices.GetRequiredService<KidsSessions>().FindAsync(header["Bearer ".Length..], http.RequestAborted) : (null, false);
            if (session is null)
            {
                return expired ? KidsApi.Problem(StatusCodes.Status401Unauthorized, "expired", "Please renew the key.") : SignedOut();
            }

            http.Items[typeof(KidsSession)] = session;
            return await next(context);
        });

    private static IResult SignedOut() => KidsApi.Problem(StatusCodes.Status401Unauthorized, "signed_out", "Please sign in again.");

    private static IResult Invalid(string message, string field) =>
        Results.Problem(message, statusCode: StatusCodes.Status400BadRequest, extensions: new Dictionary<string, object?> { ["code"] = "invalid", ["field"] = field });

    private static async Task<IResult> GoogleAsync(GoogleRequest request, HttpContext http, KidsSettingsStore settings, GoogleSignIn google, KidsSessions sessions, CancellationToken cancellationToken)
    {
        if ((await settings.GetAsync(cancellationToken)).AccountRule == AccountRule.Off)
        {
            return KidsApi.Problem(StatusCodes.Status403Forbidden, "accounts_off", "Signing in is switched off at the moment. Everything stays on this phone.");
        }

        if (!request.Adult)
        {
            return Invalid("Only a grown-up can sign in.", "adult");
        }

        if (string.IsNullOrEmpty(request.IdToken) || string.IsNullOrEmpty(request.Nonce) || string.IsNullOrWhiteSpace(request.ConsentVersion))
        {
            return Invalid("Something is missing. Please try again.", "idToken");
        }

        try
        {
            if (await google.OnPhoneAsync(request.IdToken, request.Nonce, cancellationToken) is not { } person)
            {
                return SignedOut();
            }

            var user = await google.CustomerAsync(person, signedInAs: null, cancellationToken);
            return await sessions.OpenAsync(user.Id, request.IdToken, request.ConsentVersion, request.Device?.Name ?? "", request.Device?.Platform ?? "", http.Request.Headers["App-Version"].ToString(), cancellationToken) is { } opened
                ? Results.Ok(Answer(opened.Keys, new { Name = user.DisplayName, opened.IsNew }))
                : SignedOut();
        }
        catch (GoogleProblem problem)
        {
            return problem.Message switch
            {
                "blocked" => KidsApi.Problem(StatusCodes.Status403Forbidden, "blocked", "This account is blocked. Please write to us."),
                "link" => Invalid("This email address already has an account with a password. Sign in on the website once and link Google there.", "email"),
                _ => Invalid("Google hasn't confirmed this email address yet.", "email"),
            };
        }
        catch (IntegrationException)
        {
            return KidsApi.Problem(StatusCodes.Status503ServiceUnavailable, "closed", "Signing in doesn't work right now. Please try again later.");
        }
    }

    private static object Answer(KidsKeys keys, object? account) => new { keys.AccessToken, keys.ExpiresIn, keys.RefreshToken, Account = account };

    private static async Task<IResult> RefreshAsync(RefreshRequest request, KidsSessions sessions, CancellationToken cancellationToken) =>
        request.RefreshToken is { Length: > 0 } key && await sessions.RenewAsync(key, cancellationToken) is { } keys ? Results.Ok(Answer(keys, null)) : SignedOut();

    private static async Task<IResult> MeAsync(HttpContext http, KidsDbContext db, ArtworkService artworks, ShopDbContext shop, TimeProvider clock, CancellationToken cancellationToken)
    {
        var (mine, now) = (http.Session(), clock.GetUtcNow());
        var user = await shop.Users.Where(u => u.Id == mine.UserId).Select(u => new { u.DisplayName, u.Email }).FirstAsync(cancellationToken);
        var account = await db.Accounts.AsNoTracking().FirstAsync(a => a.UserId == mine.UserId, cancellationToken);
        var phones = await db.Sessions.AsNoTracking().Where(s => s.UserId == mine.UserId && s.EndedAt == null).OrderByDescending(s => s.LastUsedAt).ToListAsync(cancellationToken);
        var (pictures, bytes) = await artworks.SpaceAsync(mine.UserId, cancellationToken);
        return Results.Ok(new
        {
            Pictures = pictures, PictureBytes = bytes,
            Name = user.DisplayName, user.Email, Preferences = JsonSerializer.Deserialize<JsonElement>(account.PreferencesJson),
            Phones = phones.Where(s => s.IsOpenAt(now)).Select(s => new { s.DeviceName, s.Platform, s.LastUsedAt, ThisOne = s.Id == mine.Id }),
        });
    }

    /// <summary>Deletes everything the app keeps about the account, after Google has said once more who is asking: a child with
    /// the phone in its hand can't do it alone. An account the shop needs too stays there, and the answer says so.</summary>
    private static async Task<IResult> DeleteAsync([FromBody] DeleteRequest request, HttpContext http, GoogleSignIn google, KidsSessions sessions, UserManager<ShopUser> users, ShopDbContext shop, CancellationToken cancellationToken)
    {
        var userId = http.Session().UserId;
        GoogleSignIn.Person? person;
        try
        {
            person = await google.OnPhoneAsync(request.IdToken ?? "", request.Nonce ?? "", cancellationToken);
        }
        catch (IntegrationException)
        {
            return KidsApi.Problem(StatusCodes.Status503ServiceUnavailable, "closed", "This doesn't work right now. Please try again later.");
        }

        if (person is null || await users.FindByLoginAsync(GoogleSignIn.Provider, person.Subject) is not { } user || user.Id != userId)
        {
            return Invalid("Please choose the Google account you are signed in with.", "idToken");
        }

        await sessions.ForgetAsync(userId, cancellationToken);
        var shopNeedsIt = user.IsStaff || await users.HasPasswordAsync(user) || await shop.Orders.AnyAsync(o => o.UserId == userId, cancellationToken) || await shop.Addresses.AnyAsync(a => a.UserId == userId, cancellationToken)
            || await shop.CartItems.AnyAsync(c => c.UserId == userId, cancellationToken) || await shop.WishlistItems.AnyAsync(w => w.UserId == userId, cancellationToken) || await shop.Reviews.AnyAsync(r => r.UserId == userId, cancellationToken);
        if (!shopNeedsIt)
        {
            ShopAccounts.Ensure(await users.DeleteAsync(user));
        }

        return Results.Ok(new { ShopAccountStays = shopNeedsIt });
    }

    private static async Task<IResult> PreferencesAsync(JsonElement preferences, HttpContext http, KidsDbContext db, CancellationToken cancellationToken)
    {
        var json = preferences.GetRawText();
        if (preferences.ValueKind != JsonValueKind.Object || json.Length > 4000)
        {
            return Invalid("These settings can't be saved.", "preferences");
        }

        var userId = http.Session().UserId;
        await db.Accounts.Where(a => a.UserId == userId).ExecuteUpdateAsync(a => a.SetProperty(x => x.PreferencesJson, json), cancellationToken);
        return Results.NoContent();
    }
}
