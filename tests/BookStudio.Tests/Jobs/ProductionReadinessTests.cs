using System.IO.Compression;
using BookStudio.Core.Common;
using BookStudio.Infrastructure.Backup;
using BookStudio.Infrastructure.Jobs;
using BookStudio.Tests.Support;

namespace BookStudio.Tests.Jobs;

/// <summary>Phase 12: the weekly files-and-keys backup and the failed-job alert text.</summary>
public sealed class ProductionReadinessTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    [Fact]
    public async Task The_files_backup_holds_the_book_files_and_keys_and_keeps_only_the_newest()
    {
        var backups = Directory.CreateTempSubdirectory("bs-backups").FullName;
        var keys = Directory.CreateTempSubdirectory("bs-keys").FullName;
        await File.WriteAllTextAsync(Path.Combine(keys, "key-1.xml"), "<key/>");
        await using var services = new TestServices(database, new()
        {
            ["Backup:Folder"] = backups,
            ["Backup:KeepFiles"] = "2",
            ["DataProtection:KeysPath"] = keys,
        });
        using var scope = services.Scope();
        await services.Get<IFileStore>(scope).SaveAsync("books/x/page-1.png", [1, 2, 3]);
        await services.Get<IFileStore>(scope).SaveAsync("books/x/half.png.tmp", [9]);

        string last = "";
        for (var i = 0; i < 3; i++)
        {
            last = await services.Get<FilesBackup>(scope).RunAsync();
            services.Clock.Advance(TimeSpan.FromDays(7));
        }

        Assert.Equal(2, Directory.GetFiles(backups, "bookstudio-files-*.zip").Length);
        using var zip = ZipFile.OpenRead(last);
        var names = zip.Entries.Select(e => e.FullName).ToList();
        Assert.Contains("files/books/x/page-1.png", names);
        Assert.Contains("keys/key-1.xml", names);
        Assert.DoesNotContain(names, n => n.EndsWith(".tmp", StringComparison.Ordinal));
    }

    [Fact]
    public void The_failed_job_alert_names_the_job_but_not_the_error_text() =>
        Assert.Equal(
            "Background job BookJobs.Generate failed after its retries (InvalidOperationException). Open Jobs for details.",
            FailedJobAlertFilter.Message("BookJobs.Generate", new InvalidOperationException("sk-secret in a message")));
}
