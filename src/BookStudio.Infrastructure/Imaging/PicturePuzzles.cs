using BookStudio.Core.Activities;

namespace BookStudio.Infrastructure.Imaging;

/// <summary>A dot of a dot-to-dot, in the picture's pixels.</summary>
public sealed record Dot(float X, float Y);

/// <summary>A dot-to-dot made from a drawing: the numbered dots along its outline, and the drawing's inside lines
/// (kept so the finished picture is easy to recognise).</summary>
public sealed record DotToDotPuzzle(IReadOnlyList<Dot> Dots, GreyBitmap Details, bool Works, string Proof);

/// <summary>One change in a spot-the-difference, as a circle in the picture's pixels.</summary>
public sealed record Change(float X, float Y, float Radius);

/// <summary>A spot-the-difference made from a drawing: the changed copy and where the changes are.</summary>
public sealed record DifferencesPuzzle(GreyBitmap Changed, IReadOnlyList<Change> Changes, bool Works, string Proof);

/// <summary>A number placed in one closed area of a colour-by-number page.</summary>
public sealed record AreaNumber(float X, float Y, int Number, float Size);

public sealed record ColourByNumberPuzzle(IReadOnlyList<AreaNumber> Numbers, bool Works, string Proof);

/// <summary>A "draw the other half" page: the drawing with its right half taken away, and where the middle is.</summary>
public sealed record OtherHalfPuzzle(GreyBitmap Half, float MiddleX, (int X, int Y, int W, int H) Box, bool Works, string Proof);

/// <summary>The app's picture puzzles, each made from one cleaned AI line drawing (black lines on white) with no
/// AI call: dot-to-dot, spot the difference, colour by number and draw the other half. Each says whether it works.</summary>
public static class PicturePuzzles
{
    // ---- Dot-to-dot ----

    /// <summary>Numbered dots evenly along the outline of the drawing's main shape, starting at its top and going
    /// clockwise. The dots must not make lines that cross.</summary>
    public static DotToDotPuzzle DotToDot(GreyBitmap picture, int dots)
    {
        var outside = Outside(picture);
        var mask = new bool[picture.Width * picture.Height];
        for (var i = 0; i < mask.Length; i++)
        {
            mask[i] = !outside[i];
        }

        KeepLargest(mask, picture.Width, picture.Height);
        var outline = TraceOutline(mask, picture.Width, picture.Height);
        if (outline.Count < dots * 3)
        {
            return new DotToDotPuzzle([], picture, false, "The drawing has no clear outline to put dots on.");
        }

        // Start at the top-most point, then resample by length along the outline.
        var start = outline.Select((p, i) => (p, i)).MinBy(x => (x.p.Y, x.p.X)).i;
        var ordered = outline.Skip(start).Concat(outline.Take(start)).ToList();
        if (Area(ordered) < 0)
        {
            // Make it clockwise on screen (y grows downwards).
            ordered.Reverse();
            ordered.Insert(0, ordered[^1]);
            ordered.RemoveAt(ordered.Count - 1);
        }

        var lengths = new double[ordered.Count + 1];
        for (var i = 1; i <= ordered.Count; i++)
        {
            var (a, b) = (ordered[i - 1], ordered[i % ordered.Count]);
            lengths[i] = lengths[i - 1] + Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        }

        var total = lengths[^1];
        var points = new List<Dot>();
        var j = 0;
        for (var k = 0; k < dots; k++)
        {
            var target = total * k / dots;
            while (j < ordered.Count - 1 && lengths[j + 1] < target)
            {
                j++;
            }

            points.Add(new Dot(ordered[j].X, ordered[j].Y));
        }

        // The inside lines: ink well away from the outside.
        var near = Grow(outside, picture.Width, picture.Height, Math.Max(6, picture.Width / 70));
        var details = new GreyBitmap(picture.Width, picture.Height);
        for (var i = 0; i < near.Length; i++)
        {
            if (!near[i] && picture.Pixels[i] < 128)
            {
                details.Pixels[i] = 0;
            }
        }

        var crossing = Crosses(points);
        var tooClose = MinGap(points) < picture.Width / 60f;
        var works = !crossing && !tooClose;
        return new DotToDotPuzzle(points, details, works,
            works ? $"{points.Count} dots along the outline; the lines between them never cross."
            : crossing ? "Some lines between the dots would cross: the outline is too thin in places."
            : "Some dots are too close together to read.");
    }

