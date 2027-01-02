using System.Globalization;
using System.Text;
using BookStudio.Core.Comics;
using BookStudio.Infrastructure.Imaging;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace BookStudio.Infrastructure.Layout;

/// <summary>One comic page ready to letter: its spec and one picture per panel, in reading order.</summary>
public sealed record ComicLayoutPage(ComicPageSpec Spec, IReadOnlyList<byte[]> Panels);

/// <summary>One lettered line: where its middle (or its start) and its base line are, in points on the page. A sound word
/// is tilted around the point (<paramref name="TiltX"/>, <paramref name="TiltY"/>).</summary>
public sealed record ComicLine(string Words, double X, double Y, double Size, bool Centred, string Colour, double? TiltX = null, double? TiltY = null);

/// <summary>A drawn comic page: the pictures, frames and empty bubbles as SVG, and the words to set on top. The words
/// are not in the SVG because SVG text does not join Tamil letters with their vowel signs; the PDF's own text does.</summary>
public sealed record ComicSheet(string Svg, IReadOnlyList<ComicLine> Words, double Width, double Height)
{
    /// <summary>The page without its white edge, for home paper, which has the printer's margin already.</summary>
    public ComicSheet WithoutMargin()
    {
        var edge = ComicRules.Margin * 72 - 3;
        var (width, height) = (Width - 2 * edge, Height - 2 * edge);
        var whole = ComicSvg.Head(0, 0, Width, Height);
        return Svg.StartsWith(whole, StringComparison.Ordinal)
            ? new ComicSheet(ComicSvg.Head(edge, edge, width, height) + Svg[whole.Length..], [.. Words.Select(w => w with { X = w.X - edge, Y = w.Y - edge, TiltX = w.TiltX - edge, TiltY = w.TiltY - edge })], width, height)
            : this;
    }
}

/// <summary>Draws comic pages in points: the panels in soft rounded frames, then the app's lettering on top
/// (narration boxes, talk, think and shout bubbles with tails, sound words). Lines and letters stay sharp in the PDF;
/// the AI never paints a word inside the book.</summary>
public static class ComicSvg
{
    private const string Ink = "#16151F";
    private const string Paper = "#FFFFFF";
    private const string Caption = "#FFF3C4";
    private const string Sun = "#FFC845";
    private const string TextFont = "Nunito";
    private const string TamilFont = "Noto Sans Tamil";

    /// <summary>From the top of a line of text to its base line, in type sizes (the fonts' own measures).</summary>
    private const double TextRise = 1.011;
    private const double TamilRise = 0.87;
    private const double Gutter = 9;
    private const double Radius = 16;

    public static double PageWidth => ComicRules.PageWidthWithBleed * 72;
    public static double PageHeight => ComicRules.PageHeightWithBleed * 72;
    private static double Margin => ComicRules.Margin * 72;

    /// <summary>The frames of a layout in points on the page.</summary>
    public static IReadOnlyList<(double X, double Y, double Width, double Height)> Frames(ComicLayout layout)
    {
        var (aw, ah) = (PageWidth - 2 * Margin, PageHeight - 2 * Margin);
        return layout.Frames().Select(f => (
            Margin + f.X * aw + (f.X > 0 ? Gutter / 2 : 0),
            Margin + f.Y * ah + (f.Y > 0 ? Gutter / 2 : 0),
            f.Width * aw - (f.X > 0 ? Gutter / 2 : 0) - (f.X + f.Width < 0.999 ? Gutter / 2 : 0),
            f.Height * ah - (f.Y > 0 ? Gutter / 2 : 0) - (f.Y + f.Height < 0.999 ? Gutter / 2 : 0))).ToList();
    }

    /// <summary>A panel picture cut to its frame's shape. What is too tall comes off the floor, never off the sky: the
    /// bubbles need the sky, and the heads are near it.</summary>
    public static byte[] FitPanel(byte[] picture, double frameWidth, double frameHeight) =>
        ColourPicture.CropToAspect(picture, frameWidth / frameHeight, 0, Core.Books.CoverRules.PrintDpi);

