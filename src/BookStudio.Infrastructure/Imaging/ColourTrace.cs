using BookStudio.Core.Books;
using StbImageSharp;

namespace BookStudio.Infrastructure.Imaging;

/// <summary>Takes the page to colour from a colour picture with black outlines: the outlines stay, the colours go. The
/// two pages of a "colouring with example" book then match line for line, with no second AI picture.</summary>
public static class ColourTrace
{
    public const string OutlinesCheck = "Outlines kept";
    public const string PatchesCheck = "No black patches";

    /// <summary>A pixel whose brightest colour is below this is outline. Dark red or blue is brighter than that.</summary>
    private const byte Dark = 85;

    /// <summary>More lost outlines than this (share of all colour borders) spoils the page.</summary>
    private const double MaxLost = 0.2;

    /// <summary>More of the page than this under dense black (hair strands, hatching) can't be coloured.</summary>
    private const double MaxDense = 0.05;

    /// <summary>The page to colour, in the shape of <paramref name="picture"/> and at least the print size.</summary>
    public static GreyBitmap Lines(byte[] picture)
    {
        var small = Brightness(ImageResult.FromMemory(picture, ColorComponents.RedGreenBlue));
        var (minW, minH) = PrintSpec.DrawingPixels;
        var scale = Math.Max((double)minW / small.Width, (double)minH / small.Height);
        var page = small.Resize((int)Math.Ceiling(small.Width * scale), (int)Math.Ceiling(small.Height * scale));
        page.Threshold(Dark);
        page.RemoveSpecks(minPixels: 200);
        HollowOut(page, widest: page.Width / 50, rim: Math.Max(3, page.Width / 170));
        Embolden(page);
        return page;
    }

    /// <summary>Makes the outlines of a page to colour bold (about 1.3 mm in print), whatever their width was. Lines that are
    /// bold already stay as they are, so a page can go through this again.</summary>
    public static void Embolden(GreyBitmap page)
    {
        var (w, h) = (page.Width, page.Height);
        var ink = Array.ConvertAll(page.Pixels, p => p < 128);
        long area = 0, edges = 0;
        for (var i = 0; i < ink.Length; i++)
        {
            area += ink[i] ? 1 : 0;
            edges += (i % w > 0 && ink[i] != ink[i - 1] ? 1 : 0) + (i >= w && ink[i] != ink[i - w] ? 1 : 0);
        }

        if (edges == 0)
        {
            return;
        }

        // A line has two edges; counted in pixel steps, a slanting edge is 4/pi times too long.
        var width = 2 * area / (edges * Math.PI / 4);
        var radius = Math.Clamp((int)Math.Round((w / BoldShare - width) / 2), 0, w / 300);
        for (var dy = -radius; dy <= radius; dy++)
        {
            // A round brush, row by row, so corners stay soft.
            var reach = (int)Math.Sqrt(radius * radius - dy * dy);
            for (var y = Math.Max(0, -dy); y < Math.Min(h, h - dy); y++)
            {
                for (int x = 0, until = -1; x < w + reach; x++)
                {
                    until = x < w && ink[y * w + x] ? x + reach : until;
                    // This pixel is black when a line lies within reach on either side.
                    if (x >= reach && x - reach <= until)
                    {
                        page.Pixels[(y + dy) * w + x - reach] = 0;
                    }
                }
            }
        }
    }

    /// <summary>The page is this many times wider than its bold lines.</summary>
    private const double BoldShare = 150;

    /// <summary>The app's own checks of a traced page: every colour area has an outline, and nothing turned black. Free.</summary>
    public static List<PageCheck> Check(byte[] picture, GreyBitmap lines)
    {
        const int width = 512;
        var image = Shrink(ImageResult.FromMemory(picture, ColorComponents.RedGreenBlue), width);
        var (w, h, rgb) = image;
        var ink = new bool[w * h];
        for (var i = 0; i < ink.Length; i++)
        {
            ink[i] = Math.Max(rgb[i * 3], Math.Max(rgb[i * 3 + 1], rgb[i * 3 + 2])) < Dark;
        }

        var near = Spread(ink, w, h, 5);
        int borders = 0, lost = 0;
        for (var y = 3; y < h - 3; y++)
        {
            for (var x = 3; x < w - 3; x++)
            {
                if (Differs(rgb, y * w + x - 3, y * w + x + 3) || Differs(rgb, (y - 3) * w + x, (y + 3) * w + x))
                {
                    borders++;
                    lost += near[y * w + x] ? 0 : 1;
                }
            }
        }

        var lostShare = borders == 0 ? 0 : (double)lost / borders;
        var dense = DenseShare(lines);
        return
        [
            new() { Name = OutlinesCheck, Passed = borders > 0 && lostShare <= MaxLost, Detail = lostShare <= MaxLost ? "The shapes have black outlines" : $"{lostShare:P0} of the shapes' edges have no black outline, so they are missing on the page to colour" },
            new() { Name = PatchesCheck, Passed = dense <= MaxDense, Detail = dense <= MaxDense ? "The page to colour is open and clear" : $"{dense:P0} of the page to colour is dense black, such as hair strands or dark areas" },
        ];
    }

