using BookStudio.Infrastructure.Jobs;
using BookStudio.Tests.Support;

namespace BookStudio.Tests.Jobs;

/// <summary>One long job per book at a time; different books side by side.</summary>
public sealed class BookJobLockTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    [Fact]
    public async Task Jobs_for_two_different_books_run_at_the_same_time()
    {
        await using var services = new TestServices(database);
        using var one = services.Scope();
        using var two = services.Scope();

        await using var first = await services.Get<BookJobLock>(one).AcquireAsync(Guid.NewGuid(), TimeSpan.Zero);
        await using var second = await services.Get<BookJobLock>(two).AcquireAsync(Guid.NewGuid(), TimeSpan.Zero);
    }

    [Fact]
    public async Task A_second_job_for_the_same_book_waits_until_the_first_ends()
    {
        await using var services = new TestServices(database);
        using var one = services.Scope();
        using var two = services.Scope();
        var book = Guid.NewGuid();

        var first = await services.Get<BookJobLock>(one).AcquireAsync(book, TimeSpan.Zero);
        await Assert.ThrowsAsync<TimeoutException>(() => services.Get<BookJobLock>(two).AcquireAsync(book, TimeSpan.Zero));

        var waiting = services.Get<BookJobLock>(two).AcquireAsync(book, TimeSpan.FromSeconds(30));
        await Task.Delay(200);
        Assert.False(waiting.IsCompleted);

        await first.DisposeAsync();
        await using var second = await waiting;
    }

    [Fact]
    public void Each_book_gets_a_stable_key() =>
        Assert.Equal(BookJobLock.Key(Guid.Parse("0192f0a1-1234-7abc-8def-0123456789ab")), BookJobLock.Key(Guid.Parse("0192f0a1-1234-7abc-8def-0123456789ab")));
}
