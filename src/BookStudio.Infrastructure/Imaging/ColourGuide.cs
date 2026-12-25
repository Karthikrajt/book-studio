using BookStudio.Core.Books;
using StbImageSharp;

namespace BookStudio.Infrastructure.Imaging;

/// <summary>One colour of a page's guide: its name and the shade used in the picture (hex).</summary>
public sealed record GuideColour(string Name, string Hex);

/// <summary>Reads the main colours of a picture, for the colour guide next to the page to colour. The app does this
/// itself: no AI call, and the guide always matches the picture.</summary>
public static class ColourGuide
{
    /// <summary>A colour on less of the picture than this is left out.</summary>
    private const double MinShare = 0.006;

    /// <summary>The kinds of colour, in the order of the names in Settings.</summary>
    private enum Kind
    {
        Red, Orange, Yellow, LightGreen, Green, LightBlue, Blue, Purple, Pink, Brown, Peach, Grey,
    }

    public static readonly int Kinds = Enum.GetValues<Kind>().Length;

    /// <param name="names">A name for each kind, in order: red, orange, yellow, light green, green, light blue, blue, purple, pink, brown, peach, grey.</param>
    public static IReadOnlyList<GuideColour> From(byte[] picture, IReadOnlyList<string> names)
    {
        var (w, h, rgb) = ColourTrace.Shrink(ImageResult.FromMemory(picture, ColorComponents.RedGreenBlue), 256);
        var sums = new long[Kinds, 4];
        for (var i = 0; i < w * h; i++)
        {
            var (r, g, b) = (rgb[i * 3], rgb[i * 3 + 1], rgb[i * 3 + 2]);
            // Only the inside of a shape counts: where a colour meets an outline the pixels mix into a shade of their own.
            var (x, y) = (i % w, i / w);
            if ((x > 0 && ColourTrace.Differs(rgb, i, i - 1)) || (x < w - 1 && ColourTrace.Differs(rgb, i, i + 1))
                || (y > 0 && ColourTrace.Differs(rgb, i, i - w)) || (y < h - 1 && ColourTrace.Differs(rgb, i, i + w))
                || KindOf(r, g, b) is not { } kind)
            {
                continue;
            }

            sums[(int)kind, 0] += r;
            sums[(int)kind, 1] += g;
            sums[(int)kind, 2] += b;
            sums[(int)kind, 3]++;
        }

        return [.. Enumerable.Range(0, Kinds)
            .Where(k => k < names.Count && sums[k, 3] >= MinShare * w * h)
            .OrderByDescending(k => sums[k, 3])
            .Take(ColourExample.MaxGuideColours)
            .Order()
            .Select(k => new GuideColour(names[k], $"#{sums[k, 0] / sums[k, 3]:X2}{sums[k, 1] / sums[k, 3]:X2}{sums[k, 2] / sums[k, 3]:X2}"))];
    }

    /// <summary>The kind of colour, or null for white paper and black lines.</summary>
    private static Kind? KindOf(byte r, byte g, byte b)
    {
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
        var bright = max / 255;
        var strong = max == 0 ? 0 : (max - min) / max;
        if (bright < 0.33)
        {
            return null;
        }

        if (strong < 0.12)
        {
            return bright > 0.88 ? null : Kind.Grey;
        }

        var hue = max == min ? 0
            : max == r ? 60 * ((g - b) / (max - min))
            : max == g ? 60 * ((b - r) / (max - min) + 2)
            : 60 * ((r - g) / (max - min) + 4);
        hue = hue < 0 ? hue + 360 : hue;
        return hue switch
        {
            < 14 or >= 345 => strong < 0.55 && bright > 0.75 ? Kind.Pink : bright < 0.55 ? Kind.Brown : Kind.Red,
            < 42 => bright < 0.72 ? Kind.Brown : strong < 0.5 ? Kind.Peach : Kind.Orange,
            < 68 => bright < 0.55 ? Kind.Green : Kind.Yellow,
            < 165 => bright > 0.72 && strong < 0.62 ? Kind.LightGreen : Kind.Green,
            < 255 => bright > 0.72 && strong < 0.6 ? Kind.LightBlue : Kind.Blue,
            < 290 => Kind.Purple,
            _ => bright < 0.55 ? Kind.Purple : Kind.Pink,
        };
    }
}
