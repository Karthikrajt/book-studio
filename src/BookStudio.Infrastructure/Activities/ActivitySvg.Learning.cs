using System.Globalization;
using BookStudio.Core.Activities;
using BookStudio.Infrastructure.Imaging;

namespace BookStudio.Infrastructure.Activities;

/// <summary>Draws the pages of a learning book (Phase 55).</summary>
public static partial class ActivitySvg
{
    private const string Pale = "#E4E2EC";
    private const string Rule = "#C4C1D2";
    private const string Dots = "1 25";

    /// <summary>A big letter with numbered starts and arrows, its picture to colour, and four lines to write on.</summary>
    public static string TraceLetter(string letter, GreyBitmap picture)
    {
        var svg = new Svg();
        const double scale = 7.4;
        Guided(svg, letter, 560 - LetterStrokes.WidthOf(letter) * scale / 2, 70, scale);
        svg.Image(picture, 1180, 130, 780, 780);
        WritingLines(svg, letter, 1190, 4);
        return svg.ToString();
    }

    /// <summary>A big number with arrows, that many pictures to count, and four lines to write on.</summary>
    public static string TraceNumber(int number, GreyBitmap picture)
    {
        var svg = new Svg();
        var text = number.ToString(CultureInfo.InvariantCulture);
        const double scale = 7.4;
        var (left, width) = (Math.Max(70, 420 - LetterStrokes.WidthOf(text) * scale / 2), LetterStrokes.WidthOf(text) * scale);
        Guided(svg, text, left, 90, scale);

        var areaLeft = left + width + 150;
        var area = Width - 50 - areaLeft;
        var columns = (int)Math.Ceiling(Math.Sqrt(number));
        var rows = (number + columns - 1) / columns;
        var cell = Math.Min(Math.Min(area / columns, 960.0 / rows), 420);
        var (x0, y0) = (areaLeft + (area - cell * columns) / 2, 40 + (960 - cell * rows) / 2);
        for (var i = 0; i < number; i++)
        {
            svg.Image(picture, x0 + i % columns * cell + cell * 0.07, y0 + i / columns * cell + cell * 0.07, cell * 0.86, cell * 0.86);
        }

        WritingLines(svg, text, 1190, 4);
        return svg.ToString();
    }

    /// <summary>Each word beside its picture: dotted to trace, then an empty line to write it on.</summary>
    public static string TraceWords(IReadOnlyList<string> words, IReadOnlyList<GreyBitmap> pictures)
    {
        var svg = new Svg();
        var band = (double)Height / words.Count;
        const double left = 640;
        const double right = Width - 40;
        for (var i = 0; i < words.Count; i++)
        {
            var y = i * band;
            svg.Image(pictures[i], 50, y + (band - 500) / 2, 500, 500);
            // All words of a page have the same height, also the longest one.
            var scale = Math.Min(3.0, words.Min(w => (right - left - 60) / LetterStrokes.WidthOf(w)));
            var first = y + band * 0.1;
            Lines(svg, left, right, first, scale);
            Dotted(svg, words[i], left + 40, first, scale);
            Lines(svg, left, right, first + scale * 150, scale);
        }

        return svg.ToString();
    }

    /// <summary>Letters on the left and pictures on the right, in another order. <paramref name="order"/> says which letter's picture
    /// stands in each place on the right.</summary>
    public static (string Puzzle, string Answer) MatchLetters(IReadOnlyList<string> letters, IReadOnlyList<GreyBitmap> pictures, IReadOnlyList<int> order)
    {
        var n = letters.Count;
        var cell = Math.Min(480.0, (Height - 60.0) / n);
        var top = (Height - cell * n) / 2;
        var scale = cell * 0.62 / LetterStrokes.Ground;
        const double leftDot = 700;
        var rightDot = Width - 200 - cell;

        Svg Draw(bool solved)
        {
            var svg = new Svg();
            for (var i = 0; i < n; i++)
            {
                var y = top + i * cell;
                foreach (var (stroke, x) in Placed(letters[i], 350 - LetterStrokes.WidthOf(letters[i]) * scale / 2, scale))
                {
                    svg.Path(LetterStrokes.PathAt(stroke, x, y + cell * 0.19, scale), 34);
                }

                svg.Circle(leftDot, y + cell / 2, 22);
                svg.Circle(rightDot, y + cell / 2, 22);
                svg.Image(pictures[order[i]], rightDot + 80, y + cell * 0.07, cell * 0.86, cell * 0.86);
            }

            if (solved)
            {
                for (var i = 0; i < n; i++)
                {
                    svg.Line(leftDot, top + (order[i] + 0.5) * cell, rightDot, top + (i + 0.5) * cell, 14, Answer);
                }
            }

            return svg;
        }

        return (Draw(false).ToString(), Draw(true).ToString());
    }

    /// <summary>All the traced shapes on one sheet, for the owner to check their form and the order of the strokes.</summary>
    public static string AllShapes()
    {
        const int columns = 9;
        var svg = new Svg();
        var i = 0;
        foreach (var c in LetterStrokes.Characters)
        {
            var text = c.ToString();
            const double scale = 1.7;
            var x = (i % columns + 0.5) * Width / columns - LetterStrokes.WidthOf(text) * scale / 2;
            Guided(svg, text, x, 40 + i / columns * 360, scale);
            i++;
        }

        return svg.ToString();
    }

