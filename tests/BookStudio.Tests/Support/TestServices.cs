using BookStudio.Core.Common;
using BookStudio.Infrastructure;
using BookStudio.Infrastructure.Data;
using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace BookStudio.Tests.Support;

/// <summary>The app's real services wired to a test database, a temporary file folder, the fake AI models,
/// a fake clock and a job client that records jobs instead of running them.</summary>
public sealed class TestServices : IAsyncDisposable
{
    public ServiceProvider Provider { get; }
    public RecordingJobClient Jobs { get; } = new();
    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero));
    public string FilesRoot { get; } = Directory.CreateTempSubdirectory("bookstudio-files").FullName;

    public TestServices(TestDatabase database, Dictionary<string, string?>? settings = null, Action<IServiceCollection>? configure = null)
    {
        var values = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = database.ConnectionString,
            ["Files:Root"] = FilesRoot,
            ["Ai:Provider"] = "Fake",
            ["Stores:0:Store"] = "Kdp",
            ["Stores:0:WeeklyCaps:Paperback"] = "2",
            ["Stores:0:Formats:0"] = "Paperback",
            ["Stores:1:Store"] = "Etsy",
            ["Stores:1:WeeklyCaps:PrintablePdf"] = "8",
            ["Stores:1:Formats:0"] = "PrintablePdf",
            ["Stores:1:HasApi"] = "true",
        };
        foreach (var (key, value) in settings ?? [])
        {
            values[key] = value;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var services = new ServiceCollection();
        services.AddLogging(b => b.SetMinimumLevel(LogLevel.Warning));
        services.AddSingleton<IConfiguration>(configuration);
        services.AddBookStudioDatabase(configuration);
        services.AddBookStudioServices(configuration);
        services.AddSingleton<TimeProvider>(Clock);
        services.AddSingleton<IBackgroundJobClient>(Jobs);
        configure?.Invoke(services);
        Provider = services.BuildServiceProvider();
    }

    public T Get<T>(IServiceScope scope) where T : notnull => scope.ServiceProvider.GetRequiredService<T>();

    public IServiceScope Scope() => Provider.CreateScope();

    public BookStudioDbContext Db(IServiceScope scope) => Get<BookStudioDbContext>(scope);

    public async ValueTask DisposeAsync()
    {
        await Provider.DisposeAsync();
        Directory.Delete(FilesRoot, recursive: true);
    }
}

/// <summary>Remembers queued jobs so a test can check them or run them by hand.</summary>
public sealed class RecordingJobClient : IBackgroundJobClient
{
    public List<Job> Queued { get; } = [];

    public string Create(Job job, IState state)
    {
        Queued.Add(job);
        return Queued.Count.ToString();
    }

    public bool ChangeState(string jobId, IState state, string expectedState) => true;

    public List<string> Names => Queued.Select(j => j.Method.Name).ToList();
}
