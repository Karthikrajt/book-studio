namespace BookStudio.Core.Comics;

/// <summary>A box the app letters on a panel: a narration box, a bubble or a sound word, in points on the page.</summary>
public sealed record LetteredBox(
    string Role,
    double X,
    double Y,
    double Width,
    double Height,
    IReadOnlyList<string> Lines,
    double FontSize,
    BubbleKind Kind = BubbleKind.Talk,
    double TailX = 0,
    double TailY = 0)
{
    public const string Narration = "narration";
    public const string Bubble = "bubble";
    public const string Sound = "sound";

    public bool Overlaps(LetteredBox other, double gap = 4) =>
        X < other.X + other.Width + gap && other.X < X + Width + gap && Y < other.Y + other.Height + gap && other.Y < Y + Height + gap;
}

/// <summary>Where a panel's words go, worked out by the app (no AI): the narration box in a top corner, bubbles in
/// the empty top of the scene above their speakers, in reading order and never on top of each other, and the sound
/// word in the middle. Text is wrapped and shrunk to fit, down to a minimum size; what still can't fit is reported.</summary>
public static class BubblePlacer
{
    public const double EnglishSize = 11.5;
    public const double EnglishMinimum = 9;
    public const double TamilSize = 12.5;
    public const double TamilMinimum = 10;
    public const double SoundSize = 26;
    private const double Pad = 7;
    private const double LineHeight = 1.25;

    public sealed record Result(IReadOnlyList<LetteredBox> Boxes, IReadOnlyList<string> Problems);

    /// <summary>Places the words of <paramref name="panel"/> inside the rectangle (points).</summary>
    public static Result Place(ComicPanel panel, double x, double y, double width, double height, bool tamil = false)
    {
        var boxes = new List<LetteredBox>();
        var problems = new List<string>();
        var inset = Math.Max(6, Math.Min(width, height) * 0.035);
        var (size, minimum) = tamil ? (TamilSize, TamilMinimum) : (EnglishSize, EnglishMinimum);

        if (!string.IsNullOrWhiteSpace(panel.Narration))
        {
            var fit = Fit(panel.Narration.Trim(), width * 0.62, height * 0.3, size, minimum, tamil);
            if (!fit.Fits)
            {
                problems.Add("the narration is too long for the panel");
            }

            var box = new LetteredBox(LetteredBox.Narration, x + inset, y + inset, fit.Width, fit.Height, fit.Lines, fit.Size);
            boxes.Add(box);
        }

        var order = 0;
        foreach (var bubble in panel.Bubbles.Where(b => !string.IsNullOrWhiteSpace(b.Words)))
        {
            var fit = Fit(bubble.Words.Trim(), Math.Min(width * 0.46, 200), height * 0.42, size, minimum, tamil, bubble: true);
            if (!fit.Fits)
            {
                problems.Add($"{bubble.Speaker}'s bubble is too full; shorten the words");
            }

            var side = ComicRules.Side(bubble.Side);
            var place = ComicRules.Place(bubble.Place) ?? DefaultPlace(side, order, panel.Bubbles.Count);
            var (col, row) = Cell(place);
            var bx = col switch
            {
                0 => x + inset,
                2 => x + width - inset - fit.Width,
                _ => x + (width - fit.Width) / 2,
            };
            var by = row switch
            {
                0 => y + inset,
                2 => y + height - inset - fit.Height,
                _ => y + (height - fit.Height) / 2,
            };

            if (bubble.Kind == BubbleKind.Shout)
            {
                // A shout's spikes reach past its box: keep them inside the frame.
                bx = Math.Clamp(bx, x + inset + fit.Width * 0.12, Math.Max(x + inset + fit.Width * 0.12, x + width - inset - fit.Width * 1.12));
                by += row == 0 ? fit.Height * 0.2 : row == 2 ? -fit.Height * 0.2 : 0;
            }

            var box = new LetteredBox(LetteredBox.Bubble, bx, by, fit.Width, fit.Height, fit.Lines, fit.Size, bubble.Kind);
            box = Settle(box, boxes, y + height - inset, row == 2);
            if (box.Y < y + inset - 0.5 || box.Y + box.Height > y + height - inset + 0.5)
            {
                problems.Add($"there is no room for {bubble.Speaker}'s bubble");
            }

            // The tail points at the speaker's head: about two-fifths down the scene, on the speaker's side.
            var speakerX = x + width * (side == ComicRules.Left ? 0.25 : side == ComicRules.Right ? 0.75 : 0.5);
            var speakerY = y + height * 0.42;
            var fromX = box.X + box.Width / 2;
            var fromY = box.Y + box.Height;
            var reach = speakerY > fromY ? 0.7 : -0.35;
            var tailX = Math.Clamp(fromX + (speakerX - fromX) * 0.45, box.X + box.Width * 0.2, box.X + box.Width * 0.8);
            var tailY = fromY + Math.Clamp(Math.Abs(speakerY - fromY) * Math.Abs(reach), 12, 70) * (reach > 0 ? 1 : -1);
            if (reach < 0)
            {
                tailY = Math.Min(box.Y + box.Height + 14, y + height - 2);
            }

            boxes.Add(box with { TailX = tailX, TailY = Math.Min(tailY, y + height - 2) });
            order++;
        }

        if (!string.IsNullOrWhiteSpace(panel.Sound))
        {
            var words = panel.Sound.Trim();
            var soundSize = Math.Min(SoundSize, height * 0.18);
            var w = Measure(words, soundSize, tamil) * 1.1;
            var h = soundSize * 1.2;
            var firstSide = panel.Bubbles.Count > 0 ? ComicRules.Side(panel.Bubbles[0].Side) : ComicRules.Left;
            var sx = firstSide == ComicRules.Right ? x + width * 0.08 : x + width * 0.92 - w;
            var box = new LetteredBox(LetteredBox.Sound, Math.Max(x + inset, sx), y + height * 0.55, Math.Min(w, width - 2 * inset), h, [words], soundSize);
            boxes.Add(Settle(box, boxes, y + height - inset, false));
        }

        return new Result(boxes, problems);
    }

