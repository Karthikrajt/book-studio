using BookStudio.Infrastructure.Layout;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace BookStudio.Infrastructure.Imaging;

/// <summary>Small pictures for screens, as WebP. QuestPDF makes them, so no other picture library is needed.</summary>
public static class WebPicture
{
    static WebPicture() => ColouringBookLayout.EnsureFonts(); // Also sets QuestPDF's licence.

    /// <summary>The picture with its longer side at most this many pixels. A smaller one keeps its size.</summary>
    public static byte[] From(byte[] picture, int maxSide)
    {
        var (width, height) = ColourPicture.Size(picture);
        var scale = Math.Min(1, maxSide / (float)Math.Max(width, height));
        return Document.Create(d => d.Page(p =>
        {
            p.Size(MathF.Round(width * scale), MathF.Round(height * scale));
            p.Content().Image(picture).FitUnproportionally();
        })).GenerateImages(new ImageGenerationSettings { ImageFormat = ImageFormat.Webp, RasterDpi = 72, ImageCompressionQuality = ImageCompressionQuality.High }).Single();
    }
}
