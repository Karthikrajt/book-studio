using Microsoft.AspNetCore.Identity;

namespace BookStudio.Infrastructure.Identity;

/// <summary>A person who may sign in. There is no public sign-up: the first account is made on the
/// set-up page with a one-time code from the server, and later accounts are added from Settings.</summary>
public sealed class AppUser : IdentityUser
{
    /// <summary>The name shown in the app and in the approval log.</summary>
    public string DisplayName { get; set; } = "";

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
