using System.Security.Claims;
using BookStudio.Core.Shop;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Shop;

/// <summary>What the shop can't work without: the team's roles, the three shelves of the landing page and one warehouse.
/// No products, prices, tax rates or customers. Running it again adds only what is missing.</summary>
public sealed class ShopSeed(ShopDbContext db, RoleManager<ShopRole> roles)
{
    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        foreach (var (name, permissions) in Permissions.StartingRoles)
        {
            var role = await roles.FindByNameAsync(name);
            var fresh = role is null;
            if (role is null)
            {
                role = new ShopRole { Name = name };
                await roles.CreateAsync(role);
            }

            // Super Admin gets every permission, also ones added later. The others keep what the owner chose.
            if (fresh || name == Permissions.SuperAdmin)
            {
                var has = (await roles.GetClaimsAsync(role)).Select(c => c.Value).ToHashSet();
                foreach (var permission in permissions.Where(p => !has.Contains(p)))
                {
                    await roles.AddClaimAsync(role, new Claim(ShopRole.PermissionClaim, permission));
                }
            }
        }

        if (!await db.Categories.AnyAsync(cancellationToken))
        {
            db.Categories.AddRange(
                new Category { Name = "Books", Slug = "books", Sort = 0 },
                new Category { Name = "Add-ons", Slug = "toys", Sort = 1 },
                new Category { Name = "Return gifts", Slug = "gifts", Sort = 2 });
        }

        if (!await db.Warehouses.AnyAsync(cancellationToken))
        {
            db.Warehouses.Add(new Warehouse { Name = "Main store", Code = "MAIN", IsDefault = true });
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
