using System.Globalization;

namespace BookStudio.Core.Activities;

/// <summary>A point on the letter grid: the top of a capital is 0, the middle line 40, the ground line 100 and the lowest tail 140.</summary>
public readonly record struct GridPoint(double X, double Y);

/// <summary>One letter or number as the lines a pencil follows, in writing order. Each stroke is a path of M, L and C
/// steps on the grid.</summary>
public sealed record Glyph(char Character, double Width, IReadOnlyList<string> Strokes);

/// <summary>The app's own simple print letters, for tracing (Phase 55). They are drawn here and not taken from a font: a font
/// has outlines, while a child needs the middle line, its start and its direction.</summary>
public static class LetterStrokes
{
    public const double Middle = 40;
    public const double Ground = 100;
    public const double Tail = 140;

    /// <summary>The space between two letters of a word or number.</summary>
    public const double Gap = 26;

    // Round parts shared by several letters, on the small letters' height.
    private const string RoundLeft = "M60 70C60 53 47 40 30 40C13 40 0 53 0 70C0 87 13 100 30 100C47 100 60 87 60 70";
    private const string RoundRight = "M0 70C0 53 13 40 30 40C47 40 60 53 60 70C60 87 47 100 30 100C13 100 0 87 0 70";
    private const string Arch = "M0 66C0 50 11 40 27 40C43 40 52 50 52 66L52 100";
    private const string BigRound = "M44 0C20 0 0 22 0 50C0 78 20 100 44 100C68 100 88 78 88 50C88 22 68 0 44 0";
    private const string TopBowl = "M0 0L32 0C52 0 62 10 62 27C62 44 52 54 32 54L0 54";

