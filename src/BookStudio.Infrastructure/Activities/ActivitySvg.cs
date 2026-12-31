using System.Globalization;
using System.Text;
using BookStudio.Core.Activities;
using BookStudio.Infrastructure.Imaging;

namespace BookStudio.Infrastructure.Activities;

/// <summary>Draws activity pages and their answers as SVG (lines, letters and numbers stay sharp; pictures are
/// embedded as PNG). The canvas is the drawing area of a page, <see cref="Width"/> × <see cref="Height"/> pixels at
/// 300 DPI; the page heading and the instruction line are printed above it by the book layout.</summary>
public static partial class ActivitySvg
{
    public const int Width = 2100;
    public const int Height = 2550;
    private const string Ink = "#16151F";
    private const string Soft = "#9C99AE";
    private const string Answer = "#E0533D";
    private const string TitleFont = "Fredoka";
    private const string TextFont = "Nunito";

    private sealed class Svg
    {
        private readonly StringBuilder text = new();

        public Svg(int width = Width, int height = Height) =>
            text.Append(CultureInfo.InvariantCulture, $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{width}\" height=\"{height}\" viewBox=\"0 0 {width} {height}\">");

        public Svg Add(string element)
        {
            text.Append(element);
            return this;
        }

        public Svg Image(GreyBitmap picture, double x, double y, double w, double h) =>
            Add(F($"<image x=\"{x}\" y=\"{y}\" width=\"{w}\" height=\"{h}\" preserveAspectRatio=\"xMidYMid meet\" href=\"data:image/png;base64,{Convert.ToBase64String(picture.ToPng(300))}\"/>"));

        public Svg Rect(double x, double y, double w, double h, double stroke, string colour = Ink, double radius = 0, string fill = "none", string? dash = null) =>
            Add(F($"<rect x=\"{x}\" y=\"{y}\" width=\"{w}\" height=\"{h}\" rx=\"{radius}\" fill=\"{fill}\" stroke=\"{colour}\" stroke-width=\"{stroke}\"{Dash(dash)}/>"));

        public Svg Line(double x1, double y1, double x2, double y2, double stroke, string colour = Ink, string? dash = null, double opacity = 1) =>
            Add(F($"<line x1=\"{x1}\" y1=\"{y1}\" x2=\"{x2}\" y2=\"{y2}\" stroke=\"{colour}\" stroke-width=\"{stroke}\" stroke-opacity=\"{opacity}\" stroke-linecap=\"round\"{Dash(dash)}/>"));

        public Svg Circle(double cx, double cy, double r, string fill = Ink, string stroke = "none", double width = 0) =>
            Add(F($"<circle cx=\"{cx}\" cy=\"{cy}\" r=\"{r}\" fill=\"{fill}\" stroke=\"{stroke}\" stroke-width=\"{width}\"/>"));

        public Svg Path(string d, double stroke, string colour = Ink, string? dash = null) =>
            Add(F($"<path d=\"{d}\" fill=\"none\" stroke=\"{colour}\" stroke-width=\"{stroke}\" stroke-linecap=\"round\" stroke-linejoin=\"round\"{Dash(dash)}/>"));

