using Microsoft.AspNetCore.Identity;

namespace BookStudio.Infrastructure.Shop;

/// <summary>A customer or a member of the shop's team. These accounts are apart from Book Studio's own two accounts
/// (<see cref="Identity.AppUser"/>), so a shop account can never open Book Studio.</summary>
public sealed class ShopUser : IdentityUser
{
    public string DisplayName { get; set; } = "";
    public string? PictureUrl { get; set; }

    /// <summary>May sign in to the admin portal. Only given by someone who may manage users, never by signing in.</summary>
    public bool IsStaff { get; set; }
    public bool Blocked { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? LastSignInAt { get; set; }
}

/// <summary>A role of the shop's team. Its permissions are role claims of the type <see cref="PermissionClaim"/>.</summary>
public sealed class ShopRole : IdentityRole
{
    public const string PermissionClaim = "permission";
}