    /// <summary>The first speaker's bubble above them; with two, the first top-left and the second top-right
    /// (reading order), unless they stand on the same side.</summary>
    private static string DefaultPlace(string side, int order, int count) => side switch
    {
        ComicRules.Left => "top-left",
        ComicRules.Right => "top-right",
        _ => count > 1 ? (order % 2 == 0 ? "top-left" : "top-right") : "top",
    };

    private static (int Col, int Row) Cell(string place)
    {
        var index = ComicRules.Places.ToList().IndexOf(place);
        return index < 0 ? (1, 0) : (index % 3, index / 3);
    }

    /// <summary>Moves a box down (or up, for a bottom box) until it no longer overlaps the boxes already placed.</summary>
    private static LetteredBox Settle(LetteredBox box, List<LetteredBox> placed, double bottom, bool upwards)
    {
        for (var tries = 0; tries < 40 && placed.Any(p => p.Overlaps(box)); tries++)
        {
            var clash = placed.First(p => p.Overlaps(box));
            box = upwards
                ? box with { Y = clash.Y - box.Height - 6 }
                : box with { Y = clash.Y + clash.Height + 6 };
        }

        return box;
    }

    public sealed record Fitted(IReadOnlyList<string> Lines, double Size, double Width, double Height, bool Fits);

    /// <summary>Wraps the words to fit inside a box at most <paramref name="maxWidth"/> × <paramref name="maxHeight"/>
    /// points, shrinking the type from <paramref name="size"/> down to <paramref name="minimum"/>.</summary>
    public static Fitted Fit(string words, double maxWidth, double maxHeight, double size, double minimum, bool tamil, bool bubble = false)
    {
        Fitted? last = null;
        for (var s = size; s >= minimum - 0.01; s -= 0.5)
        {
            // A bubble is oval: its words need more room around them than a box's.
            var padX = bubble ? Pad * 1.9 : Pad;
            var padY = bubble ? Pad * 1.5 : Pad;
            var lines = Wrap(words, maxWidth - 2 * padX, s, tamil);
            var textWidth = lines.Max(l => Measure(l, s, tamil));
            var width = textWidth + 2 * padX;
            var height = lines.Count * s * LineHeight + 2 * padY;
            last = new Fitted(lines, s, width, height, width <= maxWidth + 0.5 && height <= maxHeight + 0.5);
            if (last.Fits)
            {
                return last;
            }
        }

        return last!;
    }

    /// <summary>Breaks words into lines no wider than <paramref name="width"/> points (a long single word gets a
    /// line of its own).</summary>
    public static IReadOnlyList<string> Wrap(string words, double width, double size, bool tamil)
    {
        var lines = new List<string>();
        var line = "";
        foreach (var word in words.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = line.Length == 0 ? word : $"{line} {word}";
            if (line.Length > 0 && Measure(candidate, size, tamil) > width)
            {
                lines.Add(line);
                line = word;
            }
            else
            {
                line = candidate;
            }
        }

        if (line.Length > 0)
        {
            lines.Add(line);
        }

        return lines.Count == 0 ? [""] : lines;
    }

    /// <summary>An estimate of the width of a line in points: Nunito Bold letters average a little over half the
    /// type size; Tamil letters are wider, and their vowel signs take no room of their own.</summary>
    public static double Measure(string text, double size, bool tamil)
    {
        double units = 0;
        foreach (var c in text)
        {
            units += c switch
            {
                ' ' => 0.28,
                >= '\u0BBE' and <= '\u0BCD' => tamil ? 0.35 : 0.3,
                >= '\u0B80' and <= '\u0BFF' => 0.78,
                'm' or 'w' or 'M' or 'W' => 0.85,
                'i' or 'l' or 'j' or '!' or '.' or ',' or '\'' or 'I' => 0.3,
                >= 'A' and <= 'Z' => 0.66,
                _ => 0.55,
            };
        }

        return units * size;
    }

    /// <summary>True when the words have Tamil letters.</summary>
    public static bool IsTamil(string? text) => text?.Any(c => c is >= '\u0B80' and <= '\u0BFF') == true;
}
