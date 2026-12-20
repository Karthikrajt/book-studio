using StbImageSharp;

namespace BookStudio.Infrastructure.Imaging;

/// <summary>Gets an uploaded logo ready for print: the plain white background around a badge (a round logo
/// on white, say) becomes see-through so it sits on any cover colour, the empty edges are trimmed, and a very
/// large logo is made smaller so the PDFs stay light.</summary>
public static class LogoImage
{
    /// <summary>The longest side of a prepared logo, in pixels: about 640 DPI at the largest printed size.</summary>
    public const int MaxSide = 900;

    /// <summary>How close to white a background pixel must be (each of red, green and blue at least this).</summary>
    private const int WhiteFloor = 226;

    /// <summary>Returns the prepared logo as a PNG with transparency.</summary>
    public static byte[] Prepare(byte[] image)
    {
        var decoded = ImageResult.FromMemory(image, ColorComponents.RedGreenBlueAlpha);
        var (width, height, rgba) = (decoded.Width, decoded.Height, decoded.Data);

        if (!HasSeeThroughEdge(rgba, width, height))
        {
            ClearWhiteBackground(rgba, width, height);
        }

        (width, height, rgba) = Trim(rgba, width, height);
        (width, height, rgba) = Shrink(rgba, width, height, MaxSide);
        return PngWriter.WriteRgba(width, height, rgba, 300);
    }

    /// <summary>True when the logo's four corners are see-through, as with a round badge after
    /// <see cref="Prepare"/>. Such a logo is printed on its own, without a white card behind it.</summary>
    public static bool HasClearCorners(byte[] image)
    {
        try
        {
            var decoded = ImageResult.FromMemory(image, ColorComponents.RedGreenBlueAlpha);
            int w = decoded.Width, h = decoded.Height;
            int[] corners = [0, w - 1, (h - 1) * w, (h - 1) * w + w - 1];
            return corners.All(i => decoded.Data[i * 4 + 3] < 16);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return false;
        }
    }

    private static bool IsWhite(byte[] rgba, int i) =>
        rgba[i * 4] >= WhiteFloor && rgba[i * 4 + 1] >= WhiteFloor && rgba[i * 4 + 2] >= WhiteFloor;

    private static bool HasSeeThroughEdge(byte[] rgba, int w, int h)
    {
        var clear = 0;
        var edge = 0;
        foreach (var i in EdgePixels(w, h))
        {
            edge++;
            if (rgba[i * 4 + 3] < 128)
            {
                clear++;
            }
        }

        return clear > edge / 4;
    }

    private static IEnumerable<int> EdgePixels(int w, int h)
    {
        for (var x = 0; x < w; x++)
        {
            yield return x;
            yield return (h - 1) * w + x;
        }

        for (var y = 1; y < h - 1; y++)
        {
            yield return y * w;
            yield return y * w + w - 1;
        }
    }

    /// <summary>Makes the white that touches the edge see-through (a flood fill from the edges, so white inside
    /// the logo stays), then softens the cut so no white rim shows on a coloured cover.</summary>
    private static void ClearWhiteBackground(byte[] rgba, int w, int h)
    {
        var cleared = new bool[w * h];
        var queue = new Queue<int>();
        foreach (var i in EdgePixels(w, h))
        {
            if (!cleared[i] && IsWhite(rgba, i))
            {
                cleared[i] = true;
                queue.Enqueue(i);
            }
        }

        while (queue.Count > 0)
        {
            var i = queue.Dequeue();
            int x = i % w, y = i / w;
            Visit(x - 1, y);
            Visit(x + 1, y);
            Visit(x, y - 1);
            Visit(x, y + 1);
        }

        for (var i = 0; i < cleared.Length; i++)
        {
            if (cleared[i])
            {
                rgba[i * 4 + 3] = 0;
            }
        }

        // Pixels on the cut are a mix of the badge's edge and the white paper: the whiter they are, the more see-through.
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var i = y * w + x;
                if (cleared[i] || !NearCleared(x, y))
                {
                    continue;
                }

                var lightest = Math.Min(rgba[i * 4], Math.Min(rgba[i * 4 + 1], rgba[i * 4 + 2]));
                var alpha = Math.Clamp((255 - lightest) * 255 / (255 - 150), 0, 255);
                rgba[i * 4 + 3] = (byte)Math.Min(rgba[i * 4 + 3], alpha);
            }
        }

        void Visit(int x, int y)
        {
            if (x < 0 || y < 0 || x >= w || y >= h)
            {
                return;
            }

            var i = y * w + x;
            if (!cleared[i] && IsWhite(rgba, i))
            {
                cleared[i] = true;
                queue.Enqueue(i);
            }
        }

        bool NearCleared(int x, int y)
        {
            for (var dy = -2; dy <= 2; dy++)
            {
                for (var dx = -2; dx <= 2; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx >= 0 && ny >= 0 && nx < w && ny < h && cleared[ny * w + nx])
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }

    /// <summary>Cuts away see-through rows and columns around the logo.</summary>
    private static (int, int, byte[]) Trim(byte[] rgba, int w, int h)
    {
        int left = w, right = -1, top = h, bottom = -1;
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                if (rgba[(y * w + x) * 4 + 3] >= 16)
                {
                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                    top = Math.Min(top, y);
                    bottom = Math.Max(bottom, y);
                }
            }
        }

        if (right < 0 || (left == 0 && top == 0 && right == w - 1 && bottom == h - 1))
        {
            return (w, h, rgba);
        }

        int nw = right - left + 1, nh = bottom - top + 1;
        var trimmed = new byte[nw * nh * 4];
        for (var y = 0; y < nh; y++)
        {
            Buffer.BlockCopy(rgba, ((top + y) * w + left) * 4, trimmed, y * nw * 4, nw * 4);
        }

        return (nw, nh, trimmed);
    }

    /// <summary>Makes the logo smaller by averaging blocks of pixels (weighted by how see-through they are,
    /// so the edge doesn't pick up a dark or white fringe).</summary>
    private static (int, int, byte[]) Shrink(byte[] rgba, int w, int h, int maxSide)
    {
        if (Math.Max(w, h) <= maxSide)
        {
            return (w, h, rgba);
        }

        var scale = (double)maxSide / Math.Max(w, h);
        int nw = Math.Max(1, (int)Math.Round(w * scale)), nh = Math.Max(1, (int)Math.Round(h * scale));
        var output = new byte[nw * nh * 4];
        for (var y = 0; y < nh; y++)
        {
            int y0 = y * h / nh, y1 = Math.Max(y0 + 1, (y + 1) * h / nh);
            for (var x = 0; x < nw; x++)
            {
                int x0 = x * w / nw, x1 = Math.Max(x0 + 1, (x + 1) * w / nw);
                double r = 0, g = 0, b = 0, a = 0;
                var count = 0;
                for (var sy = y0; sy < y1; sy++)
                {
                    for (var sx = x0; sx < x1; sx++)
                    {
                        var i = (sy * w + sx) * 4;
                        double alpha = rgba[i + 3];
                        r += rgba[i] * alpha;
                        g += rgba[i + 1] * alpha;
                        b += rgba[i + 2] * alpha;
                        a += alpha;
                        count++;
                    }
                }

                var o = (y * nw + x) * 4;
                if (a > 0)
                {
                    output[o] = (byte)Math.Round(r / a);
                    output[o + 1] = (byte)Math.Round(g / a);
                    output[o + 2] = (byte)Math.Round(b / a);
                }

                output[o + 3] = (byte)Math.Round(a / count);
            }
        }

        return (nw, nh, output);
    }
}
