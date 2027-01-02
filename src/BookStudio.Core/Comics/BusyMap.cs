namespace BookStudio.Core.Comics;

/// <summary>Where a panel's picture is busy, as a grid of values from 0 (open sky or wall, free for words) to 1 (people
/// and things) and above it (faces, which words must not hide). It is worked out from the picture's colours by the app, without AI.</summary>
public sealed record BusyMap(int Columns, int Rows, IReadOnlyList<double> Cells)
{
    /// <summary>The value at a spot, given as fractions (0 to 1) of the panel.</summary>
    public double At(double x, double y) =>
        Cells[Math.Clamp((int)(y * Rows), 0, Rows - 1) * Columns + Math.Clamp((int)(x * Columns), 0, Columns - 1)];

    /// <summary>The average over a rectangle, given as fractions (0 to 1) of the panel.</summary>
    public double Average(double x, double y, double width, double height)
    {
        var (x0, x1) = (Math.Clamp((int)(x * Columns), 0, Columns - 1), Math.Clamp((int)Math.Ceiling((x + width) * Columns), 1, Columns));
        var (y0, y1) = (Math.Clamp((int)(y * Rows), 0, Rows - 1), Math.Clamp((int)Math.Ceiling((y + height) * Rows), 1, Rows));
        double sum = 0;
        for (var row = y0; row < y1; row++)
        {
            for (var col = x0; col < x1; col++)
            {
                sum += Cells[row * Columns + col];
            }
        }

        return sum / Math.Max(1, (x1 - x0) * (y1 - y0));
    }
}
