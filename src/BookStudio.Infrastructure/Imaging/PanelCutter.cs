using BookStudio.Core.Comics;
using StbImageSharp;

namespace BookStudio.Infrastructure.Imaging;

/// <summary>Cuts a comic page picture into its panels along the white gutters the picture model was asked to leave
/// (the same idea as <see cref="StepSheet.Cut"/> for "how to draw" sheets, in colour). The layout says how many rows
/// and panels to expect; each gutter is looked for near where the layout puts it.</summary>
public static class PanelCutter
{
    /// <summary>A pixel counts as gutter when all three colours are at least this light.</summary>
    private const int Light = 222;

    /// <summary>The gutters are painted pure white; a sky or a wall seldom is.</summary>
    private const int White = 244;

    /// <summary>A line is a gutter when this share of its pixels is light.</summary>
    private const double GutterShare = 0.9;

    /// <summary>How far from the expected place a gutter is looked for, as a share of the page.</summary>
    private const double Window = 0.12;

    /// <param name="Doubled">The picture model had put two pictures, with a white band between them, where the layout has
    /// one panel. Only the bigger one is kept.</param>
    public sealed record Panel(byte[] Png, int Width, int Height, bool Doubled = false);

    public sealed record Cut(IReadOnlyList<Panel> Panels, bool Found);

    /// <summary>The panels in reading order. When a gutter can't be found the picture is cut where the layout puts
    /// it and <see cref="Cut.Found"/> is false (the page check fails and the page is redrawn or flagged).</summary>
    public static Cut Panels(byte[] png, ComicLayout layout, int dpi = 300)
    {
        var image = ImageResult.FromMemory(png, ColorComponents.RedGreenBlue);
        var (w, h, data) = (image.Width, image.Height, image.Data);
        var found = true;

        // Row edges: 0, the gutters between rows, h.
        var rowEdges = new List<(int Start, int End)>();
        var top = 0;
        var expected = 0.0;
        for (var row = 0; row < layout.Columns.Count; row++)
        {
            if (row == layout.Columns.Count - 1)
            {
                rowEdges.Add((top, h));
                break;
            }

            expected += layout.Heights[row];
            var gutter = FindGutter(y => Share(data, w, 0, w, y, y + 1), (int)Math.Round(expected * h), h);
            if (gutter is null)
            {
                found = false;
                var at = (int)Math.Round(expected * h);
                rowEdges.Add((top, at));
                top = at;
            }
            else
            {
                rowEdges.Add((top, gutter.Value.Start));
                top = gutter.Value.End;
            }
        }

        var panels = new List<Panel>();
        for (var row = 0; row < rowEdges.Count; row++)
        {
            var (y0, y1) = rowEdges[row];
            var columns = layout.Columns[row];
            var left = 0;
            for (var col = 0; col < columns; col++)
            {
                int right;
                int next;
                if (col == columns - 1)
                {
                    right = w;
                    next = w;
                }
                else
                {
                    var at = (int)Math.Round((col + 1) * w / (double)columns);
                    var gutter = FindGutter(x => Share(data, w, x, x + 1, y0, y1), at, w);
                    if (gutter is null)
                    {
                        found = false;
                        (right, next) = (at, at);
                    }
                    else
                    {
                        (right, next) = (gutter.Value.Start, gutter.Value.End);
                    }
                }

                var whole = Trim(data, w, left, y0, right, y1);
                var one = Bigger(data, w, whole);
                panels.Add(Crop(data, w, Trim(data, w, one.X0, one.Y0, one.X1, one.Y1), dpi) with { Doubled = one != whole });
                left = next;
            }
        }

        return new Cut(panels, found && panels.All(p => p.Width > w / 8 && p.Height > h / 12));
    }

    /// <summary>The bigger side of a plain white band that runs right across a panel, or the panel itself when it has no
    /// such band. The band is thin, pure white and has a sharp edge on both sides, which a pale sky does not.</summary>
    private static (int X0, int Y0, int X1, int Y1) Bigger(byte[] data, int w, (int X0, int Y0, int X1, int Y1) r)
    {
        if (Band(y => Share(data, w, r.X0, r.X1, y, y + 1, White), r.Y0, r.Y1) is { } across)
        {
            return across.Start - r.Y0 >= r.Y1 - across.End ? (r.X0, r.Y0, r.X1, across.Start) : (r.X0, across.End, r.X1, r.Y1);
        }

        if (Band(x => Share(data, w, x, x + 1, r.Y0, r.Y1, White), r.X0, r.X1) is { } down)
        {
            return down.Start - r.X0 >= r.X1 - down.End ? (r.X0, r.Y0, down.Start, r.Y1) : (down.End, r.Y0, r.X1, r.Y1);
        }

        return r;
    }

