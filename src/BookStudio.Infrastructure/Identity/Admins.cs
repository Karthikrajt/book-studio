using BookStudio.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Identity;

/// <summary>The admin is the first account, made on the set-up page with the one-time server code. Only
/// the admin may change sensitive settings such as the AI service and its key.</summary>
public sealed class Admins(BookStudioDbContext db)
{
    public async Task<bool> IsAdminAsync(string? userId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(userId))
        {
            return false;
        }

        var first = await db.Users.AsNoTracking().OrderBy(u => u.CreatedAt).ThenBy(u => u.Id).Select(u => u.Id).FirstOrDefaultAsync(cancellationToken);
        return first == userId;
    }
}