    private static readonly Dictionary<char, Glyph> Glyphs = new Glyph[]
    {
        new('A', 72, ["M36 0L0 100", "M36 0L72 100", "M13 64L59 64"]),
        new('B', 64, ["M0 0L0 100", "M0 0L30 0C48 0 58 9 58 24C58 39 48 48 30 48L0 48", "M30 48C54 48 64 58 64 74C64 90 54 100 34 100L0 100"]),
        new('C', 76, ["M76 20C68 7 58 0 44 0C18 0 0 20 0 50C0 80 18 100 44 100C58 100 68 93 76 80"]),
        new('D', 74, ["M0 0L0 100", "M0 0L26 0C56 0 74 19 74 50C74 81 56 100 26 100L0 100"]),
        new('E', 54, ["M0 0L0 100", "M0 0L54 0", "M0 48L46 48", "M0 100L54 100"]),
        new('F', 54, ["M0 0L0 100", "M0 0L54 0", "M0 48L46 48"]),
        new('G', 80, ["M78 20C70 7 59 0 45 0C18 0 0 20 0 50C0 80 18 100 45 100C66 100 80 86 80 56", "M48 56L80 56"]),
        new('H', 68, ["M0 0L0 100", "M68 0L68 100", "M0 48L68 48"]),
        new('I', 40, ["M20 0L20 100", "M0 0L40 0", "M0 100L40 100"]),
        new('J', 50, ["M50 0L50 70C50 90 40 100 25 100C11 100 2 91 0 76"]),
        new('K', 62, ["M0 0L0 100", "M58 0L0 58", "M18 40L62 100"]),
        new('L', 54, ["M0 0L0 100L54 100"]),
        new('M', 84, ["M0 0L0 100", "M0 0L42 72L84 0", "M84 0L84 100"]),
        new('N', 66, ["M0 0L0 100", "M0 0L66 100", "M66 0L66 100"]),
        new('O', 88, [BigRound]),
        new('P', 62, ["M0 0L0 100", TopBowl]),
        new('Q', 88, [BigRound, "M54 70L88 100"]),
        new('R', 64, ["M0 0L0 100", TopBowl, "M30 54L64 100"]),
        new('S', 61, ["M58 16C52 5 42 0 30 0C13 0 3 10 3 24C3 40 15 45 31 49C49 54 61 60 61 76C61 91 49 100 31 100C16 100 5 94 0 82"]),
        new('T', 68, ["M34 0L34 100", "M0 0L68 0"]),
        new('U', 68, ["M0 0L0 64C0 87 13 100 34 100C55 100 68 87 68 64L68 0"]),
        new('V', 72, ["M0 0L36 100L72 0"]),
        new('W', 96, ["M0 0L24 100L48 0L72 100L96 0"]),
        new('X', 64, ["M0 0L64 100", "M64 0L0 100"]),
        new('Y', 68, ["M0 0L34 50", "M68 0L34 50L34 100"]),
        new('Z', 62, ["M0 0L62 0L0 100L62 100"]),

        new('a', 60, [RoundLeft, "M60 40L60 100"]),
        new('b', 60, ["M0 0L0 100", RoundRight]),
        new('c', 54, ["M54 52C48 44 40 40 30 40C13 40 0 53 0 70C0 87 13 100 30 100C40 100 48 96 54 88"]),
        new('d', 60, [RoundLeft, "M60 0L60 100"]),
        new('e', 60, ["M0 70L60 70C60 53 47 40 30 40C13 40 0 53 0 70C0 87 13 100 30 100C41 100 50 95 55 87"]),
        new('f', 44, ["M44 10C41 3 36 0 30 0C20 0 15 7 15 18L15 100", "M0 40L36 40"]),
        new('g', 60, [RoundLeft, "M60 40L60 115C60 131 47 140 30 140C18 140 9 136 4 128"]),
        new('h', 52, ["M0 0L0 100", Arch]),
        new('i', 10, ["M5 40L5 100", "M5 16L5 18"]),
        new('j', 24, ["M24 40L24 118C24 132 17 140 8 140C5 140 2 139 0 138", "M24 16L24 18"]),
        new('k', 46, ["M0 0L0 100", "M42 40L0 74", "M14 63L46 100"]),
        new('l', 10, ["M5 0L5 100"]),
        new('m', 80, ["M0 40L0 100", "M0 62C0 48 9 40 20 40C32 40 40 48 40 62L40 100", "M40 62C40 48 49 40 60 40C72 40 80 48 80 62L80 100"]),
        new('n', 52, ["M0 40L0 100", Arch]),
        new('o', 60, ["M30 40C13 40 0 53 0 70C0 87 13 100 30 100C47 100 60 87 60 70C60 53 47 40 30 40"]),
        new('p', 60, ["M0 40L0 140", RoundRight]),
        new('q', 60, [RoundLeft, "M60 40L60 140"]),
        new('r', 36, ["M0 40L0 100", "M0 66C0 50 10 40 24 40C29 40 33 41 36 43"]),
        new('s', 49, ["M46 50C42 43 35 40 26 40C13 40 4 46 4 55C4 65 14 68 26 70C39 72 49 75 49 85C49 95 39 100 26 100C14 100 5 96 0 88"]),
        new('t', 43, ["M18 10L18 84C18 95 24 100 33 100C37 100 40 99 43 97", "M0 40L38 40"]),
        new('u', 52, ["M0 40L0 74C0 90 10 100 26 100C42 100 52 90 52 74", "M52 40L52 100"]),
        new('v', 52, ["M0 40L26 100L52 40"]),
        new('w', 80, ["M0 40L20 100L40 40L60 100L80 40"]),
        new('x', 50, ["M0 40L50 100", "M50 40L0 100"]),
        new('y', 54, ["M0 40L30 100", "M54 40L14 140"]),
        new('z', 48, ["M0 40L48 40L0 100L48 100"]),

        new('0', 64, ["M32 0C13 0 0 20 0 50C0 80 13 100 32 100C51 100 64 80 64 50C64 20 51 0 32 0"]),
        new('1', 24, ["M0 22L24 0L24 100"]),
        new('2', 60, ["M2 26C4 9 15 0 31 0C48 0 59 10 59 26C59 46 40 62 0 100L60 100"]),
        new('3', 60, ["M3 16C9 5 18 0 30 0C46 0 56 9 56 24C56 39 46 48 28 48C49 48 60 57 60 74C60 91 48 100 30 100C15 100 5 94 0 83"]),
        new('4', 64, ["M42 0L0 68L64 68", "M48 34L48 100"]),
        new('5', 60, ["M10 0L4 46C12 40 20 37 30 37C49 37 60 49 60 68C60 88 48 100 29 100C15 100 5 94 0 84", "M10 0L54 0"]),
        new('6', 60, ["M50 0C22 12 0 40 0 70C0 88 12 100 30 100C48 100 60 88 60 70C60 53 48 42 30 42C14 42 2 54 0 70"]),
        new('7', 60, ["M0 0L60 0L20 100"]),
        new('8', 59, ["M52 14C47 5 40 0 29 0C14 0 5 9 5 22C5 37 17 43 30 48C46 54 59 60 59 76C59 91 47 100 30 100C13 100 1 91 1 76C1 60 14 54 30 48C43 43 54 36 54 22C54 19 53 16 52 14"]),
        new('9', 58, ["M58 30C58 13 46 0 29 0C12 0 0 12 0 29C0 46 12 58 29 58C45 58 57 47 58 30L54 100"]),
    }.ToDictionary(g => g.Character);

