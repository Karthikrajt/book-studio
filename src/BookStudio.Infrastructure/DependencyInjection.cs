using BookStudio.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Infrastructure;

/// <summary>Registers the Infrastructure services for the web app and the worker.</summary>
public static class DependencyInjection
{
    /// <summary>Adds the PostgreSQL database. The connection string comes from
    /// <c>ConnectionStrings:Default</c> (on the VPS: <c>/etc/bookstudio/bookstudio.env</c>).</summary>
    public static IServiceCollection AddBookStudioDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException(
                "ConnectionStrings:Default is not set. Set the ConnectionStrings__Default environment variable.");
        services.AddDbContext<BookStudioDbContext>(options => options.UseNpgsql(connectionString));
        services.AddDbContextFactory<BookStudioDbContext>(options => options.UseNpgsql(connectionString), ServiceLifetime.Scoped);
        return services;
    }
}