    // ---- Spot the difference ----

    /// <summary>A copy of the drawing with <paramref name="count"/> small changes: a small separate part taken away
    /// (an eye, a flower, a star), or a small closed shape filled in black. Changes are spread out.</summary>
    public static DifferencesPuzzle Differences(GreyBitmap picture, int count, int seed)
    {
        var (w, h) = (picture.Width, picture.Height);
        var random = new Random(seed);
        var minSide = w * 0.015;
        var maxSide = w * 0.14;
        var candidates = new List<(int[] Pixels, (int X, int Y, int W, int H) Box, bool Erase)>();

        // Small separate ink parts (8-connected) that can be taken away.
        foreach (var part in Components(picture, ink: true))
        {
            var b = part.Box;
            if (b.W >= minSide && b.H >= minSide && b.W <= maxSide && b.H <= maxSide)
            {
                candidates.Add((part.Pixels, b, true));
            }
        }

        // Small closed white shapes that can be filled in.
        var outside = Outside(picture);
        foreach (var part in Components(picture, ink: false))
        {
            var b = part.Box;
            if (!outside[part.Pixels[0]] && b.W >= minSide * 1.5 && b.H >= minSide * 1.5 && b.W <= maxSide * 0.8 && b.H <= maxSide * 0.8)
            {
                candidates.Add((part.Pixels, b, false));
            }
        }

        var changed = new GreyBitmap(w, h);
        Array.Copy(picture.Pixels, changed.Pixels, picture.Pixels.Length);
        var chosen = new List<Change>();
        var minDistance = w * 0.12f;
        foreach (var c in candidates.OrderBy(_ => random.Next()))
        {
            if (chosen.Count >= count)
            {
                break;
            }

            var cx = c.Box.X + c.Box.W / 2f;
            var cy = c.Box.Y + c.Box.H / 2f;
            if (chosen.Any(o => Math.Sqrt((o.X - cx) * (o.X - cx) + (o.Y - cy) * (o.Y - cy)) < minDistance))
            {
                continue;
            }

            foreach (var i in c.Pixels)
            {
                changed.Pixels[i] = c.Erase ? (byte)255 : (byte)0;
            }

            chosen.Add(new Change(cx, cy, Math.Max(c.Box.W, c.Box.H) * 0.75f + w * 0.015f));
        }

        var works = chosen.Count == count;
        return new DifferencesPuzzle(changed, chosen, works,
            works ? $"{count} changes, spread out, each one a whole small part."
            : $"Only {chosen.Count} of {count} small parts could be changed: the drawing needs more small separate details.");
    }

    // ---- Colour by number ----

