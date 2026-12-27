using BookStudio.Core.Common;
using BookStudio.Infrastructure.Imaging;
using StbImageSharp;

namespace BookStudio.Infrastructure.Settings;

/// <summary>The company logo that goes on every book cover. It is uploaded in Settings and kept in the file
/// store; the setting only remembers where.</summary>
public sealed class Branding(AppSettings settings, IFileStore files)
{
    public const string LogoPathKey = "Branding:LogoPath";
    /// <summary>Which of the brand's own logos was put in place, so each one is put in place only once.</summary>
    public const string BrandLogoKey = "Branding:BrandLogo";

    /// <summary>Change this when a new brand logo file ships with the app.</summary>
    public const string BrandLogoVersion = "2026-12-27";

    public const int MaxLogoBytes = 5 * 1024 * 1024;
    public const int MinLogoPixels = 200;

    /// <summary>The logo's path in the file store, or null when there is none.</summary>
    public async Task<string?> GetLogoPathAsync(CancellationToken cancellationToken = default)
    {
        var path = await settings.GetAsync(LogoPathKey, "", cancellationToken);
        return string.IsNullOrEmpty(path) || !files.Exists(path) ? null : path;
    }

    public async Task<byte[]?> GetLogoAsync(CancellationToken cancellationToken = default) =>
        await GetLogoPathAsync(cancellationToken) is { } path ? await files.ReadAsync(path, cancellationToken) : null;

    /// <summary>Checks and saves a new logo. Returns a problem in plain words, or null when it was saved.</summary>
    public async Task<string?> SaveLogoAsync(byte[] bytes, CancellationToken cancellationToken = default)
    {
        if (Describe(bytes) is { Problem: { } problem })
        {
            return problem;
        }

        // A logo on plain white (a round badge, say) gets a see-through background so it sits on any cover colour.
        bytes = LogoImage.Prepare(bytes);
        var path = $"branding/logo-{Guid.CreateVersion7():N}.png";
        await files.SaveAsync(path, bytes, cancellationToken);
        var old = await GetLogoPathAsync(cancellationToken);
        await settings.SetAsync(LogoPathKey, path, cancellationToken);
        await settings.SaveAsync(cancellationToken);

        // Books already laid out keep their files (they read the logo at layout time), so the old file can go.
        if (old is not null && old != path)
        {
            files.Delete(old);
        }

        return null;
    }

    /// <summary>The brand's own logo, exactly as the owner gave it.</summary>
    public static byte[] BrandLogo()
    {
        using var stream = typeof(Branding).Assembly.GetManifestResourceStream("BookStudio.Infrastructure.brand-logo.png")
            ?? throw new InvalidOperationException("The brand logo is missing from the app.");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    /// <summary>Makes the brand's own logo the one printed on every book. This happens once for each new brand logo:
    /// a logo the owner uploads or removes in Settings afterwards is left alone. The logo it replaces stays in the
    /// file store. Returns true when the logo was changed.</summary>
    public async Task<bool> UseBrandLogoAsync(CancellationToken cancellationToken = default)
    {
        if (await settings.GetAsync(BrandLogoKey, "", cancellationToken) == BrandLogoVersion)
        {
            return false;
        }

        var path = $"branding/brand-logo-{BrandLogoVersion}.png";
        await files.SaveAsync(path, LogoImage.Prepare(BrandLogo()), cancellationToken);
        await settings.SetAsync(LogoPathKey, path, cancellationToken);
        await settings.SetAsync(BrandLogoKey, BrandLogoVersion, cancellationToken);
        await settings.SaveAsync(cancellationToken);
        return true;
    }

    public async Task RemoveLogoAsync(CancellationToken cancellationToken = default)
    {
        var old = await GetLogoPathAsync(cancellationToken);
        await settings.SetAsync(LogoPathKey, "", cancellationToken);
        await settings.SaveAsync(cancellationToken);
        if (old is not null)
        {
            files.Delete(old);
        }
    }

    /// <summary>Reads a logo's size, or says why it can't be used.</summary>
    public static (int Width, int Height, string? Problem) Describe(byte[] bytes)
    {
        if (bytes.Length == 0)
        {
            return (0, 0, "The file is empty.");
        }

        if (bytes.Length > MaxLogoBytes)
        {
            return (0, 0, "The logo must be 5 MB or smaller.");
        }

        if (!IsPng(bytes) && !IsJpeg(bytes))
        {
            return (0, 0, "Use a PNG or JPEG file.");
        }

        try
        {
            using var stream = new MemoryStream(bytes);
            var info = ImageInfo.FromStream(stream);
            if (info is not { } size)
            {
                return (0, 0, "The file could not be read as an image.");
            }

            if (Math.Max(size.Width, size.Height) < MinLogoPixels)
            {
                return (size.Width, size.Height, $"The logo is too small to print sharply ({size.Width} × {size.Height} px). Use one at least {MinLogoPixels} px across; 1000 px is better.");
            }

            return (size.Width, size.Height, null);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException)
        {
            return (0, 0, "The file could not be read as an image.");
        }
    }

    private static bool IsPng(byte[] b) => b.Length > 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47;

    private static bool IsJpeg(byte[] b) => b.Length > 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF;
}
