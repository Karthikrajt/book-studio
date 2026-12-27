using System.Text;
using BookStudio.Core.Shop;
using BookStudio.Infrastructure.Shop;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Web.Shop;

/// <summary>Accounts of customers and the team: making them, checking passwords and codes, and the emailed links.</summary>
public sealed class ShopAccounts(UserManager<ShopUser> users, ShopDbContext db, ShopSettingsStore settings, Mailer mailer, ShopLog log, TimeProvider clock)
{
    private const string Wrong = "The email address or password isn't right.";

    // Checked when there is no such account, so the answer takes equally long.
    private static readonly string NoAccountHash = new PasswordHasher<ShopUser>().HashPassword(new ShopUser(), Guid.NewGuid().ToString());

    public async Task<ShopUser> RegisterAsync(string? name, string? email, string? password, CancellationToken cancellationToken)
    {
        email = CheckoutService.Email(email);
        name = ShopDb.Short(name, 100);
        if (name.Length < 2)
        {
            throw new ShopRuleException("Type your name.", "name");
        }

        if (await users.FindByEmailAsync(email) is not null)
        {
            throw new ShopRuleException("There is already an account with this email address. Sign in, or ask for a new password.", "email");
        }

        var user = new ShopUser { UserName = email, Email = email, DisplayName = name, CreatedAt = clock.GetUtcNow(), LastSignInAt = clock.GetUtcNow() };
        Ensure(await users.CreateAsync(user, password ?? ""));
        await SendVerifyAsync(user, cancellationToken);
        return user;
    }

    /// <summary>Checks email and password. Five wrong tries lock the account for 15 minutes.</summary>
    public async Task<ShopUser> CheckAsync(string? email, string? password, bool admin, string? ip, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(email?.Trim() ?? "");
        if (user is null)
        {
            new PasswordHasher<ShopUser>().VerifyHashedPassword(new ShopUser(), NoAccountHash, password ?? "");
        }

        var locked = user is not null && await users.IsLockedOutAsync(user);
        var right = user is not null && !locked && !user.Blocked && (!admin || user.IsStaff) && await users.CheckPasswordAsync(user, password ?? "");
        if (!right)
        {
            if (user is not null && !locked)
            {
                await users.AccessFailedAsync(user);
            }

            if (admin)
            {
                log.Audit(ShopDb.Short(email, 200), "Sign-in failed", "Admin portal", locked ? "Locked after too many tries" : null, ip);
                await db.SaveChangesAsync(cancellationToken);
            }

            throw new ShopRuleException(locked ? "Too many wrong tries. Wait 15 minutes, or ask for a new password." : Wrong);
        }

        await users.ResetAccessFailedCountAsync(user!);
        return user!;
    }

    /// <summary>Checks a code from the authenticator app. Wrong codes count like wrong passwords.</summary>
    public async Task CheckCodeAsync(ShopUser user, string? code, string? ip, CancellationToken cancellationToken)
    {
        var digits = new string([.. (code ?? "").Where(char.IsAsciiDigit)]);
        if (await users.IsLockedOutAsync(user) || !await users.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, digits))
        {
            await users.AccessFailedAsync(user);
            log.Audit(user.Email!, "Wrong authenticator code", "Admin portal", null, ip);
            await db.SaveChangesAsync(cancellationToken);
            throw new ShopRuleException("This code isn't right. Use the newest one from your authenticator app.", "code");
        }

        await users.ResetAccessFailedCountAsync(user);
    }

    public async Task SignedInAsync(ShopUser user, string? ip, bool admin, string how, CancellationToken cancellationToken)
    {
        await db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.LastSignInAt, clock.GetUtcNow()), cancellationToken);
        if (admin)
        {
            log.Audit(user.Email!, "Signed in", "Admin portal", how, ip);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task SendVerifyAsync(ShopUser user, CancellationToken cancellationToken) =>
        await SendLinkAsync(user, "verify", "verify", await users.GenerateEmailConfirmationTokenAsync(user), admin: false, cancellationToken);

    /// <summary>Sends a link to choose a password. Says nothing about whether the account exists.</summary>
    public async Task ForgotAsync(string? email, bool admin, CancellationToken cancellationToken)
    {
        if (await users.FindByEmailAsync(email?.Trim() ?? "") is { Blocked: false } user && (!admin || user.IsStaff))
        {
            await SendLinkAsync(user, "reset", "reset", await users.GeneratePasswordResetTokenAsync(user), admin, cancellationToken);
        }
    }

    public async Task InviteAsync(ShopUser user, CancellationToken cancellationToken) =>
        await SendLinkAsync(user, "invite", "reset", await users.GeneratePasswordResetTokenAsync(user), admin: true, cancellationToken);

    public async Task VerifyAsync(string? id, string? token, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(id ?? "");
        if (user is null || (!user.EmailConfirmed && !(await users.ConfirmEmailAsync(user, Decode(token))).Succeeded))
        {
            throw new ShopRuleException("This link is too old or was used already. Sign in and ask for a new one.");
        }
    }

    public async Task ResetAsync(string? id, string? token, string? password, string? ip, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(id ?? "") ?? throw new ShopRuleException("This link isn't right.");
        var result = await users.ResetPasswordAsync(user, Decode(token), password ?? "");
        if (result.Errors.Any(e => e.Code == "InvalidToken"))
        {
            throw new ShopRuleException("This link is too old or was used already. Ask for a new one.");
        }

        Ensure(result);
        user.EmailConfirmed = true; // Only the owner of the address could open the link.
        await users.UpdateAsync(user);
        await users.SetLockoutEndDateAsync(user, null);
        if (user.IsStaff)
        {
            log.Audit(user.Email!, "Password changed", "Admin portal", null, ip);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new ShopRuleException(string.Join(" ", result.Errors.Select(e => e.Code == "PasswordTooShort" ? "The password needs at least 10 characters." : e.Code == "PasswordMismatch" ? "Your present password isn't right." : e.Description)), "password");
        }
    }

    private async Task SendLinkAsync(ShopUser user, string template, string page, string token, bool admin, CancellationToken cancellationToken)
    {
        var site = (await settings.GetAsync(cancellationToken)).SiteUrl;
        var link = $"{site}/{(admin ? "admin/" : "")}#/{page}?u={user.Id}&t={WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token))}";
        await mailer.WriteAsync(template, user.Email!, new Dictionary<string, string> { ["name"] = user.DisplayName }, link, null, cancellationToken);
    }

    private static string Decode(string? token)
    {
        try
        {
            return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token ?? ""));
        }
        catch (FormatException)
        {
            return "";
        }
    }
}