    /// <summary>Every character the app can draw.</summary>
    public static IReadOnlyCollection<char> Characters => Glyphs.Keys;

    public static Glyph For(char character) => Glyphs.TryGetValue(character, out var glyph)
        ? glyph
        : throw new ArgumentException($"There is no traced shape for \"{character}\".", nameof(character));

    /// <summary>The width of a word or number on the grid.</summary>
    public static double WidthOf(string text) => text.Sum(c => For(c).Width) + Gap * Math.Max(0, text.Length - 1);

    /// <summary>The numbers of a stroke's path, moved to a place on the page and made <paramref name="scale"/> times as big.</summary>
    public static string PathAt(string stroke, double x, double y, double scale)
    {
        var parts = new List<string>();
        foreach (var (step, points) in Steps(stroke))
        {
            parts.Add(step + string.Join(' ', points.Select(p => string.Create(CultureInfo.InvariantCulture, $"{x + p.X * scale:0.##},{y + p.Y * scale:0.##}"))));
        }

        return string.Join(' ', parts);
    }

    /// <summary>Points along a stroke, close together, from its start to its end.</summary>
    public static IReadOnlyList<GridPoint> Points(string stroke)
    {
        const int pieces = 12;
        var result = new List<GridPoint>();
        foreach (var (step, p) in Steps(stroke))
        {
            if (step == 'M')
            {
                result.Add(p[0]);
                continue;
            }

            var from = result[^1];
            for (var i = 1; i <= pieces; i++)
            {
                var t = i / (double)pieces;
                var u = 1 - t;
                result.Add(step == 'L'
                    ? new GridPoint(from.X * u + p[0].X * t, from.Y * u + p[0].Y * t)
                    : new GridPoint(
                        u * u * u * from.X + 3 * u * u * t * p[0].X + 3 * u * t * t * p[1].X + t * t * t * p[2].X,
                        u * u * u * from.Y + 3 * u * u * t * p[0].Y + 3 * u * t * t * p[1].Y + t * t * t * p[2].Y));
            }
        }

        return result;
    }

    private static IEnumerable<(char Step, List<GridPoint> Points)> Steps(string stroke)
    {
        var start = 0;
        for (var i = 1; i <= stroke.Length; i++)
        {
            if (i < stroke.Length && !char.IsLetter(stroke[i]))
            {
                continue;
            }

            var numbers = stroke[(start + 1)..i].Split(' ').Select(n => double.Parse(n, CultureInfo.InvariantCulture)).ToList();
            yield return (stroke[start], numbers.Chunk(2).Select(n => new GridPoint(n[0], n[1])).ToList());
            start = i;
        }
    }
}
