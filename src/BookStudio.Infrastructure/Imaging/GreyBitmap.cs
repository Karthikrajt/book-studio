namespace BookStudio.Infrastructure.Imaging;

/// <summary>A greyscale picture as a plain byte array (0 = black, 255 = white), with the few drawing and
/// clean-up steps colouring pages need.</summary>
public sealed class GreyBitmap
{
    public int Width { get; }
    public int Height { get; }
    public byte[] Pixels { get; }

    public GreyBitmap(int width, int height, byte fill = 255)
    {
        Width = width;
        Height = height;
        Pixels = new byte[width * height];
        Array.Fill(Pixels, fill);
    }

    private GreyBitmap(int width, int height, byte[] pixels)
    {
        Width = width;
        Height = height;
        Pixels = pixels;
    }

    public byte this[int x, int y]
    {
        get => Pixels[y * Width + x];
        set => Pixels[y * Width + x] = value;
    }

    /// <summary>Reads a PNG or JPEG as greyscale. Transparent areas count as white.</summary>
    public static GreyBitmap FromImageBytes(byte[] bytes)
    {
        var image = StbImageSharp.ImageResult.FromMemory(bytes, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
        var data = image.Data;
        var pixels = new byte[image.Width * image.Height];
        for (var i = 0; i < pixels.Length; i++)
        {
            var r = data[i * 4];
            var g = data[i * 4 + 1];
            var b = data[i * 4 + 2];
            var alpha = data[i * 4 + 3] / 255.0;
            var lum = (0.299 * r + 0.587 * g + 0.114 * b) / 255.0;
            pixels[i] = (byte)Math.Round(255 * (lum * alpha + (1 - alpha)));
        }

        return new GreyBitmap(image.Width, image.Height, pixels);
    }

    /// <summary>Writes an 8-bit greyscale PNG with its print resolution.</summary>
    public byte[] ToPng(int dpi = 300) => PngWriter.WriteGrey(Width, Height, Pixels, dpi);

    /// <summary>A resized copy: area averaging when shrinking, bilinear when enlarging.
    /// The caller thresholds again afterwards.</summary>
    public GreyBitmap Resize(int width, int height)
    {
        var result = new GreyBitmap(width, height);
        var sx = (double)Width / width;
        var sy = (double)Height / height;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                double value;
                if (sx >= 1 && sy >= 1)
                {
                    // Average every source pixel that falls in this target pixel.
                    var x0 = (int)(x * sx);
                    var y0 = (int)(y * sy);
                    var x1 = Math.Min(Width, Math.Max(x0 + 1, (int)((x + 1) * sx)));
                    var y1 = Math.Min(Height, Math.Max(y0 + 1, (int)((y + 1) * sy)));
                    long sum = 0;
                    for (var yy = y0; yy < y1; yy++)
                    {
                        var row = yy * Width;
                        for (var xx = x0; xx < x1; xx++)
                        {
                            sum += Pixels[row + xx];
                        }
                    }

                    value = (double)sum / ((x1 - x0) * (y1 - y0));
                }
                else
                {
                    var fx = Math.Clamp((x + 0.5) * sx - 0.5, 0, Width - 1);
                    var fy = Math.Clamp((y + 0.5) * sy - 0.5, 0, Height - 1);
                    var ix = (int)fx;
                    var iy = (int)fy;
                    var jx = Math.Min(ix + 1, Width - 1);
                    var jy = Math.Min(iy + 1, Height - 1);
                    var tx = fx - ix;
                    var ty = fy - iy;
                    var top = Pixels[iy * Width + ix] * (1 - tx) + Pixels[iy * Width + jx] * tx;
                    var bottom = Pixels[jy * Width + ix] * (1 - tx) + Pixels[jy * Width + jx] * tx;
                    value = top * (1 - ty) + bottom * ty;
                }

                result.Pixels[y * width + x] = (byte)Math.Round(value);
            }
        }

