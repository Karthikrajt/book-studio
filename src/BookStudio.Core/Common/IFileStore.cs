namespace BookStudio.Core.Common;

/// <summary>Where book files (images, PDFs) are kept. On the VPS: the local disk under /var/bookstudio/files.
/// Paths are relative, use forward slashes, and never leave the store.</summary>
public interface IFileStore
{
    Task SaveAsync(string path, byte[] content, CancellationToken cancellationToken = default);
    Task<byte[]> ReadAsync(string path, CancellationToken cancellationToken = default);
    Stream OpenRead(string path);
    bool Exists(string path);
    void Delete(string path);

    /// <summary>The full path on disk, for libraries that need a file name.</summary>
    string FullPath(string path);
}