        public Svg Text(string words, double x, double y, double size, string anchor = "middle", string colour = Ink, string font = TextFont, bool bold = false) =>
            Add(F($"<text x=\"{x}\" y=\"{y}\" font-family=\"{font}\" font-size=\"{size}\"{(bold ? " font-weight=\"bold\"" : "")} text-anchor=\"{anchor}\" fill=\"{colour}\">{Escape(words)}</text>"));

        public Svg OutlineText(string words, double x, double y, double size) =>
            Add(F($"<text x=\"{x}\" y=\"{y}\" font-family=\"{TextFont}\" font-size=\"{size}\" text-anchor=\"middle\" fill=\"none\" stroke=\"{Soft}\" stroke-width=\"{size / 28}\" stroke-dasharray=\"{size / 18} {size / 18}\">{Escape(words)}</text>"));

        public override string ToString() => text + "</svg>";

        private static string Dash(string? dash) => dash is null ? "" : $" stroke-dasharray=\"{dash}\"";
    }

    private static string F(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    private static string Escape(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

    // ---- Maze ----

    public static (string Puzzle, string Answer) Maze(Maze maze, GreyBitmap? start, GreyBitmap? finish)
    {
        var sticker = 300.0;
        var cell = Math.Min((Width - 120.0) / maze.Columns, (Height - 2 * sticker - 80) / maze.Rows);
        var (w, h) = (cell * maze.Columns, cell * maze.Rows);
        var (left, top) = ((Width - w) / 2, (Height - h) / 2);
        var stroke = Math.Clamp(cell * 0.11, 9, 22);

        string Walls()
        {
            var d = new StringBuilder();
            // Top wall with the entrance over the first cell; bottom wall with the exit under the last.
            d.Append(F($"M{left + cell},{top} H{left + w} "));
            d.Append(F($"M{left},{top + h} H{left + w - cell} "));
            d.Append(F($"M{left},{top} V{top + h} M{left + w},{top} V{top + h} "));
            for (var x = 0; x < maze.Columns; x++)
            {
                for (var y = 0; y < maze.Rows; y++)
                {
                    if (x < maze.Columns - 1 && !maze.OpenRight[x, y])
                    {
                        d.Append(F($"M{left + (x + 1) * cell},{top + y * cell} V{top + (y + 1) * cell} "));
                    }

                    if (y < maze.Rows - 1 && !maze.OpenDown[x, y])
                    {
                        d.Append(F($"M{left + x * cell},{top + (y + 1) * cell} H{left + (x + 1) * cell} "));
                    }
                }
            }

            return d.ToString();
        }

        Svg Base()
        {
            var svg = new Svg().Path(Walls(), stroke);
            if (start is not null)
            {
                svg.Image(start, left + cell / 2 - sticker / 2, top - sticker - 10, sticker, sticker);
            }

            if (finish is not null)
            {
                svg.Image(finish, left + w - cell / 2 - sticker / 2, top + h + 10, sticker, sticker);
            }

            return svg;
        }

        var path = maze.Solve();
        var route = new StringBuilder(F($"M{left + cell / 2},{top - 4} "));
        foreach (var (x, y) in path)
        {
            route.Append(F($"L{left + (x + 0.5) * cell},{top + (y + 0.5) * cell} "));
        }

        route.Append(F($"L{left + w - cell / 2},{top + h + 4}"));
        return (Base().ToString(), Base().Path(route.ToString(), Math.Max(stroke * 1.6, cell * 0.28), Answer).ToString());
    }

    // ---- Word search ----

    public static (string Puzzle, string Answer) WordSearch(WordSearch puzzle)
    {
        var listRows = (puzzle.Words.Count + 2) / 3;
        var cell = Math.Min((Width - 160.0) / puzzle.Size, (Height - 140.0 - listRows * 130) / puzzle.Size);
        var size = cell * puzzle.Size;
        var (left, top) = ((Width - size) / 2, 40.0);

        Svg Base()
        {
            var svg = new Svg().Rect(left - 20, top - 20, size + 40, size + 40, 8, Ink, 40);
            for (var x = 0; x < puzzle.Size; x++)
            {
                for (var y = 0; y < puzzle.Size; y++)
                {
                    svg.Text(puzzle.Grid[x, y].ToString(), left + (x + 0.5) * cell, top + (y + 0.5) * cell + cell * 0.22, cell * 0.62, bold: true);
                }
            }

            var listTop = top + size + 120;
            for (var i = 0; i < puzzle.Words.Count; i++)
            {
                var (col, row) = (i % 3, i / 3);
                var x = Width * (col + 0.5) / 3;
                var y = listTop + row * 130;
                svg.Rect(x - 330, y - 30, 50, 50, 5, Ink, 8);
                svg.Text(puzzle.Words[i].Word, x - 260, y + 12, 64, "start", bold: true);
            }

            return svg;
        }

        var answer = Base();
        foreach (var word in puzzle.Words)
        {
            var (x1, y1) = (left + (word.X + 0.5) * cell, top + (word.Y + 0.5) * cell);
            var (x2, y2) = (left + (word.X + (word.Word.Length - 1) * word.Dx + 0.5) * cell, top + (word.Y + (word.Word.Length - 1) * word.Dy + 0.5) * cell);
            answer.Line(x1, y1, x2, y2, cell * 0.78, Answer, opacity: 0.4);
        }

        return (Base().ToString(), answer.ToString());
    }

    // ---- Picture sudoku ----

    public static (string Puzzle, string Answer) Sudoku(Sudoku sudoku, IReadOnlyList<GreyBitmap> stickers)
    {
        var n = sudoku.Size;
        var cell = Math.Min((Width - 200.0) / n, (Height - 520.0) / n);
        var size = cell * n;
        var (left, top) = ((Width - size) / 2, 40.0);

        Svg Grid(bool solved)
        {
            var svg = new Svg();
            for (var i = 0; i <= n; i++)
            {
                svg.Line(left + i * cell, top, left + i * cell, top + size, i % sudoku.BoxWidth == 0 ? 16 : 5);
                svg.Line(left, top + i * cell, left + size, top + i * cell, i % sudoku.BoxHeight == 0 ? 16 : 5);
            }

            for (var x = 0; x < n; x++)
            {
                for (var y = 0; y < n; y++)
                {
                    var v = solved ? sudoku.Solution[x, y] : sudoku.Puzzle[x, y];
                    if (v > 0)
                    {
                        svg.Image(stickers[(v - 1) % stickers.Count], left + x * cell + cell * 0.1, top + y * cell + cell * 0.1, cell * 0.8, cell * 0.8);
                    }
                }
            }

            // The pictures to use, under the grid.
            var key = Math.Min(260.0, (Width - 200.0) / n);
            var keyLeft = (Width - key * n) / 2;
            for (var v = 0; v < n; v++)
            {
                svg.Rect(keyLeft + v * key + 10, top + size + 120, key - 20, key - 20, 5, Soft, 24);
                svg.Image(stickers[v % stickers.Count], keyLeft + v * key + 25, top + size + 135, key - 50, key - 50);
            }

            return svg;
        }

        return (Grid(false).ToString(), Grid(true).ToString());
    }

    // ---- What comes next? ----

    public static (string Puzzle, string Answer) Patterns(IReadOnlyList<PatternRow> rows, IReadOnlyList<GreyBitmap> stickers)
    {
        var columns = rows.Count == 0 ? 6 : rows.Max(r => r.Shown.Count) + 1;
        var cell = Math.Min((Width - 80.0) / columns, (Height - 40.0) / Math.Max(1, rows.Count) / 1.25);

        Svg Draw(bool solved)
        {
            var svg = new Svg();
            for (var r = 0; r < rows.Count; r++)
            {
                var y = 20 + r * cell * 1.25;
                var row = rows[r];
                var left = (Width - cell * (row.Shown.Count + 1)) / 2;
                for (var i = 0; i < row.Shown.Count; i++)
                {
                    svg.Image(stickers[row.Shown[i] % stickers.Count], left + i * cell + cell * 0.08, y + cell * 0.08, cell * 0.84, cell * 0.84);
                }

                var bx = left + row.Shown.Count * cell;
                svg.Rect(bx + 8, y + 8, cell - 16, cell - 16, 8, solved ? Answer : Ink, 26, dash: "26 16");
                if (solved)
                {
                    svg.Image(stickers[row.Answer % stickers.Count], bx + cell * 0.12, y + cell * 0.12, cell * 0.76, cell * 0.76);
                }
                else
                {
                    svg.Text("?", bx + cell / 2, y + cell * 0.68, cell * 0.5, colour: Soft, font: TitleFont, bold: true);
                }
            }

            return svg;
        }

        return (Draw(false).ToString(), Draw(true).ToString());
    }

    // ---- Count and write ----

    public static (string Puzzle, string Answer) Count(CountPuzzle puzzle, IReadOnlyList<GreyBitmap> stickers)
    {
        var area = Math.Min(Width - 120.0, Height - 700.0);
        var (left, top) = ((Width - area) / 2, 30.0);

        Svg Draw(bool solved)
        {
            var svg = new Svg().Rect(left, top, area, area, 8, Soft, 50);
            foreach (var p in puzzle.Placed)
            {
                var s = p.Size * area * 0.92;
                svg.Image(stickers[p.Sticker % stickers.Count], left + p.X * area - s / 2, top + p.Y * area - s / 2, s, s);
            }

            var rowTop = top + area + 60;
            var slot = Width / (double)puzzle.Groups.Count;
            for (var i = 0; i < puzzle.Groups.Count; i++)
            {
                var g = puzzle.Groups[i];
                var cx = slot * (i + 0.5);
                svg.Image(stickers[g.Sticker % stickers.Count], cx - 250, rowTop, 220, 220);
                svg.Text("=", cx + 20, rowTop + 150, 110, colour: Ink, font: TitleFont);
                svg.Rect(cx + 80, rowTop + 30, 170, 170, 8, solved ? Answer : Ink, 30);
                if (solved)
                {
                    svg.Text(g.Count.ToString(CultureInfo.InvariantCulture), cx + 165, rowTop + 160, 120, colour: Answer, font: TitleFont, bold: true);
                }
            }

            return svg;
        }

        return (Draw(false).ToString(), Draw(true).ToString());
    }

    // ---- Match the pairs ----

    public static (string Puzzle, string Answer) Match(MatchPuzzle puzzle, IReadOnlyList<GreyBitmap> stickers)
    {
        var n = puzzle.Left.Count;
        var cell = Math.Min(400.0, (Height - 40.0) / n);
        var top = (Height - cell * n) / 2;
        var (leftX, rightX) = (180.0, Width - 180.0 - cell);
        var shadows = puzzle.Shadows ? stickers.Select(StickerSheet.Shadow).ToList() : null;

        Svg Draw(bool solved)
        {
            var svg = new Svg();
            for (var i = 0; i < n; i++)
            {
                var y = top + i * cell;
                svg.Image(stickers[puzzle.Left[i] % stickers.Count], leftX, y + cell * 0.08, cell * 0.84, cell * 0.84);
                svg.Circle(leftX + cell + 40, y + cell / 2, 22);
                var right = puzzle.Right[i] % stickers.Count;
                svg.Image(shadows?[right] ?? stickers[right], rightX + cell * 0.08, y + cell * 0.08, cell * 0.84, cell * 0.84);
                svg.Circle(rightX - 40, y + cell / 2, 22);
            }

            if (solved)
            {
                var answer = puzzle.Answer;
                for (var i = 0; i < n; i++)
                {
                    svg.Line(leftX + cell + 40, top + (i + 0.5) * cell, rightX - 40, top + (answer[i] + 0.5) * cell, 14, Answer);
                }
            }

            return svg;
        }

        return (Draw(false).ToString(), Draw(true).ToString());
    }

    // ---- Trace the lines ----

    public static string Trace(IReadOnlyList<TraceRow> rows, IReadOnlyList<GreyBitmap> stickers, IReadOnlyList<string> words)
    {
        var count = rows.Count + words.Count;
        var row = (Height - 20.0) / Math.Max(1, count);
        var sticker = Math.Min(260.0, row * 0.8);
        var svg = new Svg();
        for (var i = 0; i < rows.Count; i++)
        {
            var y = 10 + i * row + row / 2;
            svg.Image(stickers[rows[i].From % stickers.Count], 30, y - sticker / 2, sticker, sticker);
            svg.Image(stickers[rows[i].To % stickers.Count], Width - 30 - sticker, y - sticker / 2, sticker, sticker);
            var (x1, x2) = (60 + sticker, Width - 60 - sticker);
            svg.Path(TracePath(rows[i].Shape, x1, x2, y, Math.Min(row * 0.32, 130)), 14, Soft, "4 26");
            svg.Circle(x1, y, 16, Ink);
        }

        for (var i = 0; i < words.Count; i++)
        {
            var y = 10 + (rows.Count + i) * row + row * 0.75;
            var size = Math.Min(row * 0.75, (Width - 100.0) / Math.Max(3, words[i].Length) * 1.6);
            svg.OutlineText(words[i], Width / 2.0, y, size);
        }

        return svg.ToString();
    }

    internal static string TracePath(TraceShape shape, double x1, double x2, double y, double amp)
    {
        var length = x2 - x1;
        var d = new StringBuilder(F($"M{x1},{y} "));
        const int waves = 5;
        var step = length / waves;
        for (var k = 0; k < waves; k++)
        {
            var (sx, ex) = (x1 + k * step, x1 + (k + 1) * step);
            switch (shape)
            {
                case TraceShape.Wave:
                    d.Append(F($"Q{sx + step / 4},{y - amp} {sx + step / 2},{y} T{ex},{y} "));
                    break;
                case TraceShape.Zigzag:
                    d.Append(F($"L{sx + step / 2},{y - amp} L{ex},{y} "));
                    break;
                case TraceShape.Bumps:
                    d.Append(F($"A{step / 2},{amp} 0 0 1 {ex},{y} "));
                    break;
                case TraceShape.Loops:
                    d.Append(F($"C{sx + step * 1.1},{y - amp * 1.4} {sx - step * 0.1},{y - amp * 1.4} {ex},{y} "));
                    break;
                case TraceShape.Steps:
                    d.Append(F($"V{y - amp} H{sx + step / 2} V{y} H{ex} "));
                    break;
                default:
                    d.Append(F($"L{ex},{y} "));
                    break;
            }
        }

        return d.ToString();
    }

    // ---- Picture puzzles ----

    /// <summary>Where a picture of <paramref name="pw"/> × <paramref name="ph"/> fits inside a box, centred.</summary>
    private static (double X, double Y, double Scale) Fit(int pw, int ph, double x, double y, double w, double h)
    {
        var scale = Math.Min(w / pw, h / ph);
        return (x + (w - pw * scale) / 2, y + (h - ph * scale) / 2, scale);
    }

    public static (string Puzzle, string Answer) DotToDot(DotToDotPuzzle puzzle, GreyBitmap picture)
    {
        var (ox, oy, s) = Fit(picture.Width, picture.Height, 0, 0, Width, Height);
        var svg = new Svg().Image(puzzle.Details, ox, oy, picture.Width * s, picture.Height * s);
        var cx = puzzle.Dots.Count == 0 ? 0 : puzzle.Dots.Average(d => d.X);
        var cy = puzzle.Dots.Count == 0 ? 0 : puzzle.Dots.Average(d => d.Y);
        var size = puzzle.Dots.Count > 35 ? 40 : 52;
        for (var i = 0; i < puzzle.Dots.Count; i++)
        {
            var d = puzzle.Dots[i];
            var (x, y) = (ox + d.X * s, oy + d.Y * s);
            var (dx, dy) = (d.X - cx, d.Y - cy);
            var len = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            svg.Circle(x, y, i == 0 ? 17 : 12);
            svg.Text((i + 1).ToString(CultureInfo.InvariantCulture), x + dx / len * size * 1.1, y + dy / len * size * 1.1 + size * 0.35, size, bold: i == 0);
        }

        var answer = new Svg().Image(picture, ox, oy, picture.Width * s, picture.Height * s);
        return (svg.ToString(), answer.ToString());
    }

    public static (string Puzzle, string Answer) Differences(GreyBitmap original, DifferencesPuzzle puzzle)
    {
        var half = (Height - 60.0) / 2;
        var (ox, oy, s) = Fit(original.Width, original.Height, 0, 0, Width, half);
        var (_, oy2, _) = Fit(original.Width, original.Height, 0, half + 60, Width, half);
        var (pw, ph) = (original.Width * s, original.Height * s);
        var svg = new Svg()
            .Image(original, ox, oy, pw, ph).Rect(ox, oy, pw, ph, 6, Soft, 30)
            .Image(puzzle.Changed, ox, oy2, pw, ph).Rect(ox, oy2, pw, ph, 6, Soft, 30);

        var (ax, ay, a) = Fit(original.Width, original.Height, 0, 0, Width, Height);
        var answer = new Svg().Image(puzzle.Changed, ax, ay, original.Width * a, original.Height * a);
        foreach (var c in puzzle.Changes)
        {
            answer.Circle(ax + c.X * a, ay + c.Y * a, c.Radius * a, "none", Answer, 14);
        }

        return (svg.ToString(), answer.ToString());
    }

    public static string HiddenThings(GreyBitmap scene, IReadOnlyList<string> things)
    {
        var listRows = (things.Count + 2) / 3;
        var listHeight = Math.Max(1, listRows) * 120 + 40;
        var (ox, oy, s) = Fit(scene.Width, scene.Height, 0, 0, Width, Height - listHeight);
        var svg = new Svg().Image(scene, ox, oy, scene.Width * s, scene.Height * s);
        var top = Height - listHeight + 70;
        for (var i = 0; i < things.Count; i++)
        {
            var x = Width * (i % 3 + 0.5) / 3;
            var y = top + i / 3 * 120;
            svg.Rect(x - 320, y - 40, 54, 54, 5, Ink, 8);
            svg.Text(things[i], x - 245, y + 5, 56, "start", bold: true);
        }

        return svg.ToString();
    }

    public static string ColourByNumber(GreyBitmap picture, ColourByNumberPuzzle puzzle, IReadOnlyList<string> colourWords)
    {
        var colours = puzzle.Numbers.Count == 0 ? 0 : puzzle.Numbers.Max(n => n.Number);
        var keyRows = (colours + 2) / 3;
        var keyHeight = Math.Max(1, keyRows) * 110 + 40;
        var (ox, oy, s) = Fit(picture.Width, picture.Height, 0, 0, Width, Height - keyHeight);
        var svg = new Svg().Image(picture, ox, oy, picture.Width * s, picture.Height * s);
        foreach (var n in puzzle.Numbers)
        {
            var size = Math.Max(34, n.Size * s);
            svg.Text(n.Number.ToString(CultureInfo.InvariantCulture), ox + n.X * s, oy + n.Y * s + size * 0.35, size, colour: "#5B5970");
        }

        var top = Height - keyHeight + 70;
        for (var i = 0; i < colours; i++)
        {
            var x = Width * (i % 3 + 0.5) / 3;
            var y = top + i / 3 * 110;
            var word = i < colourWords.Count ? colourWords[i] : "";
            svg.Text($"{i + 1} = {word}", x, y, 60, bold: true);
        }

        return svg.ToString();
    }

    public static string OtherHalf(OtherHalfPuzzle puzzle)
    {
        var picture = puzzle.Half;
        var (ox, oy, s) = Fit(picture.Width, picture.Height, 0, 0, Width, Height);
        var svg = new Svg();
        var b = puzzle.Box;
        var pad = b.W * 0.06;
        var (gx, gy, gw, gh) = (ox + (b.X - pad) * s, oy + (b.Y - pad) * s, (b.W + 2 * pad) * s, (b.H + 2 * pad) * s);
        var step = gw / 12;
        for (var x = gx; x <= gx + gw + 1; x += step)
        {
            svg.Line(x, gy, x, gy + gh, 3, "#C9C7D6");
        }

        for (var y = gy; y <= gy + gh + 1; y += step)
        {
            svg.Line(gx, y, gx + gw, y, 3, "#C9C7D6");
        }

        svg.Image(picture, ox, oy, picture.Width * s, picture.Height * s);
        var mx = ox + puzzle.MiddleX * s;
        svg.Line(mx, gy - 30, mx, gy + gh + 30, 8, Soft, "30 20");
        return svg.ToString();
    }
}
