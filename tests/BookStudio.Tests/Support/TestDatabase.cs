using BookStudio.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BookStudio.Tests.Support;

/// <summary>
/// A throw-away PostgreSQL database for tests that touch the database, built from the real migrations.
/// The server comes from TEST_DATABASE (an Npgsql connection string to a user who may create databases);
/// CI runs a PostgreSQL service for it. Default: postgres/postgres on localhost.
/// </summary>
public sealed class TestDatabase : IAsyncLifetime
{
    private readonly string serverConnection =
        Environment.GetEnvironmentVariable("TEST_DATABASE") ?? "Host=localhost;Username=postgres;Password=postgres";

    private readonly string name = "bookstudio_test_" + Guid.NewGuid().ToString("N")[..12];

    public string ConnectionString => new NpgsqlConnectionStringBuilder(serverConnection) { Database = name }.ConnectionString;

    public BookStudioDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<BookStudioDbContext>().UseNpgsql(ConnectionString).Options);

    public async Task InitializeAsync()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();
        await using var connection = new NpgsqlConnection(serverConnection);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)", connection);
        await command.ExecuteNonQueryAsync();
    }
}
