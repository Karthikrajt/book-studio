using BookStudio.Infrastructure.Imaging;

namespace BookStudio.Infrastructure.Kids;

/// <summary>A page to colour for a screen: its lines, and a map that says which area each dot belongs to. With the map a phone
/// fills an area at once, and colour can't leak through a small gap in a line.</summary>
/// <param name="Map">One number for each dot, counted from 1. The dots under the lines belong to the area next to them, so no
/// white edge is left between a filled area and its line.</param>
public sealed record AreaMap(GreyBitmap Lines, ushort[] Map, int Areas, double Largest)
{
    public const int Width = 1400, Height = 1900;

    /// <summary>An area with fewer dots than this belongs to its neighbour: no finger could touch it.</summary>
    public const int Smallest = 40;

    /// <summary>The lines grow by this much on each side while areas are looked for, which closes gaps of up to twice as much.</summary>
    private const int Gap = 2;
    private const byte Ink = 160;

    public static AreaMap Of(byte[] drawing)
    {
        var source = GreyBitmap.FromImageBytes(drawing);
        var scale = Math.Min(1, Math.Min(Width / (double)source.Width, Height / (double)source.Height));
        var lines = scale < 1 ? source.Resize((int)Math.Round(source.Width * scale), (int)Math.Round(source.Height * scale)) : source;
        return Of(lines);
    }

    public static AreaMap Of(GreyBitmap lines)
    {
        var (w, h) = (lines.Width, lines.Height);
        var open = Open(lines);
        var map = new ushort[w * h];
        var queue = new int[w * h];
        var areas = 0;
        for (var start = 0; start < map.Length; start++)
        {
            if (!open[start] || map[start] != 0 || areas == ushort.MaxValue - 1)
            {
                continue;
            }

            var number = (ushort)(areas + 1);
            var (head, tail) = (0, 0);
            queue[tail++] = start;
            map[start] = number;
            while (head < tail)
            {
                var at = queue[head++];
                foreach (var next in Beside(at, w, h))
                {
                    if (open[next] && map[next] == 0)
                    {
                        map[next] = number;
                        queue[tail++] = next;
                    }
                }
            }

            if (tail < Smallest)
            {
                // Not an area of its own. Its dots are given to a neighbour below.
                for (var i = 0; i < tail; i++)
                {
                    map[queue[i]] = 0;
                    open[queue[i]] = false;
                }

                continue;
            }

            areas++;
        }

        if (areas == 0)
        {
            Array.Fill(map, (ushort)1);
            areas = 1;
        }

        // First back over the paper that was taken away to close gaps, then over the lines and what is too small.
        Grow(map, queue, w, h, at => lines.Pixels[at] >= Ink);
        Grow(map, queue, w, h, _ => true);
        var sizes = new int[areas + 1];
        foreach (var number in map)
        {
            sizes[number]++;
        }

        return new AreaMap(lines, map, areas, sizes.Max() / (double)map.Length);
    }

    public byte[] LinesPng() => Lines.ToPng(150);

    /// <summary>The map as a picture: an area's number is its red times 256 and its green.</summary>
    public byte[] MapPng()
    {
        var rgb = new byte[Map.Length * 3];
        for (var i = 0; i < Map.Length; i++)
        {
            (rgb[i * 3], rgb[i * 3 + 1]) = ((byte)(Map[i] >> 8), (byte)Map[i]);
        }

        return PngWriter.WriteRgb(Lines.Width, Lines.Height, rgb, 150);
    }

    /// <summary>The dots that are paper, and not near a line.</summary>
    private static bool[] Open(GreyBitmap lines)
    {
        var (w, h) = (lines.Width, lines.Height);
        var open = new bool[w * h];
        Array.Fill(open, true);
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                if (lines.Pixels[y * w + x] >= Ink)
                {
                    continue;
                }

                for (var ny = Math.Max(0, y - Gap); ny <= Math.Min(h - 1, y + Gap); ny++)
                {
                    Array.Fill(open, false, ny * w + Math.Max(0, x - Gap), Math.Min(w - 1, x + Gap) - Math.Max(0, x - Gap) + 1);
                }
            }
        }

        return open;
    }

    private static void Grow(ushort[] map, int[] queue, int w, int h, Func<int, bool> may)
    {
        var tail = 0;
        for (var i = 0; i < map.Length; i++)
        {
            if (map[i] != 0)
            {
                foreach (var next in Beside(i, w, h))
                {
                    if (map[next] == 0)
                    {
                        queue[tail++] = i;
                        break;
                    }
                }
            }
        }

        for (var head = 0; head < tail; head++)
        {
            foreach (var next in Beside(queue[head], w, h))
            {
                if (map[next] == 0 && may(next))
                {
                    map[next] = map[queue[head]];
                    queue[tail++] = next;
                }
            }
        }
    }

    private static Neighbours Beside(int at, int w, int h) => new(at, w, h);

    /// <summary>The dots left, right, above and below. A struct, because it runs millions of times for a page.</summary>
    private struct Neighbours(int at, int w, int h)
    {
        private int _side = -1;
        public readonly Neighbours GetEnumerator() => this;
        public int Current { get; private set; }

        public bool MoveNext()
        {
            while (++_side < 4)
            {
                var ok = _side switch { 0 => at % w > 0, 1 => at % w < w - 1, 2 => at >= w, _ => at < w * (h - 1) };
                if (ok)
                {
                    Current = at + _side switch { 0 => -1, 1 => 1, 2 => -w, _ => w };
                    return true;
                }
            }

            return false;
        }
    }
}
