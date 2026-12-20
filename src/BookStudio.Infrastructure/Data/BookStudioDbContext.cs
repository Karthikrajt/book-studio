using BookStudio.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Data;

/// <summary>The app's database: sign-in accounts plus every book, page, approval and cost.</summary>
public sealed class BookStudioDbContext(DbContextOptions<BookStudioDbContext> options)
    : IdentityDbContext<AppUser>(options)
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(BookStudioDbContext).Assembly);
    }
}
