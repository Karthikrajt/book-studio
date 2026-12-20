using System.Diagnostics;
using BookStudio.Core.Common;
using BookStudio.Infrastructure.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace BookStudio.Infrastructure.Backup;

/// <summary>Backup settings ("Backup" section).</summary>
public sealed class BackupOptions
{
    /// <summary>Where dumps go. On the VPS: /var/bookstudio/backups.</summary>
    public string Folder { get; set; } = "";

    /// <summary>How many nightly dumps to keep.</summary>
    public int Keep { get; set; } = 14;

    public string PgDumpPath { get; set; } = "pg_dump";

    /// <summary>How many weekly zips of the book files and keys to keep (they can be large).</summary>
    public int KeepFiles { get; set; } = 2;
}

/// <summary>Nightly database dump with pg_dump (custom format, compressed). Restore steps are in docs/BACKUP.md.
/// The password goes to pg_dump through its environment, never on the command line or in logs.</summary>
public sealed class DatabaseBackup(
    IConfiguration configuration,
    IOptions<BackupOptions> options,
    BookStudioDbContext db,
    TimeProvider clock,
    ILogger<DatabaseBackup> logger)
{
    public async Task<string> RunAsync(CancellationToken cancellationToken = default)
    {
        var folder = string.IsNullOrWhiteSpace(options.Value.Folder)
            ? Path.Combine(Path.GetTempPath(), "bookstudio-backups")
            : options.Value.Folder;
        Directory.CreateDirectory(folder);

        var cs = new NpgsqlConnectionStringBuilder(configuration.GetConnectionString("Default"));
        var file = Path.Combine(folder, $"bookstudio-{clock.GetUtcNow():yyyyMMdd-HHmm}.dump");
        var start = new ProcessStartInfo(options.Value.PgDumpPath)
        {
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var arg in new[] { "--format=custom", "--no-owner", $"--file={file}", $"--host={cs.Host}", $"--port={cs.Port}", $"--username={cs.Username}", cs.Database ?? "bookstudio" })
        {
            start.ArgumentList.Add(arg);
        }

        start.Environment["PGPASSWORD"] = cs.Password ?? "";
        using var process = Process.Start(start) ?? throw new InvalidOperationException("pg_dump did not start.");
        var errors = await process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        if (process.ExitCode != 0)
        {
            db.Alerts.Add(new Alert { Level = AlertLevel.Warning, At = clock.GetUtcNow(), Message = "Last night's database backup failed. See the worker log." });
            await db.SaveChangesAsync(cancellationToken);
            throw new InvalidOperationException($"pg_dump failed ({process.ExitCode}): {errors}");
        }

        foreach (var old in Directory.GetFiles(folder, "bookstudio-*.dump").Order().Reverse().Skip(Math.Max(1, options.Value.Keep)))
        {
            File.Delete(old);
        }

        logger.LogInformation("Database backup written: {File} ({Bytes} bytes)", file, new FileInfo(file).Length);
        return file;
    }
}
