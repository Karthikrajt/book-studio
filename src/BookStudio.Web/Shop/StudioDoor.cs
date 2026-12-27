using System.Security.Claims;
using BookStudio.Core.Shop;
using BookStudio.Infrastructure.Identity;
using BookStudio.Infrastructure.Shop;
using Microsoft.AspNetCore.Identity;

namespace BookStudio.Web.Shop;

/// <summary>The owner's way from Book Studio into the shop's admin portal: /studio/shop-admin. It makes the shop's first
/// Super Admin without an email or a Google account. Only Book Studio's own admin account gets through, and only after
/// the password and the authenticator code, like everywhere in Book Studio.</summary>
public static class StudioDoor
{
    private const string Provider = "BookStudio";

    public static void MapStudioDoor(this IEndpointRouteBuilder app) => app.MapGet("/shop-admin", async (HttpContext http, Admins admins, UserManager<AppUser> owners, UserManager<ShopUser> users, ShopDbContext db, ShopLog log, TimeProvider clock, CancellationToken ct) =>
    {
        var id = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!await admins.IsAdminAsync(id, ct) || await owners.FindByIdAsync(id!) is not { Email: { } email } owner)
        {
            return Results.Text("Only the owner's account can open the shop's admin portal from here. Ask them to add you to the shop's team.", statusCode: StatusCodes.Status403Forbidden);
        }

        // A link on another site can bring the owner here, but it only opens a page: every change needs the portal's own header.
        var user = await db.InTransactionAsync(async () =>
        {
            var me = await users.FindByLoginAsync(Provider, owner.Id);
            if (me is null)
            {
                me = await users.FindByEmailAsync(email);
                if (me is null)
                {
                    me = new ShopUser { UserName = email, Email = email, DisplayName = email, CreatedAt = clock.GetUtcNow() };
                    ShopAccounts.Ensure(await users.CreateAsync(me));
                }
                else if (!me.IsStaff)
                {
                    // A customer account with this address may belong to someone who only typed it: its old ways in are closed.
                    await users.RemovePasswordAsync(me);
                    foreach (var login in await users.GetLoginsAsync(me)) await users.RemoveLoginAsync(me, login.LoginProvider, login.ProviderKey);
                }

                ShopAccounts.Ensure(await users.AddLoginAsync(me, new UserLoginInfo(Provider, owner.Id, "Book Studio")));
            }

            if (me is { IsStaff: false } or { Blocked: true })
            {
                (me.IsStaff, me.Blocked) = (true, false);
                ShopAccounts.Ensure(await users.UpdateSecurityStampAsync(me));
            }

            if (!await users.IsInRoleAsync(me, Permissions.SuperAdmin)) ShopAccounts.Ensure(await users.AddToRoleAsync(me, Permissions.SuperAdmin));
            log.Audit(me.Email!, "Signed in", "Admin portal", "From Book Studio", http.Ip());
            return me;
        }, ct);
        await ShopAccess.SignInAsync(http, ShopAccess.Admin, user, remember: false);
        return Results.Redirect("/admin/");
    }).ExcludeFromDescription();
}
