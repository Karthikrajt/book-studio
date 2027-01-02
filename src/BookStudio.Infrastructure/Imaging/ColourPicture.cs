using BookStudio.Core.Books;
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

    /// <summary>Cuts a picture to a width-to-height <paramref name="aspect"/>, keeping the middle across and,
    /// from top to bottom, taking <paramref name="topShare"/> of the cut from the top (the sky above the title).</summary>
    public static byte[] CropToAspect(byte[] image, double aspect, double topShare, int dpi)
    {
        var source = ImageResult.FromMemory(image, ColorComponents.RedGreenBlue);
        var (w, h) = (source.Width, source.Height);
        int cw = w, ch = h;
        if (w / (double)h > aspect)
        {
            cw = (int)Math.Round(h * aspect);
        }
        else
        {
            ch = (int)Math.Round(w / aspect);
        }

        if (cw == w && ch == h)
        {
            return image;
        }

        var left = (w - cw) / 2;
        var top = (int)Math.Round((h - ch) * Math.Clamp(topShare, 0, 1));
        var output = new byte[cw * ch * 3];
        for (var y = 0; y < ch; y++)
        {
            Buffer.BlockCopy(source.Data, ((top + y) * w + left) * 3, output, y * cw * 3, cw * 3);
        }

        return PngWriter.WriteRgb(cw, ch, output, dpi);
    }

    /// <summary>The same picture in greys, on white where it was see-through.</summary>
    public static byte[] Grey(byte[] image, int dpi = PrintSpec.Dpi)
    {
        var source = ImageResult.FromMemory(image, ColorComponents.RedGreenBlueAlpha);
        var output = new byte[source.Width * source.Height];
        for (var i = 0; i < output.Length; i++)
        {
            var (r, g, b, a) = (source.Data[i * 4], source.Data[i * 4 + 1], source.Data[i * 4 + 2], source.Data[i * 4 + 3]);
            output[i] = (byte)(255 - (255 - (r * 299 + g * 587 + b * 114) / 1000) * a / 255);
        }

        return PngWriter.WriteGrey(source.Width, source.Height, output, dpi);
    }

    /// <summary>Cuts out a part of a picture.</summary>
    public static byte[] Cut(byte[] image, int left, int top, int width, int height, int dpi)
    {
        var source = ImageResult.FromMemory(image, ColorComponents.RedGreenBlue);
        var output = new byte[width * height * 3];
        for (var y = 0; y < height; y++)
        {
            Buffer.BlockCopy(source.Data, ((top + y) * source.Width + left) * 3, output, y * width * 3, width * 3);
        }

        return PngWriter.WriteRgb(width, height, output, dpi);
    }

    /// <summary>Gives painted words more room above them: when the first navy letters start less than
    /// <paramref name="room"/> pixels from the top, the strip above them is stretched to that height. The picture gets
    /// that much taller. Unchanged when there is room enough, or no clear strip above the words to stretch.</summary>
    public static byte[] MakeRoomAboveWords(byte[] image, int room, int dpi)
    {
        var source = ImageResult.FromMemory(image, ColorComponents.RedGreenBlue);
        var (w, h, data) = (source.Width, source.Height, source.Data);
        var outline = Math.Max(1, w / 100);
        var letters = -1;
        for (var y = 0; y < Math.Min(h, room + outline) && letters < 0; y++)
        {
            var navy = 0;
            for (var x = w / 10; x < w - w / 10; x++)
            {
                var i = (y * w + x) * 3;
                var (r, g, b) = (data[i], data[i + 1], data[i + 2]);
                navy += b > 50 && b > r + 30 && b > g + 20 && r < 70 && g < 90 ? 1 : 0;
            }

            letters = navy > w / 100 ? y : -1;
        }

        // The letters have a white outline, which must not be stretched.
        var clear = letters - outline;
        if (letters < 0 || clear < 3 || clear >= room)
        {
            return image;
        }

        var extra = room - clear;
        var output = new byte[w * (h + extra) * 3];
        for (var y = 0; y < room; y++)
        {
            var from = y * (clear - 1) / (double)(room - 1);
            var (y0, part) = ((int)from, from - (int)from);
            var y1 = Math.Min(y0 + 1, clear - 1);
            for (var i = 0; i < w * 3; i++)
            {
                output[y * w * 3 + i] = (byte)Math.Round(data[y0 * w * 3 + i] * (1 - part) + data[y1 * w * 3 + i] * part);
            }
        }

        Buffer.BlockCopy(data, clear * w * 3, output, room * w * 3, (h - clear) * w * 3);
        return PngWriter.WriteRgb(w, h + extra, output, dpi);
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
