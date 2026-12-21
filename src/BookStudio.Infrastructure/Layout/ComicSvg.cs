using System.Globalization;
using System.Text;
using BookStudio.Core.Comics;
using BookStudio.Infrastructure.Imaging;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace BookStudio.Infrastructure.Layout;

/// <summary>One comic page ready to letter: its spec and one picture per panel, in reading order.</summary>
public sealed record ComicLayoutPage(ComicPageSpec Spec, IReadOnlyList<byte[]> Panels);

/// <summary>Draws comic pages as SVG in points: the panels in soft rounded frames, then the app's lettering on top
/// (narration boxes, talk, think and shout bubbles with tails, sound words). Lines and letters stay sharp in the PDF;
/// the AI never paints a word inside the book. Only Nunito and Noto Sans Tamil are used inside SVG: they embed in
/// the PDF there, where Fredoka does not.</summary>
public static class ComicSvg
{
    private const string Ink = "#16151F";
    private const string Paper = "#FFFFFF";
    private const string Caption = "#FFF3C4";
    private const string Sun = "#FFC845";
    private const string TextFont = "Nunito";
    private const string TamilFont = "Noto Sans Tamil";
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

    /// <summary>A panel picture cut to its frame's shape (the middle kept, a little more sky than floor).</summary>
    public static byte[] FitPanel(byte[] picture, double frameWidth, double frameHeight) =>
        ColourPicture.CropToAspect(picture, frameWidth / frameHeight, 0.4, Core.Books.CoverRules.PrintDpi);

    /// <summary>The lettered page and what could not be fitted ("Bubble too full…").</summary>
    public static (string Svg, IReadOnlyList<string> Problems) Page(ComicLayoutPage page)
    {
        var spec = page.Spec;
        var layout = ComicLayouts.For(spec.Layout, spec.Panels.Count);
        var frames = Frames(layout);
        var svg = Start(PageWidth, PageHeight);
        var problems = new List<string>();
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
            var placed = BubblePlacer.Place(spec.Panels[i], x, y, w, h, tamil);
            problems.AddRange(placed.Problems.Select(p => $"Panel {i + 1}: {p}"));
            foreach (var box in placed.Boxes)
            {
                Letter(svg, box, tamil);
            }
        }

        return (svg.Append("</svg>").ToString(), problems);
    }

    /// <summary>The free "Make your own comic" page: four empty frames, each with an empty bubble to fill.</summary>
    public static string MakeYourOwn()
    {
        var frames = Frames(ComicLayouts.For(ComicLayouts.Four, 4));
        var svg = Start(PageWidth, PageHeight);
        foreach (var (x, y, w, h) in frames.Select(f => (f.X, f.Y + 40, f.Width, f.Height - 40)))
        {
            svg.Append(F($"<rect x=\"{x}\" y=\"{y}\" width=\"{w}\" height=\"{h}\" rx=\"{Radius}\" fill=\"{Paper}\" stroke=\"{Ink}\" stroke-width=\"2.4\"/>"));
            var box = new LetteredBox(LetteredBox.Bubble, x + 14, y + 14, w * 0.55, 52, [""], 12, BubbleKind.Talk, x + w * 0.3, y + 95);
            Letter(svg, box, false);
        }

        return svg.Append("</svg>").ToString();
    }

    /// <summary>An SVG page drawn to a PNG (the Gate 2 preview of a lettered page).</summary>
    public static byte[] Preview(string svg, int dpi = 60)
    {
        ColouringBookLayout.EnsureFonts();
        return Document.Create(doc => doc.Page(p =>
        {
            p.Size((float)ComicRules.PageWidthWithBleed, (float)ComicRules.PageHeightWithBleed, Unit.Inch);
            p.Margin(0);
            p.PageColor(QuestPDF.Helpers.Colors.White);
            p.Content().Svg(svg).FitArea();
        })).GenerateImages(new ImageGenerationSettings { RasterDpi = dpi, ImageFormat = ImageFormat.Png }).First();
    }

    private static void Letter(StringBuilder svg, LetteredBox box, bool tamil)
    {
        var font = tamil ? TamilFont : TextFont;
        switch (box.Role)
        {
            case LetteredBox.Narration:
                svg.Append(F($"<rect x=\"{box.X}\" y=\"{box.Y}\" width=\"{box.Width}\" height=\"{box.Height}\" rx=\"4\" fill=\"{Caption}\" stroke=\"{Ink}\" stroke-width=\"1.3\"/>"));
                Lines(svg, box, font, "start", box.X + 7);
                return;
            case LetteredBox.Sound:
                var cx = box.X + box.Width / 2;
                var cy = box.Y + box.Height * 0.8;
                var words = Escape(box.Lines[0]);
                svg.Append(F($"<g transform=\"rotate(-8 {cx} {cy})\">"));
                // The outline is the word drawn in ink a little to every side (stroked text would not embed its font).
                var o = box.FontSize / 12;
                foreach (var (dx, dy) in new[] { (-o, 0d), (o, 0d), (0d, -o), (0d, o), (-o, -o), (o, -o), (-o, o), (o, o) })
                {
                    svg.Append(F($"<text x=\"{cx + dx}\" y=\"{cy + dy}\" font-family=\"{(tamil ? TamilFont : TextFont)}\" font-weight=\"bold\" font-size=\"{box.FontSize}\" text-anchor=\"middle\" fill=\"{Ink}\">{words}</text>"));
                }

                svg.Append(F($"<text x=\"{cx}\" y=\"{cy}\" font-family=\"{(tamil ? TamilFont : TextFont)}\" font-weight=\"bold\" font-size=\"{box.FontSize}\" text-anchor=\"middle\" fill=\"{Sun}\">{words}</text>"));
                svg.Append("</g>");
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

        Lines(svg, box, font, "middle", bx + bw / 2);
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

    private static void Lines(StringBuilder svg, LetteredBox box, string font, string anchor, double x)
    {
        var lineHeight = box.FontSize * 1.25;
        var textHeight = box.Lines.Count * lineHeight;
        var first = box.Y + (box.Height - textHeight) / 2 + box.FontSize * 0.95;
        svg.Append(F($"<text font-family=\"{font}\" font-weight=\"bold\" font-size=\"{box.FontSize}\" fill=\"{Ink}\" text-anchor=\"{anchor}\">"));
        for (var i = 0; i < box.Lines.Count; i++)
        {
            svg.Append(F($"<tspan x=\"{x}\" y=\"{first + i * lineHeight}\">{Escape(box.Lines[i])}</tspan>"));
        }

        svg.Append("</text>");
    }

    private static StringBuilder Start(double width, double height) =>
        new StringBuilder().Append(F($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{width}\" height=\"{height}\" viewBox=\"0 0 {width} {height}\">"));

    private static string F(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    private static string Escape(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
}
