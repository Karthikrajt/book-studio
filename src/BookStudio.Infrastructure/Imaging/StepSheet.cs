using BookStudio.Core.Books;

namespace BookStudio.Infrastructure.Imaging;

/// <summary>Cuts a "how to draw" step sheet (one drawing with its steps in a grid of panels, see
/// <see cref="HowToDraw"/>) into one picture per step. Every step is cut with the same box, so the shapes keep
/// their size and place from one step to the next, as the child will draw them.</summary>
public static class StepSheet
{
    /// <summary>The share of each panel's edge left out, so a neighbour's lines never show in a step.</summary>
    private const double Inset = 0.03;

    /// <summary>The steps of a sheet, in reading order (left to right, top to bottom).</summary>
    public static IReadOnlyList<GreyBitmap> Cut(GreyBitmap sheet, int steps)
    {
        var (columns, rows) = HowToDraw.Grid(steps);
        var cellW = sheet.Width / columns;
        var cellH = sheet.Height / rows;
        var insetX = (int)(cellW * Inset);
        var insetY = (int)(cellH * Inset);
        var innerW = cellW - 2 * insetX;
        var innerH = cellH - 2 * insetY;

        var cells = new List<GreyBitmap>();
        for (var i = 0; i < steps; i++)
        {
            var (col, row) = (i % columns, i / columns);
            cells.Add(sheet.Crop(col * cellW + insetX, row * cellH + insetY, innerW, innerH));
        }

        // One box for every step: the ink of all the steps together, with a little white around it.
        var boxes = cells.Select(c => c.InkBounds()).OfType<(int X, int Y, int W, int H)>().ToList();
        if (boxes.Count == 0)
        {
            return cells;
        }

        var left = boxes.Min(b => b.X);
        var top = boxes.Min(b => b.Y);
        var right = boxes.Max(b => b.X + b.W);
        var bottom = boxes.Max(b => b.Y + b.H);
        var pad = (int)(Math.Max(right - left, bottom - top) * 0.06) + 2;
        left = Math.Max(0, left - pad);
        top = Math.Max(0, top - pad);
        right = Math.Min(innerW, right + pad);
        bottom = Math.Min(innerH, bottom + pad);
        return cells.Select(c => c.Crop(left, top, right - left, bottom - top)).ToList();
    }

    /// <summary>A dotted, light-grey copy of a drawing for young children to trace over.</summary>
    public static GreyBitmap Trace(GreyBitmap drawing, byte grey = 165)
    {
        var dash = Math.Max(3, Math.Max(drawing.Width, drawing.Height) / 120);
        var result = new GreyBitmap(drawing.Width, drawing.Height);
        for (var y = 0; y < drawing.Height; y++)
        {
            for (var x = 0; x < drawing.Width; x++)
            {
                if (drawing[x, y] < 128 && ((x / dash) + (y / dash)) % 2 == 0)
                {
                    result[x, y] = grey;
                }
            }
        }

        return result;
    }
}