    /// <summary>A number in each closed area big enough to hold one, from 1 to <paramref name="colours"/>. Areas side
    /// by side get different numbers where possible.</summary>
    public static ColourByNumberPuzzle ColourByNumber(GreyBitmap picture, int colours, int seed)
    {
        var (w, h) = (picture.Width, picture.Height);
        var outside = Outside(picture);
        var random = new Random(seed);
        var minRadius = w / 70f;
        var areas = new List<(float X, float Y, float R, int[] Pixels)>();
        foreach (var part in Components(picture, ink: false))
        {
            if (outside[part.Pixels[0]] || part.Pixels.Length < minRadius * minRadius * 4)
            {
                continue;
            }

            var (x, y, r) = Inside(part.Pixels, part.Box, w);
            if (r >= minRadius)
            {
                areas.Add((x, y, r, part.Pixels));
            }
        }

        // Neighbours: areas whose boxes nearly touch. Greedy colouring with a random start keeps them different.
        var numbers = new int[areas.Count];
        foreach (var i in Enumerable.Range(0, areas.Count).OrderBy(_ => random.Next()))
        {
            var near = Enumerable.Range(0, areas.Count)
                .Where(k => k != i && numbers[k] != 0 && Math.Abs(areas[k].X - areas[i].X) < (areas[k].R + areas[i].R) * 2.2f && Math.Abs(areas[k].Y - areas[i].Y) < (areas[k].R + areas[i].R) * 2.2f)
                .Select(k => numbers[k]).ToHashSet();
            var options = Enumerable.Range(1, colours).Where(n => !near.Contains(n)).ToList();
            numbers[i] = options.Count > 0 ? options[random.Next(options.Count)] : random.Next(1, colours + 1);
        }

        var result = areas.Select((a, i) => new AreaNumber(a.X, a.Y, numbers[i], Math.Min(a.R * 1.2f, w / 22f))).ToList();
        var works = result.Count >= Math.Min(4, colours);
        return new ColourByNumberPuzzle(result, works,
            works ? $"{result.Count} areas numbered with {colours} colours." : "The drawing has too few closed areas big enough for a number.");
    }

    // ---- Draw the other half ----

    /// <summary>The drawing with its right half cleared from the middle of its ink. Works when the drawing is
    /// close to mirror-symmetric, so the child can copy the left half.</summary>
    public static OtherHalfPuzzle OtherHalf(GreyBitmap picture)
    {
        if (picture.InkBounds() is not { } box)
        {
            return new OtherHalfPuzzle(picture, picture.Width / 2f, (0, 0, picture.Width, picture.Height), false, "The drawing is empty.");
        }

        var middle = box.X + box.W / 2;
        var half = new GreyBitmap(picture.Width, picture.Height);
        for (var y = 0; y < picture.Height; y++)
        {
            for (var x = 0; x < Math.Min(middle, picture.Width); x++)
            {
                half[x, y] = picture[x, y];
            }
        }

        var score = Symmetry(picture, middle, box);
        var works = score >= 0.45 && box.W >= picture.Width * 0.3;
        return new OtherHalfPuzzle(half, middle, box, works,
            works ? $"The two halves match ({score:P0})." : $"The drawing isn't the same on both sides ({score:P0} alike).");
    }

    /// <summary>How alike the left half and the mirrored right half are (0..1), allowing lines to be a little off.</summary>
    internal static double Symmetry(GreyBitmap picture, int middle, (int X, int Y, int W, int H) box)
    {
        var tolerance = Math.Max(2, picture.Width / 120);
        var grown = Grow(picture.Pixels.Select(p => p < 128).ToArray(), picture.Width, picture.Height, tolerance);
        int ink = 0, matched = 0;
        for (var y = box.Y; y < box.Y + box.H; y += 2)
        {
            for (var x = box.X; x < middle; x += 2)
            {
                if (picture[x, y] >= 128)
                {
                    continue;
                }

                ink++;
                var mx = 2 * middle - x;
                if (mx >= 0 && mx < picture.Width && grown[y * picture.Width + mx])
                {
                    matched++;
                }
            }
        }

        return ink == 0 ? 0 : (double)matched / ink;
    }

    // ---- Helpers ----