    /// <summary>True for a picture with real colour in it, not a black-and-white drawing.</summary>
    public static bool HasColour(byte[] picture)
    {
        var (w, h, rgb) = Shrink(ImageResult.FromMemory(picture, ColorComponents.RedGreenBlue), 200);
        var coloured = 0;
        for (var i = 0; i < w * h; i++)
        {
            var (r, g, b) = (rgb[i * 3], rgb[i * 3 + 1], rgb[i * 3 + 2]);
            coloured += Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)) > 40 ? 1 : 0;
        }

        return coloured > w * h / 20;
    }

    /// <summary>Both pages next to each other as one small picture, for the AI's check.</summary>
    public static byte[] SideBySide(byte[] picture, GreyBitmap lines, int width = 600)
    {
        const int gap = 24;
        var (w, h, rgb) = Shrink(ImageResult.FromMemory(picture, ColorComponents.RedGreenBlue), width);
        var right = lines.Resize(w, h);
        var both = new byte[(2 * w + gap) * h * 3];
        Array.Fill(both, (byte)255);
        for (var y = 0; y < h; y++)
        {
            Buffer.BlockCopy(rgb, y * w * 3, both, y * (2 * w + gap) * 3, w * 3);
            for (var x = 0; x < w; x++)
            {
                var at = (y * (2 * w + gap) + w + gap + x) * 3;
                both[at] = both[at + 1] = both[at + 2] = right[x, y];
            }
        }

        return PngWriter.WriteRgb(2 * w + gap, h, both, 100);
    }

    /// <summary>The picture made smaller by averaging, as RGB bytes. A smaller picture stays as it is.</summary>
    internal static (int Width, int Height, byte[] Rgb) Shrink(ImageResult image, int width)
    {
        if (image.Width <= width)
        {
            return (image.Width, image.Height, image.Data);
        }

        var height = Math.Max(1, (int)Math.Round((double)image.Height * width / image.Width));
        var rgb = new byte[width * height * 3];
        for (var y = 0; y < height; y++)
        {
            var (y0, y1) = (y * image.Height / height, Math.Max(y * image.Height / height + 1, (y + 1) * image.Height / height));
            for (var x = 0; x < width; x++)
            {
                var (x0, x1) = (x * image.Width / width, Math.Max(x * image.Width / width + 1, (x + 1) * image.Width / width));
                for (var c = 0; c < 3; c++)
                {
                    var sum = 0;
                    for (var yy = y0; yy < y1; yy++)
                    {
                        for (var xx = x0; xx < x1; xx++)
                        {
                            sum += image.Data[(yy * image.Width + xx) * 3 + c];
                        }
                    }

                    rgb[(y * width + x) * 3 + c] = (byte)(sum / ((y1 - y0) * (x1 - x0)));
                }
            }
        }

        return (width, height, rgb);
    }

    private static GreyBitmap Brightness(ImageResult image)
    {
        var grey = new GreyBitmap(image.Width, image.Height);
        for (var i = 0; i < grey.Pixels.Length; i++)
        {
            grey.Pixels[i] = Math.Max(image.Data[i * 3], Math.Max(image.Data[i * 3 + 1], image.Data[i * 3 + 2]));
        }

        return grey;
    }

    internal static bool Differs(byte[] rgb, int a, int b) =>
        Math.Max(Math.Abs(rgb[a * 3] - rgb[b * 3]), Math.Max(Math.Abs(rgb[a * 3 + 1] - rgb[b * 3 + 1]), Math.Abs(rgb[a * 3 + 2] - rgb[b * 3 + 2]))) > 70;

    /// <summary>Share of the page where more than 55% of the surroundings are black.</summary>
    private static double DenseShare(GreyBitmap lines)
    {
        const int w = 256;
        var h = Math.Max(1, lines.Height * w / lines.Width);
        var small = lines.Resize(w, h);
        const int r = 5;
        var dense = 0;
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                int sum = 0, count = 0;
                for (var yy = Math.Max(0, y - r); yy <= Math.Min(h - 1, y + r); yy++)
                {
                    for (var xx = Math.Max(0, x - r); xx <= Math.Min(w - 1, x + r); xx++)
                    {
                        sum += 255 - small[xx, yy];
                        count++;
                    }
                }

                dense += sum > 0.55 * 255 * count ? 1 : 0;
            }
        }

        return (double)dense / (w * h);
    }

    /// <summary>Turns black areas wider than <paramref name="widest"/> into outlines, so they can be coloured too.</summary>
    private static void HollowOut(GreyBitmap page, int widest, int rim)
    {
        var (w, h) = (page.Width, page.Height);
        var ink = Array.ConvertAll(page.Pixels, p => p == 0);
        var radius = widest / 2;
        var core = Shrunk(ink, w, h, radius);
        var blobs = Spread(core, w, h, radius + 2);
        for (var i = 0; i < blobs.Length; i++)
        {
            blobs[i] &= ink[i];
        }

        var inside = Shrunk(blobs, w, h, rim);
        for (var i = 0; i < inside.Length; i++)
        {
            if (inside[i])
            {
                page.Pixels[i] = 255;
            }
        }
    }

    private static bool[] Shrunk(bool[] on, int w, int h, int radius) =>
        Array.ConvertAll(Spread(Array.ConvertAll(on, v => !v), w, h, radius), v => !v);

    /// <summary>Every pixel within <paramref name="radius"/> (a square) of one that is on.</summary>
    private static bool[] Spread(bool[] on, int w, int h, int radius)
    {
        var across = new bool[on.Length];
        for (var y = 0; y < h; y++)
        {
            Run(on, across, y * w, 1, w, radius);
        }

        var both = new bool[on.Length];
        for (var x = 0; x < w; x++)
        {
            Run(across, both, x, w, h, radius);
        }

        return both;

        static void Run(bool[] from, bool[] to, int start, int step, int length, int radius)
        {
            var last = int.MinValue / 2;
            for (var i = 0; i < length; i++)
            {
                last = from[start + i * step] ? i : last;
                to[start + i * step] = i - last <= radius;
            }

            var next = int.MaxValue / 2;
            for (var i = length - 1; i >= 0; i--)
            {
                next = from[start + i * step] ? i : next;
                to[start + i * step] |= next - i <= radius;
            }
        }
    }
}
