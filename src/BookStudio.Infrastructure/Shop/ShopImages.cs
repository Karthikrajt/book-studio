using BookStudio.Core.Common;
using BookStudio.Core.Shop;
using BookStudio.Infrastructure.Imaging;

namespace BookStudio.Infrastructure.Shop;

/// <summary>Pictures of the shop. Every picture is read and written anew, so what customers get is a real picture of a
/// sensible size, without the place and camera notes a phone puts into its photos.</summary>
public sealed class ShopImages(IFileStore files)
{
    public const int MaxBytes = 12 * 1024 * 1024;
    private const int MaxSide = 1200, MaxPixels = 60_000_000;

    public static string Path(string name) => $"shop/images/{name}";

    /// <summary>A file name the shop itself gave, and nothing that could lead to another folder.</summary>
    public static bool IsName(string name) => name.Length is > 5 and < 80 && name.EndsWith(".webp", StringComparison.Ordinal) && name[..^5].All(c => char.IsAsciiLetterOrDigit(c) || c == '-');

    /// <summary>Saves a picture and returns its file name.</summary>
    public async Task<string> SaveAsync(byte[] picture, CancellationToken cancellationToken = default)
    {
        var name = $"{Guid.CreateVersion7():N}.webp";
        await files.SaveAsync(Path(name), Smaller(picture), cancellationToken);
        return name;
    }

    private static byte[] Smaller(byte[] picture)
    {
        try
        {
            var (width, height) = picture.Length <= MaxBytes ? ColourPicture.Size(picture) : (0, 0);
            if (width is < 50 || height < 50 || (long)width * height > MaxPixels)
            {
                throw new ShopRuleException("Use a JPG or PNG picture of at most 12 MB and at least 50 pixels.", "file");
            }

            return WebPicture.From(picture, MaxSide);
        }
        catch (Exception ex) when (ex is not ShopRuleException)
        {
            throw new ShopRuleException("This file isn't a picture the shop can read. Use JPG or PNG.", "file");
        }
    }
}
