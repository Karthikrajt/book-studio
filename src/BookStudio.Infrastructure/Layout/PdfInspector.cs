using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using BookStudio.Core.Books;

namespace BookStudio.Infrastructure.Layout;

/// <summary>Reads page sizes, fonts and pictures from a PDF made by QuestPDF. It reads the file's object
/// dictionaries as text (QuestPDF doesn't compress them), which is enough for the print checks; it is not a full
/// PDF reader.</summary>
public static partial class PdfInspector
{
    public static PdfFacts Read(byte[] pdf)
    {
        var text = Encoding.Latin1.GetString(pdf);
        var sizes = new List<(double, double)>();
        var objects = IndirectObject().Matches(text).Select(m => DictionaryPart(m.Groups[1].Value)).ToList();
        foreach (var page in objects.Where(o => PageType().IsMatch(o)))
        {
            var box = MediaBox().Match(page);
            if (box.Success)
            {
                var w = Number(box.Groups[3].Value) - Number(box.Groups[1].Value);
                var h = Number(box.Groups[4].Value) - Number(box.Groups[2].Value);
                sizes.Add((Math.Round(w / 72.0, 4), Math.Round(h / 72.0, 4)));
            }
        }

        var fonts = new List<string>();
        var notEmbedded = new List<string>();
        foreach (var descriptor in objects.Where(o => DescriptorType().IsMatch(o)))
        {
            var name = FontName().Match(descriptor) is { Success: true } n ? n.Groups[1].Value : "unknown";
            fonts.Add(name);
            if (!descriptor.Contains("/FontFile", StringComparison.Ordinal))
            {
                notEmbedded.Add(name);
            }
        }

        var images = objects.Count(o => ImageObject().IsMatch(o));
        return new PdfFacts(sizes, fonts.Distinct().ToList(), notEmbedded.Distinct().ToList(), images);
    }

    private static double Number(string value) => double.Parse(value, CultureInfo.InvariantCulture);

    /// <summary>The part of an object before its stream, so picture and font bytes are never searched.</summary>
    private static string DictionaryPart(string body)
    {
        var stream = body.IndexOf("stream", StringComparison.Ordinal);
        return stream < 0 ? body : body[..stream];
    }

    [GeneratedRegex(@"\b\d+\s+\d+\s+obj\b(.*?)\bendobj\b", RegexOptions.Singleline)]
    private static partial Regex IndirectObject();

    [GeneratedRegex(@"/Type\s*/Page(?![s\w])")]
    private static partial Regex PageType();

    [GeneratedRegex(@"/Type\s*/FontDescriptor\b")]
    private static partial Regex DescriptorType();

    [GeneratedRegex(@"/MediaBox\s*\[\s*([-\d.]+)\s+([-\d.]+)\s+([-\d.]+)\s+([-\d.]+)\s*\]")]
    private static partial Regex MediaBox();

    [GeneratedRegex(@"/FontName\s*/(?:[A-Z]{6}\+)?([^\s/>\]]+)")]
    private static partial Regex FontName();

    [GeneratedRegex(@"/Subtype\s*/Image(?![\w])")]
    private static partial Regex ImageObject();
}