    /// <summary>The lettered page and what could not be fitted ("Bubble too full…").</summary>
    public static (ComicSheet Sheet, IReadOnlyList<string> Problems) Page(ComicLayoutPage page)
    {
        var spec = page.Spec;
        var layout = ComicLayouts.For(spec.Layout, spec.Panels.Count);
        var frames = Frames(layout);
        var svg = Start(PageWidth, PageHeight);
        var problems = new List<string>();
        var words = new List<ComicLine>();
        var tamil = BubblePlacer.IsTamil(string.Join(" ", spec.AllWords()));

        for (var i = 0; i < frames.Count; i++)
        {
            var (x, y, w, h) = frames[i];
            svg.Append(F($"<clipPath id=\"p{i}\"><rect x=\"{x}\" y=\"{y}\" width=\"{w}\" height=\"{h}\" rx=\"{Radius}\"/></clipPath>"));
            if (i < page.Panels.Count)
            {
                svg.Append(F($"<image x=\"{x}\" y=\"{y}\" width=\"{w}\" height=\"{h}\" preserveAspectRatio=\"xMidYMid slice\" clip-path=\"url(#p{i})\" href=\"data:image/png;base64,{Convert.ToBase64String(page.Panels[i])}\"/>"));
            }

            svg.Append(F($"<rect x=\"{x}\" y=\"{y}\" width=\"{w}\" height=\"{h}\" rx=\"{Radius}\" fill=\"none\" stroke=\"{Ink}\" stroke-width=\"2.4\"/>"));
        }

        for (var i = 0; i < frames.Count && i < spec.Panels.Count; i++)
        {
            var (x, y, w, h) = frames[i];
            var placed = BubblePlacer.Place(spec.Panels[i], x, y, w, h, tamil, i < page.Panels.Count ? BusyAreas.Of(page.Panels[i]) : null);
            problems.AddRange(placed.Problems.Select(p => $"Panel {i + 1}: {p}"));
            foreach (var box in placed.Boxes)
            {
                Letter(svg, words, box);
            }
        }

        return (new ComicSheet(svg.Append("</svg>").ToString(), words, PageWidth, PageHeight), problems);
    }

    /// <summary>The free "Make your own comic" page: four empty frames, each with an empty bubble to fill.</summary>
    public static ComicSheet MakeYourOwn()
    {
        var frames = Frames(ComicLayouts.For(ComicLayouts.Four, 4));
        var svg = Start(PageWidth, PageHeight);
        foreach (var (x, y, w, h) in frames.Select(f => (f.X, f.Y + 40, f.Width, f.Height - 40)))
        {
            svg.Append(F($"<rect x=\"{x}\" y=\"{y}\" width=\"{w}\" height=\"{h}\" rx=\"{Radius}\" fill=\"{Paper}\" stroke=\"{Ink}\" stroke-width=\"2.4\"/>"));
            var box = new LetteredBox(LetteredBox.Bubble, x + 14, y + 14, w * 0.55, 52, [""], 12, BubbleKind.Talk, x + w * 0.3, y + 95);
            Letter(svg, [], box);
        }

        return new ComicSheet(svg.Append("</svg>").ToString(), [], PageWidth, PageHeight);
    }

    /// <summary>Puts a page into a PDF container, as large as fits.</summary>
    public static void Draw(this IContainer container, ComicSheet sheet)
    {
        var tamil = BubblePlacer.IsTamil(string.Concat(sheet.Words.Select(w => w.Words)));
        container.ScaleToFit().Width((float)sheet.Width).Height((float)sheet.Height).Layers(layers =>
        {
            layers.PrimaryLayer().Svg(sheet.Svg).FitArea();
            foreach (var line in sheet.Words)
            {
                // Each line stands in a box wider than it, so it never wraps; the base line lands on Y.
                var width = (float)(BubblePlacer.Measure(line.Words, line.Size, tamil) * 1.3 + 40);
                var (tiltX, tiltY) = (line.TiltX ?? 0, line.TiltY ?? 0);
                var at = layers.Layer().OffsetX((float)tiltX).OffsetY((float)tiltY);
                if (line.TiltX is not null)
                {
                    at = at.Rotate(-8);
                }

                var box = at.OffsetX((float)(line.X - tiltX) - (line.Centred ? width / 2 : 0)).OffsetY((float)(line.Y - tiltY - line.Size * (tamil ? TamilRise : TextRise)))
                    .Unconstrained().Width(width);
                (line.Centred ? box.AlignCenter() : box).Text(line.Words)
                    .FontFamily(tamil ? [TamilFont, TextFont] : [TextFont, TamilFont]).Bold().FontSize((float)line.Size).LineHeight(1).FontColor(line.Colour);
            }
        });
    }

    /// <summary>A page drawn to a PNG (the Gate 2 preview of a lettered page).</summary>
    public static byte[] Preview(ComicSheet sheet, int dpi = 60)
    {
        ColouringBookLayout.EnsureFonts();
        return Document.Create(doc => doc.Page(p =>
        {
            p.Size((float)ComicRules.PageWidthWithBleed, (float)ComicRules.PageHeightWithBleed, Unit.Inch);
            p.Margin(0);
            p.PageColor(QuestPDF.Helpers.Colors.White);
            p.Content().Draw(sheet);
        })).GenerateImages(new ImageGenerationSettings { RasterDpi = dpi, ImageFormat = ImageFormat.Png }).First();
    }