    private static (int Start, int End)? Band(Func<int, double> share, int from, int to)
    {
        var length = to - from;
        var start = -1;
        for (var i = from + length / 6; i < to - length / 6; i++)
        {
            var white = share(i) >= 0.985;
            if (white && start < 0)
            {
                start = i;
            }
            else if (!white && start >= 0)
            {
                // A few lines of blending are fine; a slow fade is a sky.
                if (i - start >= 4 && i - start <= length * 0.1 && share(start - 5) < 0.6 && share(i + 4) < 0.6)
                {
                    return (start, i);
                }

                start = -1;
            }
        }

        return null;
    }

    /// <summary>The light band (at least 3 lines thick) nearest to <paramref name="expected"/>, within the window.</summary>
    private static (int Start, int End)? FindGutter(Func<int, double> share, int expected, int length)
    {
        var window = (int)(length * Window);
        var from = Math.Max(1, expected - window);
        var to = Math.Min(length - 1, expected + window);
        (int Start, int End)? best = null;
        var start = -1;
        for (var i = from; i <= to; i++)
        {
            var light = i < to && share(i) >= GutterShare;
            if (light && start < 0)
            {
                start = i;
            }
            else if (!light && start >= 0)
            {
                if (i - start >= 3)
                {
                    var middle = (start + i) / 2;
                    if (best is null || Math.Abs(middle - expected) < Math.Abs((best.Value.Start + best.Value.End) / 2 - expected))
                    {
                        best = (start, i);
                    }
                }

                start = -1;
            }
        }

        return best;
    }

    /// <summary>The share of light pixels in a rectangle.</summary>
    private static double Share(byte[] data, int w, int x0, int x1, int y0, int y1, int level = Light)
    {
        var light = 0;
        var all = 0;
        var step = Math.Max(1, Math.Max(x1 - x0, y1 - y0) / 400);
        for (var y = y0; y < y1; y += x1 - x0 == 1 ? step : 1)
        {
            for (var x = x0; x < x1; x += x1 - x0 == 1 ? 1 : step)
            {
                var i = (y * w + x) * 3;
                all++;
                if (data[i] >= level && data[i + 1] >= level && data[i + 2] >= level)
                {
                    light++;
                }
            }
        }

        return all == 0 ? 0 : light / (double)all;
    }

    /// <summary>Trims the white page edge around a panel (the picture's outer margin).</summary>
    private static (int X0, int Y0, int X1, int Y1) Trim(byte[] data, int w, int x0, int y0, int x1, int y1)
    {
        var limitX = (x1 - x0) / 6;
        var limitY = (y1 - y0) / 6;
        for (var n = 0; n < limitY && y1 - y0 > 8 && Share(data, w, x0, x1, y0, y0 + 1) >= 0.97; n++)
        {
            y0++;
        }

        for (var n = 0; n < limitY && y1 - y0 > 8 && Share(data, w, x0, x1, y1 - 1, y1) >= 0.97; n++)
        {
            y1--;
        }

        for (var n = 0; n < limitX && x1 - x0 > 8 && Share(data, w, x0, x0 + 1, y0, y1) >= 0.97; n++)
        {
            x0++;
        }

        for (var n = 0; n < limitX && x1 - x0 > 8 && Share(data, w, x1 - 1, x1, y0, y1) >= 0.97; n++)
        {
            x1--;
        }

        return (x0, y0, x1, y1);
    }

    private static Panel Crop(byte[] data, int w, (int X0, int Y0, int X1, int Y1) r, int dpi)
    {
        var (cw, ch) = (Math.Max(1, r.X1 - r.X0), Math.Max(1, r.Y1 - r.Y0));
        var output = new byte[cw * ch * 3];
        for (var y = 0; y < ch; y++)
        {
            Buffer.BlockCopy(data, ((r.Y0 + y) * w + r.X0) * 3, output, y * cw * 3, cw * 3);
        }

        return new Panel(PngWriter.WriteRgb(cw, ch, output, dpi), cw, ch);
    }
}
