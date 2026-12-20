using StbImageSharp;

namespace BookStudio.Infrastructure.Imaging;

/// <summary>Helpers for full-colour pictures (the cover picture): reading their size and enlarging them
/// smoothly so they print at 300 DPI.</summary>
public static class ColourPicture
{
    /// <summary>The width and height in pixels, or (0, 0) when the bytes are not a picture.</summary>
    public static (int Width, int Height) Size(byte[] image)
    {
        using var stream = new MemoryStream(image);
        var info = ImageInfo.FromStream(stream);
        return info is { } i ? (i.Width, i.Height) : (0, 0);
    }

    /// <summary>Enlarges a picture <paramref name="factor"/> times with smooth (bilinear) blending, as an RGB PNG.</summary>
    public static byte[] Enlarge(byte[] image, int factor, int dpi)
    {
        if (factor <= 1)
        {
            return image;
        }

        var source = ImageResult.FromMemory(image, ColorComponents.RedGreenBlue);
        var (sw, sh) = (source.Width, source.Height);
        var (dw, dh) = (sw * factor, sh * factor);
        var src = source.Data;
        var dst = new byte[dw * dh * 3];
        for (var y = 0; y < dh; y++)
        {
            var fy = Math.Clamp((y + 0.5f) / factor - 0.5f, 0, sh - 1);
            var y0 = (int)fy;
            var y1 = Math.Min(y0 + 1, sh - 1);
            var ty = fy - y0;
            for (var x = 0; x < dw; x++)
            {
                var fx = Math.Clamp((x + 0.5f) / factor - 0.5f, 0, sw - 1);
                var x0 = (int)fx;
                var x1 = Math.Min(x0 + 1, sw - 1);
                var tx = fx - x0;
                for (var c = 0; c < 3; c++)
                {
                    var top = src[(y0 * sw + x0) * 3 + c] * (1 - tx) + src[(y0 * sw + x1) * 3 + c] * tx;
                    var bottom = src[(y1 * sw + x0) * 3 + c] * (1 - tx) + src[(y1 * sw + x1) * 3 + c] * tx;
                    dst[(y * dw + x) * 3 + c] = (byte)Math.Round(top * (1 - ty) + bottom * ty);
                }
            }
        }

        return PngWriter.WriteRgb(dw, dh, dst, dpi);
    }
}