    /// <summary>The white pixels joined to the picture's edge (4-connected): the background outside every shape.</summary>
    internal static bool[] Outside(GreyBitmap picture)
    {
        var (w, h) = (picture.Width, picture.Height);
        var outside = new bool[w * h];
        var stack = new Stack<int>();
        void Push(int i)
        {
            if (!outside[i] && picture.Pixels[i] >= 128)
            {
                outside[i] = true;
                stack.Push(i);
            }
        }

        for (var x = 0; x < w; x++)
        {
            Push(x);
            Push((h - 1) * w + x);
        }

        for (var y = 0; y < h; y++)
        {
            Push(y * w);
            Push(y * w + w - 1);
        }

        while (stack.Count > 0)
        {
            var i = stack.Pop();
            var (x, y) = (i % w, i / w);
            if (x > 0) Push(i - 1);
            if (x < w - 1) Push(i + 1);
            if (y > 0) Push(i - w);
            if (y < h - 1) Push(i + w);
        }

        return outside;
    }

    /// <summary>Connected parts of ink (8-connected) or of white (4-connected), with their pixels and box.</summary>
    internal static List<(int[] Pixels, (int X, int Y, int W, int H) Box)> Components(GreyBitmap picture, bool ink)
    {
        var (w, h) = (picture.Width, picture.Height);
        var seen = new bool[w * h];
        var parts = new List<(int[], (int, int, int, int))>();
        var stack = new Stack<int>();
        var pixels = new List<int>();
        for (var start = 0; start < seen.Length; start++)
        {
            if (seen[start] || (picture.Pixels[start] < 128) != ink)
            {
                continue;
            }

            pixels.Clear();
            seen[start] = true;
            stack.Push(start);
            int minX = w, minY = h, maxX = 0, maxY = 0;
            while (stack.Count > 0)
            {
                var i = stack.Pop();
                pixels.Add(i);
                var (x, y) = (i % w, i / w);
                minX = Math.Min(minX, x);
                maxX = Math.Max(maxX, x);
                minY = Math.Min(minY, y);
                maxY = Math.Max(maxY, y);
                for (var dy = -1; dy <= 1; dy++)
                {
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        if ((dx == 0 && dy == 0) || (!ink && dx != 0 && dy != 0))
                        {
                            continue;
                        }

                        var (nx, ny) = (x + dx, y + dy);
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h)
                        {
                            continue;
                        }

                        var n = ny * w + nx;
                        if (!seen[n] && (picture.Pixels[n] < 128) == ink)
                        {
                            seen[n] = true;
                            stack.Push(n);
                        }
                    }
                }
            }