        return result;
    }

    // ---- Drawing (used by the fake image model) ----

    /// <summary>Draws the outline of an ellipse.</summary>
    public void DrawEllipse(float cx, float cy, float rx, float ry, float thickness)
    {
        var half = thickness / 2;
        var minR = Math.Min(rx, ry);
        ForBox(cx - rx - thickness, cy - ry - thickness, cx + rx + thickness, cy + ry + thickness, (x, y) =>
        {
            var dx = (x - cx) / rx;
            var dy = (y - cy) / ry;
            var r = MathF.Sqrt(dx * dx + dy * dy);
            return MathF.Abs(r - 1) * minR <= half;
        });
    }

    /// <summary>Fills an ellipse with black.</summary>
    public void FillEllipse(float cx, float cy, float rx, float ry) =>
        ForBox(cx - rx, cy - ry, cx + rx, cy + ry, (x, y) =>
        {
            var dx = (x - cx) / rx;
            var dy = (y - cy) / ry;
            return dx * dx + dy * dy <= 1;
        });

    /// <summary>Draws a thick straight line with round ends.</summary>
    public void DrawLine(float x1, float y1, float x2, float y2, float thickness)
    {
        var half = thickness / 2;
        var lx = x2 - x1;
        var ly = y2 - y1;
        var lengthSquared = lx * lx + ly * ly;
        ForBox(Math.Min(x1, x2) - half, Math.Min(y1, y2) - half, Math.Max(x1, x2) + half, Math.Max(y1, y2) + half, (x, y) =>
        {
            var t = lengthSquared == 0 ? 0 : Math.Clamp(((x - x1) * lx + (y - y1) * ly) / lengthSquared, 0, 1);
            var px = x1 + t * lx - x;
            var py = y1 + t * ly - y;
            return px * px + py * py <= half * half;
        });
    }

    public void DrawPolygon(IReadOnlyList<(float X, float Y)> points, float thickness)
    {
        for (var i = 0; i < points.Count; i++)
        {
            var a = points[i];
            var b = points[(i + 1) % points.Count];
            DrawLine(a.X, a.Y, b.X, b.Y, thickness);
        }
    }

    private void ForBox(float left, float top, float right, float bottom, Func<float, float, bool> inside)
    {
        var x0 = Math.Max(0, (int)MathF.Floor(left));
        var y0 = Math.Max(0, (int)MathF.Floor(top));
        var x1 = Math.Min(Width - 1, (int)MathF.Ceiling(right));
        var y1 = Math.Min(Height - 1, (int)MathF.Ceiling(bottom));
        for (var y = y0; y <= y1; y++)
        {
            for (var x = x0; x <= x1; x++)
            {
                if (inside(x + 0.5f, y + 0.5f))
                {
                    Pixels[y * Width + x] = 0;
                }
            }
        }
    }

    // ---- Clean-up (used for every colouring page) ----

    /// <summary>Pure black and white: darker than <paramref name="threshold"/> becomes black.</summary>
    public void Threshold(byte threshold = 160)
    {
        for (var i = 0; i < Pixels.Length; i++)
        {
            Pixels[i] = Pixels[i] < threshold ? (byte)0 : (byte)255;
        }
    }

    /// <summary>Removes black specks: groups of touching black pixels smaller than <paramref name="minPixels"/>.</summary>
    public int RemoveSpecks(int minPixels)
    {
        var seen = new bool[Pixels.Length];
        var stack = new Stack<int>();
        var group = new List<int>();
        var removed = 0;
        for (var start = 0; start < Pixels.Length; start++)
        {
            if (seen[start] || Pixels[start] != 0)
            {
                continue;
            }

            group.Clear();
            stack.Push(start);
            seen[start] = true;
            while (stack.Count > 0)
            {
                var i = stack.Pop();
                group.Add(i);
                var x = i % Width;
                var y = i / Width;
                for (var dy = -1; dy <= 1; dy++)
                {
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        var nx = x + dx;
                        var ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= Width || ny >= Height)
                        {
                            continue;
                        }

                        var n = ny * Width + nx;
                        if (!seen[n] && Pixels[n] == 0)
                        {
                            seen[n] = true;
                            stack.Push(n);
                        }
                    }
                }
            }

            if (group.Count < minPixels)
            {
                foreach (var i in group)
                {
                    Pixels[i] = 255;
                }

                removed++;
            }
        }

        return removed;
    }

    /// <summary>Makes black lines thicker by <paramref name="radius"/> pixels.</summary>
    public void Thicken(int radius)
    {
        if (radius <= 0)
        {
            return;
        }

        var source = (byte[])Pixels.Clone();
        // Horizontal pass, then vertical pass (a square brush).
        var temp = new byte[Pixels.Length];
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                byte v = 255;
                for (var k = Math.Max(0, x - radius); k <= Math.Min(Width - 1, x + radius) && v != 0; k++)
                {
                    v = Math.Min(v, source[y * Width + k]);
                }

                temp[y * Width + x] = v;
            }
        }

        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                byte v = 255;
                for (var k = Math.Max(0, y - radius); k <= Math.Min(Height - 1, y + radius) && v != 0; k++)
                {
                    v = Math.Min(v, temp[k * Width + x]);
                }

                Pixels[y * Width + x] = v;
            }
        }
    }

    /// <summary>The smallest box holding every pixel darker than <paramref name="threshold"/>, or null if blank.</summary>
    public (int X, int Y, int W, int H)? InkBounds(byte threshold = 128)
    {
        int minX = Width, minY = Height, maxX = -1, maxY = -1;
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                if (Pixels[y * Width + x] < threshold)
                {
                    minX = Math.Min(minX, x);
                    maxX = Math.Max(maxX, x);
                    minY = Math.Min(minY, y);
                    maxY = Math.Max(maxY, y);
                }
            }
        }

        return maxX < 0 ? null : (minX, minY, maxX - minX + 1, maxY - minY + 1);
    }

    public GreyBitmap Crop(int x, int y, int w, int h)
    {
        var result = new GreyBitmap(w, h);
        for (var row = 0; row < h; row++)
        {
            Array.Copy(Pixels, (y + row) * Width + x, result.Pixels, row * w, w);
        }

        return result;
    }

    /// <summary>Copies <paramref name="source"/> onto this bitmap with its top-left corner at (x, y).</summary>
    public void Paste(GreyBitmap source, int x, int y)
    {
        for (var row = 0; row < source.Height; row++)
        {
            var ty = y + row;
            if (ty < 0 || ty >= Height)
            {
                continue;
            }

            for (var col = 0; col < source.Width; col++)
            {
                var tx = x + col;
                if (tx >= 0 && tx < Width)
                {
                    Pixels[ty * Width + tx] = source.Pixels[row * source.Width + col];
                }
            }
        }
    }

    // ---- Measures (used by the quality checks) ----

    /// <summary>Share of pixels that are neither nearly white nor nearly black (grey shading).</summary>
    public double GreyShare()
    {
        var grey = Pixels.Count(p => p is > 40 and < 215);
        return (double)grey / Pixels.Length;
    }

    /// <summary>Share of pixels that are black (below 128).</summary>
    public double InkShare() => (double)Pixels.Count(p => p < 128) / Pixels.Length;

    /// <summary>Counts separate white regions (4-connected). Each closed shape a child can colour is one region,
    /// so a page with very few regions is probably open lines that leak, and very many means too much detail.</summary>
    public int CountWhiteRegions(int minPixels)
    {
        var seen = new bool[Pixels.Length];
        var stack = new Stack<int>();
        var regions = 0;
        for (var start = 0; start < Pixels.Length; start++)
        {
            if (seen[start] || Pixels[start] < 128)
            {
                continue;
            }

            var size = 0;
            stack.Push(start);
            seen[start] = true;
            while (stack.Count > 0)
            {
                var i = stack.Pop();
                size++;
                var x = i % Width;
                var y = i / Width;
                if (x > 0) Visit(i - 1);
                if (x < Width - 1) Visit(i + 1);
                if (y > 0) Visit(i - Width);
                if (y < Height - 1) Visit(i + Width);
            }

            if (size >= minPixels)
            {
                regions++;
            }
        }

        return regions;

        void Visit(int n)
        {
            if (!seen[n] && Pixels[n] >= 128)
            {
                seen[n] = true;
                stack.Push(n);
            }
        }
    }

    /// <summary>Share of ink inside the outer margin band (how close the drawing runs to the page edge).</summary>
    public double InkInMargin(int margin)
    {
        var ink = 0;
        var total = 0;
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                if (x < margin || y < margin || x >= Width - margin || y >= Height - margin)
                {
                    total++;
                    if (Pixels[y * Width + x] < 128)
                    {
                        ink++;
                    }
                }
            }
        }

        return total == 0 ? 0 : (double)ink / total;
    }
}
