using BookStudio.Core.Common;

namespace BookStudio.Infrastructure.Files;

/// <summary>Keeps files on the local disk under one root folder (on the VPS: /var/bookstudio/files).</summary>
public sealed class LocalFileStore(string root) : IFileStore
{
    private readonly string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));

    public async Task SaveAsync(string path, byte[] content, CancellationToken cancellationToken = default)
    {
        var full = FullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        // Write to a temporary file first so a half-written file is never read.
        var temp = full + ".tmp";
        await File.WriteAllBytesAsync(temp, content, cancellationToken);
        File.Move(temp, full, overwrite: true);
    }

    public Task<byte[]> ReadAsync(string path, CancellationToken cancellationToken = default) =>
        File.ReadAllBytesAsync(FullPath(path), cancellationToken);

    public Stream OpenRead(string path) => File.OpenRead(FullPath(path));

    public bool Exists(string path) => File.Exists(FullPath(path));

    public void Delete(string path)
    {
        var full = FullPath(path);
        if (File.Exists(full))
        {
            File.Delete(full);
        }
    }

    public string FullPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || Path.IsPathRooted(path) || path.Contains('\\') ||
            path.Split('/').Any(part => part is ".." or "." or ""))
        {
            throw new ArgumentException($"Not a valid file store path: {path}", nameof(path));
        }

        var full = Path.GetFullPath(Path.Combine(root, path));
        if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new ArgumentException($"Path leaves the file store: {path}", nameof(path));
        }

        return full;
    }
}
