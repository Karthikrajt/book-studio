using System.IO.Compression;
using BookStudio.Core.Common;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Kids;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BookStudio.Infrastructure.Backup;

/// <summary>Weekly zip of the book files (drawings, PDFs, logo) and the data-protection keys (without them the
/// saved AI key can't be read after a restore). Written next to the database dumps; docs/BACKUP.md says how to copy
/// them off the server. Half-written files (*.tmp) are skipped.</summary>
public sealed class FilesBackup(
    IConfiguration configuration,
    IOptions<BackupOptions> options,
    BookStudioDbContext db,
    TimeProvider clock,
    ILogger<FilesBackup> logger)
{
    public async Task<string> RunAsync(CancellationToken cancellationToken = default)
    {
        var folder = string.IsNullOrWhiteSpace(options.Value.Folder)
            ? Path.Combine(Path.GetTempPath(), "bookstudio-backups")
            : options.Value.Folder;
        Directory.CreateDirectory(folder);
        var artworks = Path.Combine(configuration["Files:Root"] ?? "", ArtworkService.Folder.Replace('/', Path.DirectorySeparatorChar));
        var file = await WriteAsync(folder, "bookstudio-files", async zip =>
        {
            await AddFolderAsync(zip, configuration["Files:Root"], "files", artworks, cancellationToken);
            await AddFolderAsync(zip, configuration["DataProtection:KeysPath"], "keys", without: null, cancellationToken);
        }, cancellationToken);
        // Children's pictures have a copy of their own: they grow on their own, and a deleted account must be gone from the copies within weeks.
        if (!string.IsNullOrWhiteSpace(configuration["Files:Root"]) && Directory.Exists(artworks))
        {
            await WriteAsync(folder, "bookstudio-artwork", zip => AddFolderAsync(zip, artworks, "files/" + ArtworkService.Folder, without: null, cancellationToken), cancellationToken);
        }

        return file;
    }

    private async Task<string> WriteAsync(string folder, string name, Func<ZipArchive, Task> fill, CancellationToken cancellationToken)
    {
        var file = Path.Combine(folder, $"{name}-{clock.GetUtcNow():yyyyMMdd-HHmm}.zip");
        var temp = file + ".tmp";
        try
        {
            await using (var stream = File.Create(temp))
            await using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                await fill(zip);
            }

            File.Move(temp, file, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            File.Delete(temp);
            db.Alerts.Add(new Alert { Level = AlertLevel.Warning, At = clock.GetUtcNow(), Message = "This week's backup of the book files failed. See the worker log." });
            await db.SaveChangesAsync(cancellationToken);
            throw;
        }

        foreach (var old in Directory.GetFiles(folder, $"{name}-*.zip").Order().Reverse().Skip(Math.Max(1, options.Value.KeepFiles)))
        {
            File.Delete(old);
        }

        logger.LogInformation("Files backup written: {File} ({Bytes} bytes)", file, new FileInfo(file).Length);
        return file;
    }

    private static async Task AddFolderAsync(ZipArchive zip, string? root, string prefix, string? without, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
        {
            return;
        }

        foreach (var path in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Where(p => !p.EndsWith(".tmp", StringComparison.Ordinal) && (without is null || !p.StartsWith(without + Path.DirectorySeparatorChar, StringComparison.Ordinal))))
        {
            var name = prefix + "/" + Path.GetRelativePath(root, path).Replace('\\', '/');
            var entry = zip.CreateEntry(name, path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ? CompressionLevel.NoCompression : CompressionLevel.Optimal);
            await using var target = await entry.OpenAsync(cancellationToken);
            await using var source = File.OpenRead(path);
            await source.CopyToAsync(target, cancellationToken);
        }
    }
}
