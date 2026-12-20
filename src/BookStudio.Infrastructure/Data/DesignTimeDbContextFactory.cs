using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BookStudio.Infrastructure.Data;

/// <summary>Used only by <c>dotnet ef</c> to create migrations. It never connects to a real server.</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<BookStudioDbContext>
{
    public BookStudioDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Default")
            ?? "Host=localhost;Database=bookstudio;Username=bookstudio";
        var options = new DbContextOptionsBuilder<BookStudioDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        return new BookStudioDbContext(options);
    }
}
