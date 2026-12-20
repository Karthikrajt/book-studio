using BookStudio.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BookStudio.Infrastructure.Jobs;

/// <summary>Lets only one long job work on a book at a time, while jobs for different books run side by side.
/// It holds a PostgreSQL advisory lock for the book on its own connection until the job ends (or the worker
/// stops: the server then releases it). Hangfire's own <c>DisableConcurrentExecution</c> locks a job method for
/// every book at once, which made a second book wait for the first.</summary>
public sealed class BookJobLock(BookStudioDbContext db)
{
    /// <summary>The first half of every book lock's key, so these locks never clash with other advisory locks.</summary>
    internal const int LockSpace = 0x426F6F6B;

    /// <summary>How often a waiting job checks whether the book is free again.</summary>
    internal static TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>Waits until no other job holds <paramref name="bookId"/>, then holds it until the result is disposed.
    /// Throws <see cref="TimeoutException"/> after <paramref name="timeout"/>, so the job queue tries again later.</summary>
    public async Task<IAsyncDisposable> AcquireAsync(Guid bookId, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        var connection = new NpgsqlConnection(db.Database.GetConnectionString());
        try
        {
            await connection.OpenAsync(cancellationToken);
            var key = Key(bookId);
            var waitUntil = DateTimeOffset.UtcNow + timeout;
            while (!await TryLockAsync(connection, key, cancellationToken))
            {
                if (DateTimeOffset.UtcNow >= waitUntil)
                {
                    throw new TimeoutException($"Another job was still working on book {bookId} after {timeout.TotalMinutes:0} minutes.");
                }

                await Task.Delay(PollInterval, cancellationToken);
            }

            return new Held(connection, key);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    /// <summary>The second half of the key: a stable number from the book's id. Two books sharing a number would
    /// only wait for each other; they can't harm each other.</summary>
    internal static int Key(Guid bookId)
    {
        var bytes = bookId.ToByteArray();
        return BitConverter.ToInt32(bytes, 0) ^ BitConverter.ToInt32(bytes, 4) ^ BitConverter.ToInt32(bytes, 8) ^ BitConverter.ToInt32(bytes, 12);
    }

    private static async Task<bool> TryLockAsync(NpgsqlConnection connection, int key, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("SELECT pg_try_advisory_lock(@space, @key)", connection);
        command.Parameters.AddWithValue("space", LockSpace);
        command.Parameters.AddWithValue("key", key);
        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    private sealed class Held(NpgsqlConnection connection, int key) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            try
            {
                await using var command = new NpgsqlCommand("SELECT pg_advisory_unlock(@space, @key)", connection);
                command.Parameters.AddWithValue("space", LockSpace);
                command.Parameters.AddWithValue("key", key);
                await command.ExecuteScalarAsync();
            }
            finally
            {
                // Closing the connection releases the lock too, even if the unlock above failed.
                await connection.DisposeAsync();
            }
        }
    }
}