    private static IEnumerable<(string Stroke, double X)> Placed(string text, double x, double scale)
    {
        foreach (var c in text)
        {
            var glyph = LetterStrokes.For(c);
            foreach (var stroke in glyph.Strokes)
            {
                yield return (stroke, x);
            }

            x += (glyph.Width + LetterStrokes.Gap) * scale;
        }
    }

    /// <summary>Big letters as a pale road with a dashed middle, an arrow on each stroke and a number where it starts.</summary>
    private static void Guided(Svg svg, string text, double x, double y, double scale)
    {
        var strokes = Placed(text, x, scale).ToList();
        foreach (var (stroke, at) in strokes)
        {
            svg.Path(LetterStrokes.PathAt(stroke, at, y, scale), scale * 13, Pale);
        }

        foreach (var (stroke, at) in strokes)
        {
            svg.Path(LetterStrokes.PathAt(stroke, at, y, scale), scale * 1.1, Soft, F($"{scale * 2.6} {scale * 3}"));
        }

        var used = new List<(double X, double Y)>();
        for (var i = 0; i < strokes.Count; i++)
        {
            // Two strokes that start in one place: the later number moves along its own stroke.
            var points = LetterStrokes.Points(strokes[i].Stroke);
            var spots = points.Select(p => (X: strokes[i].X + p.X * scale, Y: y + p.Y * scale)).ToList();
            var (nx, ny) = spots.Where(p => used.All(u => Distance(u.X - p.X, u.Y - p.Y) > scale * 15)).DefaultIfEmpty(spots[0]).First();
            used.Add((nx, ny));
            svg.Circle(nx, ny, scale * 6);
            svg.Text((i + 1).ToString(CultureInfo.InvariantCulture), nx, ny + scale * 2.9, scale * 8, colour: "#FFFFFF", bold: true);
        }

        foreach (var (stroke, at) in strokes)
        {
            var points = LetterStrokes.Points(stroke);
            if (Length(points) > 20)
            {
                used.Add(Arrow(svg, points, at, y, scale, used));
            }
        }
    }

    private static double Distance(double dx, double dy) => Math.Sqrt(dx * dx + dy * dy);

    private static double Length(IReadOnlyList<GridPoint> points)
    {
        var length = 0.0;
        for (var i = 1; i < points.Count; i++)
        {
            length += Distance(points[i].X - points[i - 1].X, points[i].Y - points[i - 1].Y);
        }

        return length;
    }

    /// <summary>An arrowhead near the middle of a stroke, pointing the way the pencil goes, clear of the numbers and the other arrows
    /// (<paramref name="used"/>). Returns its place.</summary>
    private static (double X, double Y) Arrow(Svg svg, IReadOnlyList<GridPoint> points, double x, double y, double scale, List<(double X, double Y)> used)
    {
        var length = Length(points);
        int At(double share)
        {
            var walked = 0.0;
            for (var i = 1; i < points.Count - 1; i++)
            {
                walked += Distance(points[i].X - points[i - 1].X, points[i].Y - points[i - 1].Y);
                if (walked >= length * share)
                {
                    return i;
                }
            }

            return points.Count - 1;
        }

        double Room(int i) => used.Min(u => Distance(u.X - x - points[i].X * scale, u.Y - y - points[i].Y * scale));
        var places = new[] { 0.45, 0.55, 0.35, 0.65, 0.28, 0.75, 0.85 }.Select(At).ToList();
        var index = places.FindIndex(i => Room(i) > scale * 14) is >= 0 and var free ? places[free] : places.MaxBy(Room);
        var angle = Math.Atan2(points[index].Y - points[index - 1].Y, points[index].X - points[index - 1].X);
        var (px, py) = (x + points[index].X * scale, y + points[index].Y * scale);
        var size = scale * 6;
        string Side(double turn) => F($"{px - size * Math.Cos(angle + turn)},{py - size * Math.Sin(angle + turn)}");
        svg.Path($"M{Side(0.7)} L{F($"{px},{py}")} L{Side(-0.7)}", scale * 1.9);
        return (px, py);
    }

    private static void Lines(Svg svg, double left, double right, double y, double scale)
    {
        svg.Line(left, y, right, y, 5, Rule);
        svg.Line(left, y + LetterStrokes.Middle * scale, right, y + LetterStrokes.Middle * scale, 5, Rule, "22 22");
        svg.Line(left, y + LetterStrokes.Ground * scale, right, y + LetterStrokes.Ground * scale, 7, Soft);
    }

    private static void Dotted(Svg svg, string text, double x, double y, double scale)
    {
        foreach (var (stroke, at) in Placed(text, x, scale))
        {
            svg.Path(LetterStrokes.PathAt(stroke, at, y, scale), 14, Soft, Dots);
        }
    }

    /// <summary>Lines with the letter dotted again and again; the last line has it once, and then room to write alone.</summary>
    private static void WritingLines(Svg svg, string text, double top, int count)
    {
        const double scale = 2.1;
        const double left = 50;
        const double right = Width - 50;
        var width = LetterStrokes.WidthOf(text) * scale;
        var times = Math.Max(3, (int)((right - left - 60) / (width + 150)));
        var step = (right - left - 60 - width) / (times - 1);
        for (var row = 0; row < count; row++)
        {
            var y = top + row * (Height - top) / count;
            Lines(svg, left, right, y, scale);
            for (var i = 0; i < (row == count - 1 ? 1 : times); i++)
            {
                Dotted(svg, text, left + 30 + i * step, y, scale);
            }
        }
    }
}
