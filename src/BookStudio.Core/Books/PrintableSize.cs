namespace BookStudio.Core.Books;

/// <summary>A home-printer paper size for the printable PDF sold on Etsy. Buyers print on US Letter (North
/// America) or A4 (most other countries), so every printable is laid out for each size, not shrunk to fit.</summary>
/// <param name="Key">Short name used in file names ("letter", "a4").</param>
/// <param name="Name">What the owner and buyers see ("US Letter", "A4").</param>
public sealed record PrintableSize(string Key, string Name, double WidthInches, double HeightInches)
{
    public static readonly PrintableSize Letter = new("letter", "US Letter", 8.5, 11);

    /// <summary>210 × 297 mm.</summary>
    public static readonly PrintableSize A4 = new("a4", "A4", 210 / 25.4, 297 / 25.4);

    /// <summary>Every size a printable is made in. Letter first: it keeps the original file name.</summary>
    public static IReadOnlyList<PrintableSize> All { get; } = [Letter, A4];

    public double Aspect => WidthInches / HeightInches;

    /// <summary>The size whose file a path names, from <c>printable.pdf</c> (Letter) or <c>printable-a4.pdf</c>.</summary>
    public static PrintableSize? ForKey(string key) => All.FirstOrDefault(s => s.Key == key);
}