    private static void Letter(StringBuilder svg, List<ComicLine> words, LetteredBox box)
    {
        switch (box.Role)
        {
            case LetteredBox.Narration:
                svg.Append(F($"<rect x=\"{box.X}\" y=\"{box.Y}\" width=\"{box.Width}\" height=\"{box.Height}\" rx=\"4\" fill=\"{Caption}\" stroke=\"{Ink}\" stroke-width=\"1.3\"/>"));
                Lines(words, box, centred: false, box.X + 7);
                return;
            case LetteredBox.Sound:
                var cx = box.X + box.Width / 2;
                var cy = box.Y + box.Height * 0.8;
                // The outline is the word set in ink a little to every side.
                var o = box.FontSize / 12;
                foreach (var (dx, dy) in new[] { (-o, 0d), (o, 0d), (0d, -o), (0d, o), (-o, -o), (o, -o), (-o, o), (o, o) })
                {
                    words.Add(new ComicLine(box.Lines[0], cx + dx, cy + dy, box.FontSize, Centred: true, Ink, cx, cy));
                }

                words.Add(new ComicLine(box.Lines[0], cx, cy, box.FontSize, Centred: true, Sun, cx, cy));
                return;
        }

        var (bx, by, bw, bh) = (box.X, box.Y, box.Width, box.Height);
        var below = box.TailY > by + bh;
        var baseY = below ? by + bh - 1.5 : by + 1.5;
        var baseX = Math.Clamp(box.TailX, bx + bw * 0.25, bx + bw * 0.75);
        var tail = F($"M {baseX - 8} {baseY} L {box.TailX} {box.TailY} L {baseX + 8} {baseY} Z");
        switch (box.Kind)
        {
            case BubbleKind.Think:
                svg.Append(F($"<rect x=\"{bx}\" y=\"{by}\" width=\"{bw}\" height=\"{bh}\" rx=\"{bh / 2}\" fill=\"{Paper}\" stroke=\"{Ink}\" stroke-width=\"1.6\"/>"));
                var (dx, dy) = (box.TailX - baseX, box.TailY - (below ? by + bh : by));
                svg.Append(F($"<circle cx=\"{baseX + dx * 0.3}\" cy=\"{(below ? by + bh : by) + dy * 0.3}\" r=\"5\" fill=\"{Paper}\" stroke=\"{Ink}\" stroke-width=\"1.4\"/>"));
                svg.Append(F($"<circle cx=\"{baseX + dx * 0.75}\" cy=\"{(below ? by + bh : by) + dy * 0.75}\" r=\"3\" fill=\"{Paper}\" stroke=\"{Ink}\" stroke-width=\"1.2\"/>"));
                break;
            case BubbleKind.Shout:
                svg.Append(F($"<path d=\"{tail}\" fill=\"{Paper}\" stroke=\"{Ink}\" stroke-width=\"1.8\" stroke-linejoin=\"round\"/>"));
                svg.Append(F($"<path d=\"{Spikes(bx, by, bw, bh)}\" fill=\"{Paper}\" stroke=\"{Ink}\" stroke-width=\"1.8\" stroke-linejoin=\"round\"/>"));
                svg.Append(F($"<path d=\"{tail}\" fill=\"{Paper}\" stroke=\"none\" transform=\"translate(0 {(below ? -2.2 : 2.2)})\"/>"));
                break;
            default:
                svg.Append(F($"<path d=\"{tail}\" fill=\"{Paper}\" stroke=\"{Ink}\" stroke-width=\"1.6\" stroke-linejoin=\"round\"/>"));
                svg.Append(F($"<rect x=\"{bx}\" y=\"{by}\" width=\"{bw}\" height=\"{bh}\" rx=\"{Math.Min(bh / 2, 22)}\" fill=\"{Paper}\" stroke=\"{Ink}\" stroke-width=\"1.6\"/>"));
                svg.Append(F($"<path d=\"{tail}\" fill=\"{Paper}\" stroke=\"none\" transform=\"translate(0 {(below ? -2.2 : 2.2)})\"/>"));
                break;
        }

        Lines(words, box, centred: true, bx + bw / 2);
    }

    /// <summary>A spiky outline around a shout bubble's box.</summary>
    private static string Spikes(double x, double y, double w, double h)
    {
        var (cx, cy) = (x + w / 2, y + h / 2);
        var points = new List<string>();
        const int spikes = 14;
        for (var i = 0; i < spikes * 2; i++)
        {
            var a = Math.PI * i / spikes;
            var r = i % 2 == 0 ? 1.18 : 0.98;
            points.Add(F($"{cx + Math.Cos(a) * w / 2 * r * 1.02} {cy + Math.Sin(a) * h / 2 * r * 1.12}"));
        }

        return "M " + string.Join(" L ", points) + " Z";
    }

    private static void Lines(List<ComicLine> words, LetteredBox box, bool centred, double x)
    {
        var lineHeight = box.FontSize * 1.25;
        var textHeight = box.Lines.Count * lineHeight;
        var first = box.Y + (box.Height - textHeight) / 2 + box.FontSize * 0.95;
        words.AddRange(box.Lines.Select((line, i) => new ComicLine(line, x, first + i * lineHeight, box.FontSize, centred, Ink)).Where(l => l.Words.Length > 0));
    }

    private static StringBuilder Start(double width, double height) => new(Head(0, 0, width, height));

    /// <summary>The opening tag of a page that shows the given part of the drawing.</summary>
    internal static string Head(double left, double top, double width, double height) =>
        F($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{width}\" height=\"{height}\" viewBox=\"{left} {top} {width} {height}\">");

    private static string F(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
}