            parts.Add((pixels.ToArray(), (minX, minY, maxX - minX + 1, maxY - minY + 1)));
        }

        return parts;
    }

    /// <summary>The point deepest inside an area (furthest from its edge) and how far that is, by a quick chamfer
    /// distance over the area's box.</summary>
    private static (float X, float Y, float R) Inside(int[] pixels, (int X, int Y, int W, int H) box, int width)
    {
        var (bw, bh) = (box.W + 2, box.H + 2);
        var d = new float[bw * bh];
        Array.Fill(d, 0f);
        foreach (var i in pixels)
        {
            var (x, y) = (i % width - box.X + 1, i / width - box.Y + 1);
            d[y * bw + x] = float.MaxValue;
        }

        const float straight = 1f, diagonal = 1.414f;
        for (var y = 1; y < bh - 1; y++)
        {
            for (var x = 1; x < bw - 1; x++)
            {
                var i = y * bw + x;
                if (d[i] == 0)
                {
                    continue;
                }

                d[i] = Math.Min(d[i], Math.Min(Math.Min(d[i - 1] + straight, d[i - bw] + straight), Math.Min(d[i - bw - 1] + diagonal, d[i - bw + 1] + diagonal)));
            }
        }

        var best = (X: 0f, Y: 0f, R: 0f);
        for (var y = bh - 2; y >= 1; y--)
        {
            for (var x = bw - 2; x >= 1; x--)
            {
                var i = y * bw + x;
                if (d[i] == 0)
                {
                    continue;
                }

                d[i] = Math.Min(d[i], Math.Min(Math.Min(d[i + 1] + straight, d[i + bw] + straight), Math.Min(d[i + bw + 1] + diagonal, d[i + bw - 1] + diagonal)));
                if (d[i] > best.R)
                {
                    best = (x - 1 + box.X, y - 1 + box.Y, d[i]);
                }
            }
        }

        return best;
    }

    /// <summary>Keeps only the largest 8-connected part of a mask.</summary>
    private static void KeepLargest(bool[] mask, int w, int h)
    {
        var label = new int[mask.Length];
        var sizes = new List<int> { 0 };
        var stack = new Stack<int>();
        for (var start = 0; start < mask.Length; start++)
        {
            if (!mask[start] || label[start] != 0)
            {
                continue;
            }

            var id = sizes.Count;
            var size = 0;
            label[start] = id;
            stack.Push(start);
            while (stack.Count > 0)
            {
                var i = stack.Pop();
                size++;
                var (x, y) = (i % w, i / w);
                for (var dy = -1; dy <= 1; dy++)
                {
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        var (nx, ny) = (x + dx, y + dy);
                        if (nx >= 0 && ny >= 0 && nx < w && ny < h && mask[ny * w + nx] && label[ny * w + nx] == 0)
                        {
                            label[ny * w + nx] = id;
                            stack.Push(ny * w + nx);
                        }
                    }
                }
            }

            sizes.Add(size);
        }

        if (sizes.Count <= 1)
        {
            return;
        }

        var largest = sizes.IndexOf(sizes.Max());
        for (var i = 0; i < mask.Length; i++)
        {
            mask[i] = label[i] == largest;
        }
    }

    /// <summary>The outer edge of a mask, in order (Moore neighbour tracing).</summary>
    private static List<(int X, int Y)> TraceOutline(bool[] mask, int w, int h)
    {
        bool At(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && mask[y * w + x];
        var startIndex = Array.IndexOf(mask, true);
        if (startIndex < 0)
        {
            return [];
        }

        (int X, int Y) start = (startIndex % w, startIndex / w);
        (int X, int Y)[] around = [(-1, 0), (-1, -1), (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1)];
        var outline = new List<(int X, int Y)> { start };
        var current = start;
        var from = 0; // we came from the left (outside), since start is the first pixel in reading order
        for (var steps = 0; steps < w * h; steps++)
        {
            var found = false;
            for (var k = 0; k < 8; k++)
            {
                var dir = (from + k) % 8;
                var (nx, ny) = (current.X + around[dir].X, current.Y + around[dir].Y);
                if (At(nx, ny))
                {
                    // Look next from the neighbour before this one, seen from the new pixel.
                    from = (dir + 6) % 8;
                    current = (nx, ny);
                    found = true;
                    break;
                }
            }

            if (!found || current == start)
            {
                break;
            }

            outline.Add(current);
        }

        return outline;
    }

    private static double Area(List<(int X, int Y)> points)
    {
        double sum = 0;
        for (var i = 0; i < points.Count; i++)
        {
            var (a, b) = (points[i], points[(i + 1) % points.Count]);
            sum += (double)a.X * b.Y - (double)b.X * a.Y;
        }

        return sum / 2;
    }

    /// <summary>True when any two lines between consecutive dots (closing the loop) cross.</summary>
    internal static bool Crosses(IReadOnlyList<Dot> dots)
    {
        var n = dots.Count;
        for (var i = 0; i < n; i++)
        {
            var (a, b) = (dots[i], dots[(i + 1) % n]);
            for (var j = i + 2; j < n; j++)
            {
                if (i == 0 && j == n - 1)
                {
                    continue;
                }

                var (c, d) = (dots[j], dots[(j + 1) % n]);
                if (SegmentsCross(a, b, c, d))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool SegmentsCross(Dot a, Dot b, Dot c, Dot d)
    {
        static double Cross(Dot o, Dot p, Dot q) => (double)(p.X - o.X) * (q.Y - o.Y) - (double)(p.Y - o.Y) * (q.X - o.X);
        var d1 = Cross(c, d, a);
        var d2 = Cross(c, d, b);
        var d3 = Cross(a, b, c);
        var d4 = Cross(a, b, d);
        return ((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0));
    }

    private static float MinGap(IReadOnlyList<Dot> dots)
    {
        var min = float.MaxValue;
        for (var i = 0; i < dots.Count; i++)
        {
            for (var j = i + 1; j < dots.Count; j++)
            {
                var (dx, dy) = (dots[i].X - dots[j].X, dots[i].Y - dots[j].Y);
                min = Math.Min(min, MathF.Sqrt(dx * dx + dy * dy));
            }
        }

        return min;
    }

    /// <summary>A mask grown by <paramref name="radius"/> pixels (a square neighbourhood, done row then column).</summary>
    private static bool[] Grow(bool[] mask, int w, int h, int radius)
    {
        var rows = new bool[mask.Length];
        for (var y = 0; y < h; y++)
        {
            var last = int.MinValue / 2;
            for (var x = 0; x < w; x++)
            {
                if (mask[y * w + x]) last = x;
                rows[y * w + x] = x - last <= radius;
            }

            last = int.MaxValue / 2;
            for (var x = w - 1; x >= 0; x--)
            {
                if (mask[y * w + x]) last = x;
                rows[y * w + x] |= last - x <= radius;
            }
        }

        var result = new bool[mask.Length];
        for (var x = 0; x < w; x++)
        {
            var last = int.MinValue / 2;
            for (var y = 0; y < h; y++)
            {
                if (rows[y * w + x]) last = y;
                result[y * w + x] = y - last <= radius;
            }

            last = int.MaxValue / 2;
            for (var y = h - 1; y >= 0; y--)
            {
                if (rows[y * w + x]) last = y;
                result[y * w + x] |= last - y <= radius;
            }
        }

        return result;
    }
}

/// <summary>Cuts the book's sticker sheet (one AI picture of small things in a 4 × 3 grid) into single stickers, and
/// makes black shadows of them for matching pages.</summary>
public static class StickerSheet
{
    private const double Inset = 0.04;

    public static IReadOnlyList<GreyBitmap> Cut(GreyBitmap sheet)
    {
        var (columns, rows) = (ActivityRules.StickerColumns, ActivityRules.StickerRows);
        var cellW = sheet.Width / columns;
        var cellH = sheet.Height / rows;
        var stickers = new List<GreyBitmap>();
        for (var i = 0; i < columns * rows; i++)
        {
            var (col, row) = (i % columns, i / columns);
            var (ix, iy) = ((int)(cellW * Inset), (int)(cellH * Inset));
            var cell = sheet.Crop(col * cellW + ix, row * cellH + iy, cellW - 2 * ix, cellH - 2 * iy);
            stickers.Add(Trim(cell));
        }

        return stickers;
    }

    /// <summary>The sticker cut to its ink with a little white around, as a square.</summary>
    public static GreyBitmap Trim(GreyBitmap cell)
    {
        if (cell.InkBounds() is not { } b)
        {
            return cell;
        }

        var side = Math.Max(b.W, b.H);
        var pad = side / 12 + 2;
        var square = new GreyBitmap(side + 2 * pad, side + 2 * pad);
        square.Paste(cell.Crop(b.X, b.Y, b.W, b.H), pad + (side - b.W) / 2, pad + (side - b.H) / 2);
        return square;
    }

    /// <summary>A solid black shadow of a sticker: everything not outside its outline.</summary>
    public static GreyBitmap Shadow(GreyBitmap sticker)
    {
        var outside = PicturePuzzles.Outside(sticker);
        var shadow = new GreyBitmap(sticker.Width, sticker.Height);
        for (var i = 0; i < outside.Length; i++)
        {
            shadow.Pixels[i] = outside[i] ? (byte)255 : (byte)0;
        }

        return shadow;
    }
}
