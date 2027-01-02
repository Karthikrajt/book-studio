using BookStudio.Core.Comics;
using StbImageSharp;

namespace BookStudio.Infrastructure.Imaging;

/// <summary>Finds the open parts of a comic panel (sky, wall, sand) by colour, so that bubbles can keep off the faces:
/// light, smooth spots are open, leaves and water are half open, skin counts most, everything else counts as people and things.</summary>
public static class BusyAreas
{
    private const int Columns = 48;

    /// <summary>The map of a panel picture, or null when it is too small to tell.</summary>
    public static BusyMap? Of(byte[] png)
    {
        var image = ImageResult.FromMemory(png, ColorComponents.RedGreenBlue);
        var (w, h, data) = (image.Width, image.Height, image.Data);
        if (w < Columns * 4 || h < 40)
        {
            return null;
        }

        var rows = Math.Max(8, (int)Math.Round(Columns * h / (double)w));
        var cells = new double[Columns * rows];
        for (var row = 0; row < rows; row++)
        {
            for (var col = 0; col < Columns; col++)
            {
                cells[row * Columns + col] = Cell(data, w, col * w / Columns, row * h / rows, (col + 1) * w / Columns, (row + 1) * h / rows);
            }
        }

        return new BusyMap(Columns, rows, cells);
    }

    private static double Cell(byte[] data, int w, int x0, int y0, int x1, int y1)
    {
        double sum = 0;
        var n = 0;
        var (stepX, stepY) = (Math.Max(1, (x1 - x0) / 6), Math.Max(1, (y1 - y0) / 6));
        for (var y = y0; y < y1 - stepY; y += stepY)
        {
            for (var x = x0; x < x1 - stepX; x += stepX)
            {
                var i = (y * w + x) * 3;
                var (r, g, b) = (data[i], data[i + 1], data[i + 2]);
                var smooth = Difference(data, i, i + stepX * 3) < 30 && Difference(data, i, i + stepY * w * 3) < 30;
                sum += r > 150 && b < 170 && r - g > 30 && g - b > 10 && r - b is > 45 and < 150 ? 1.6
                    : smooth && Math.Max(r, Math.Max(g, b)) > 205 && Math.Min(r, Math.Min(g, b)) > 130 ? 0
                    : g > r + 8 && g > b + 8 ? 0.35
                    : smooth && b > r + 20 && b >= g ? 0.4
                    : 1;
                n++;
            }
        }

        return n == 0 ? 1 : sum / n;
    }

    private static int Difference(byte[] data, int a, int b) =>
        Math.Abs(data[a] - data[b]) + Math.Abs(data[a + 1] - data[b + 1]) + Math.Abs(data[a + 2] - data[b + 2]);
}
