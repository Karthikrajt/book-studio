using System.Globalization;
using System.Text;
using BookStudio.Core.Books;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Imaging;
using QuestPDF.Drawing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace BookStudio.Infrastructure.Layout;

/// <summary>What the layout needs to know about a book.</summary>
/// <param name="CoverColour">The cover's background colour (hex), from <see cref="CoverColours"/>.</param>
/// <param name="Logo">The company logo (PNG or JPEG), or null when none was uploaded.</param>
/// <param name="CoverIndex">Which drawing (0-based) goes on the front cover.</param>
public sealed record LayoutBook(
    string Title,
    string? Subtitle,
    string PenName,
    string AgeRange,
    int Year,
    AiDisclosure Disclosure,
    IReadOnlyList<byte[]> Drawings,
    string BackCoverText,
    string CoverColour = "#1F5FA8",
    byte[]? Logo = null,
    int CoverIndex = 0,
    BookStudio.Infrastructure.Settings.BookTexts? Texts = null)
{
    /// <summary>The printed wording, from Settings.</summary>
    public BookStudio.Infrastructure.Settings.BookTexts Words => Texts ?? new();

    public byte[] CoverDrawing => CoverArt ?? Drawings[Math.Clamp(CoverIndex, 0, Drawings.Count - 1)];

    private bool? logoCutOut;

    /// <summary>True when the logo has a see-through background (a round badge, say): it is then printed larger
    /// and on its own, without the white card that a logo on a white box needs.</summary>
    public bool LogoCutOut => logoCutOut ??= Logo is not null && BookStudio.Infrastructure.Imaging.LogoImage.HasClearCorners(Logo);

    /// <summary>The full-colour cover picture, used on the front instead of a page drawing when set.</summary>
    public byte[]? CoverArt { get; init; }

    /// <summary>The heading and fact printed with each drawing, in the same order as <see cref="Drawings"/>.</summary>
    public IReadOnlyList<LayoutPage> Pages { get; init; } = [];

    /// <summary>The "What's inside" checklist on the back cover, already filled in.</summary>
    public IReadOnlyList<string> BackBullets { get; init; } = [];

    /// <summary>This book's own words on the printable's welcome page, certificate and goodbye page.</summary>
    public PrintableWords Printable { get; init; } = new();

    /// <summary>The brand's heroes star in the book, so they say goodbye in the printable.</summary>
    public bool WithHeroes { get; init; }

    /// <summary>Leave the back of every drawing blank.</summary>
    public bool BlankBacks { get; init; } = true;

    /// <summary>The cover picture fills the whole front (and, washed out, the back), with the words on cards on top.</summary>
    public bool FullPicture { get; init; }

    /// <summary>The cover picture already has the brand, series, title and subtitle painted in: the front then
    /// prints only the logo, the ages badge and the author.</summary>
    public bool WordsInPicture { get; init; }

    /// <summary>The series name, printed on a ribbon on the front. Null prints none.</summary>
    public string? Series { get; init; }

    /// <summary>The paper type (see <see cref="PrintSpec.Papers"/>), which sets the spine width.</summary>
    public string Paper { get; init; } = PrintSpec.WhitePaper;

    /// <summary>"Author: …" on the front. Null prints none.</summary>
    public string? Author { get; init; }

    /// <summary>The social-media name in the follow box on the back. Null with no <see cref="FollowQr"/> hides the box.</summary>
    public string? FollowHandle { get; init; }

    /// <summary>A QR code (PNG) for the follow box, or null.</summary>
    public byte[]? FollowQr { get; init; }

    /// <summary>The front cover's trim size in inches. Colouring books are 8.5 × 11; picture story books are square.</summary>
    public double TrimWidth { get; init; } = PrintSpec.TrimWidth;
    public double TrimHeight { get; init; } = PrintSpec.TrimHeight;

    /// <summary>The interior page count the spine is sized for. Null counts the colouring-book pages.</summary>
    public int? InteriorPageCount { get; init; }

    /// <summary>Spine width per page in inches. Null uses <see cref="Paper"/>.</summary>
    public double? SpinePerPage { get; init; }

    /// <summary>The interior page count the cover is made for.</summary>
    public int CoverInteriorPages => InteriorPageCount ?? PrintSpec.InteriorPages(Drawings.Count, BlankBacks, AnswerPages);

    /// <summary>The full cover (back, spine, front) with bleed, in inches.</summary>
    public (double Width, double Height) CoverSize =>
        (PrintSpec.Bleed + TrimWidth + SpineWidth + TrimWidth + PrintSpec.Bleed, PrintSpec.Bleed + TrimHeight + PrintSpec.Bleed);

    public double SpineWidth => SpinePerPage is { } perPage ? CoverInteriorPages * perPage : PrintSpec.SpineWidth(CoverInteriorPages, Paper);

    /// <summary>For a "how to draw" book: each drawing is a step sheet, printed as numbered steps with a "Now you
    /// try!" box. Null for a colouring book.</summary>
    public StepLayout? Steps { get; init; }

    /// <summary>An activity book (Phase 21): each page is a puzzle picture with its title and instruction, and the
    /// answers are printed at the back.</summary>
    public bool Activity { get; init; }

    /// <summary>A colouring book with examples (Phase 33): the finished colour picture of each drawing, printed small at the
    /// top of its page. Empty for every other book.</summary>
    public IReadOnlyList<LayoutExample> Examples { get; init; } = [];

    /// <summary>The answer pictures of an activity book, with the number of the puzzle they belong to.</summary>
    public IReadOnlyList<LayoutAnswer> Answers { get; init; } = [];

    /// <summary>How many pages the answers section takes.</summary>
    public int AnswerPages => BookStudio.Core.Activities.ActivityRules.AnswerPages(Answers.Count);

    /// <summary>True when the front shows the full-picture design.</summary>
    public bool FullPictureFront => FullPicture && CoverArt is not null;

    public LayoutPage PageAt(int index) => index < Pages.Count ? Pages[index] : new LayoutPage(null, null);
}

/// <summary>The words printed with one drawing. Null leaves them out.</summary>
public sealed record LayoutPage(string? Heading, string? Fact);

/// <summary>The finished colour picture of one drawing and the colours of its guide.</summary>
public sealed record LayoutExample(byte[] Coloured, IReadOnlyList<GuideColour> Guide);

/// <summary>One answer in an activity book's answers section: the answer picture and the puzzle's number.</summary>
public sealed record LayoutAnswer(int Number, byte[] Picture);

/// <summary>How a "how to draw" page is printed: <paramref name="Count"/> steps cut from the step sheet, and a
/// dotted copy of the finished drawing to trace when <paramref name="Trace"/> is set.</summary>
public sealed record StepLayout(int Count, bool Trace);

/// <summary>Builds the files for a colouring book: the KDP print interior (8.5 × 11 in, each drawing on
/// its own page, with a heading, a "Did you know?" fact and usually a blank back), the full paperback cover
/// with spine, and a printable PDF for Etsy.</summary>
public static class ColouringBookLayout
{
    private const string TitleFont = "Fredoka";
    private const string TextFont = "Nunito";

    /// <summary>Used for any letter the book fonts don't have, such as Tamil (Noto Sans Tamil, SIL OFL).</summary>
    private const string TamilFont = "Noto Sans Tamil";
    private const string Ink = "#1E1B2E";

    /// <summary>The printable's own pages use only this, so a home printer needs no colour ink.</summary>
    private const string Black = "#1A1A1A";
    private const string Sun = "#FFC845";
    private const string SoftLine = "#C9C5D6";
    private const string FactPaper = "#FFF8E6";

    static ColouringBookLayout()
    {
        // QuestPDF Community licence: free for individuals and businesses under $1M a year.
        QuestPDF.Settings.License = LicenseType.Community;

        // The book fonts ship inside this assembly, so the server needs no fonts installed.
        var assembly = typeof(ColouringBookLayout).Assembly;
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.EndsWith(".ttf", StringComparison.Ordinal)))
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            FontManager.RegisterFontFromStream(stream);
        }
    }

    /// <summary>Registers the book fonts (the static constructor runs once), for other layouts that use them.</summary>
    internal static void EnsureFonts()
    {
    }

    private static PageSize Trim => new((float)PrintSpec.TrimWidth, (float)PrintSpec.TrimHeight, Unit.Inch);

    /// <summary>The KDP print interior. No bleed: drawings stay inside the safe margins.</summary>
    public static byte[] Interior(LayoutBook book)
    {
        var withExamples = book.Examples.Count > 0;
        var totalPages = withExamples ? ColourExample.InteriorPages(book.Drawings.Count) : PrintSpec.InteriorPages(book.Drawings.Count, book.BlankBacks, book.AnswerPages);
        var used = withExamples ? totalPages : PrintSpec.FrontMatter(book.BlankBacks) + book.Drawings.Count * (book.BlankBacks ? 2 : 1) + book.AnswerPages + 1;

        return Document.Create(doc =>
        {
            // 1. Title page, with the logo and a name line.
            doc.Page(page =>
            {
                Setup(page, 0.9f);
                page.Content().AlignMiddle().Column(col =>
                {
                    col.Spacing(14);
                    if (book.Logo is not null)
                    {
                        col.Item().AlignCenter().Height(book.LogoCutOut ? 1.7f : 1.1f, Unit.Inch).Image(book.Logo).FitArea();
                    }

                    col.Item().PaddingTop(10).AlignCenter().Text(book.Title).FontFamily(TitleFont, TamilFont).FontSize(40).Bold().FontColor(Ink);
                    if (!string.IsNullOrWhiteSpace(book.Subtitle))
                    {
                        col.Item().AlignCenter().Text(book.Subtitle).FontSize(16).FontColor(Ink);
                    }

                    col.Item().AlignCenter().Text(book.PenName).FontSize(13).FontColor("#5C5870");
                    col.Item().PaddingTop(50).PaddingHorizontal(0.4f, Unit.Inch)
                        .Border(2).BorderColor(book.CoverColour).CornerRadius(18).Padding(22).Column(name =>
                        {
                            name.Spacing(18);
                            name.Item().AlignCenter().Text(book.Words.BelongsTo).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(18).FontColor(book.CoverColour);
                            name.Item().PaddingHorizontal(30).Height(26).BorderBottom(1.5f).BorderColor(SoftLine);
                        });
                });
            });

            // 2. Copyright page, with the AI-use statement.
            doc.Page(page =>
            {
                Setup(page, 1f);
                page.Content().AlignBottom().Column(col =>
                {
                    col.Spacing(8);
                    if (book.Logo is not null)
                    {
                        col.Item().Height(0.6f, Unit.Inch).AlignLeft().Image(book.Logo).FitArea();
                    }

                    col.Item().Text(book.Title).FontSize(11).Bold();
                    col.Item().Text($"Copyright © {book.Year} {book.PenName}. All rights reserved.").FontSize(10);
                    col.Item().Text(book.Words.CopyrightNote).FontSize(10);
                    col.Item().Text($"{book.Words.AboutBook} {Statement(book)}").FontSize(10);
                    col.Item().Text(book.Words.Tip).FontSize(10);
                });
            });

            // 3. Colour-test page, so children can try their pens first, then (usually) its blank back.
            doc.Page(page =>
            {
                Setup(page, 0.9f);
                page.Content().Column(col =>
                {
                    col.Spacing(10);
                    col.Item().AlignCenter().Text(book.Words.ColourTestHeading).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(28).FontColor(book.CoverColour);
                    col.Item().AlignCenter().Text(book.Words.ColourTestLine).FontSize(12).FontColor("#5C5870");
                    col.Item().PaddingTop(16).Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn();
                            c.RelativeColumn();
                            c.RelativeColumn();
                            c.RelativeColumn();
                        });
                        for (var i = 0; i < 20; i++)
                        {
                            table.Cell().Padding(7).Height(0.95f, Unit.Inch).Border(1.5f).BorderColor(SoftLine).CornerRadius(12);
                        }
                    });
                });
            });
            if (book.BlankBacks)
            {
                BlankPage(doc);
            }

            // 4. Each drawing on its own page with its heading and fact; a blank back stops markers bleeding through.
            for (var i = 0; i < book.Drawings.Count; i++)
            {
                var number = i + 1;
                doc.Page(page =>
                {
                    Setup(page, 0.6f);
                    page.Content().Element(e => DrawingPage(e, book, number - 1, 0.18f));
                    page.Footer().PaddingTop(6).AlignCenter().Text(number.ToString(CultureInfo.InvariantCulture)).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(10).FontColor("#8A869A");
                });
                if (book.BlankBacks)
                {
                    BlankPage(doc);
                }
            }

            // Pages to draw a character of your own, which also bring a long book to KDP's cheaper colour printing.
            for (var i = 0; withExamples && i < ColourExample.DrawYourOwnPages(book.Drawings.Count); i++)
            {
                doc.Page(page =>
                {
                    Setup(page, 0.6f);
                    page.Content().Element(e => DrawYourOwnPage(e, book));
                });
            }

            // An activity book's answers, before the certificate.
            AnswersPages(doc, book, null);

            // 5. A certificate to finish, then blank pages up to KDP's minimum and an even count.
            doc.Page(page =>
            {
                Setup(page, 0.9f);
                page.Content().Border(3).BorderColor(book.CoverColour).CornerRadius(28).Padding(0.5f, Unit.Inch).AlignMiddle().Column(col =>
                {
                    col.Spacing(18);
                    col.Item().AlignCenter().Text(book.Words.ClosingHeading).FontFamily(TitleFont, TamilFont).Bold().FontSize(44).FontColor(book.CoverColour);
                    col.Item().AlignCenter().Text(book.Words.ClosingLine).FontSize(16);
                    col.Item().AlignCenter().Text(book.Title).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(22).FontColor(Ink);
                    col.Item().PaddingTop(30).AlignCenter().Text(book.Words.AwardedTo).FontSize(13).FontColor("#5C5870");
                    col.Item().PaddingHorizontal(60).Height(26).BorderBottom(1.5f).BorderColor(SoftLine);
                    col.Item().PaddingTop(10).AlignCenter().Text("Date").FontSize(13).FontColor("#5C5870");
                    col.Item().PaddingHorizontal(120).Height(26).BorderBottom(1.5f).BorderColor(SoftLine);
                    if (book.Logo is not null)
                    {
                        col.Item().PaddingTop(24).AlignCenter().Height(book.LogoCutOut ? 1.1f : 0.7f, Unit.Inch).Image(book.Logo).FitArea();
                    }

                    if (!string.IsNullOrWhiteSpace(book.Words.BrandTagline))
                    {
                        col.Item().AlignCenter().Text(book.Words.BrandTagline).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(13).FontColor(book.CoverColour);
                    }
                });
            });
            for (var i = used; i < totalPages; i++)
            {
                BlankPage(doc);
            }
        }).GeneratePdf();
    }

    /// <summary>The full paperback cover: back, spine and front, with 0.125 in bleed on every side.</summary>
    public static byte[] Cover(LayoutBook book) => Document.Create(doc => CoverPage(doc, book)).GeneratePdf();

    private static void CoverPage(IDocumentContainer doc, LayoutBook book)
    {
        var interiorPages = book.CoverInteriorPages;
        var (width, height) = book.CoverSize;
        var spine = (float)book.SpineWidth;
        var panel = (float)(book.TrimWidth + PrintSpec.Bleed);
        var bleed = (float)PrintSpec.Bleed;

        doc.Page(page =>
        {
            page.Size(new PageSize((float)width, (float)height, Unit.Inch));
            page.DefaultTextStyle(t => t.FontFamily(TextFont, TamilFont));
            page.Content().Row(row =>
            {
                row.ConstantItem(panel, Unit.Inch).Element(e => Back(e, book, bleed));

                // Spine: text only when the book is thick enough (KDP: 79+ pages).
                row.ConstantItem(spine, Unit.Inch).Background(Darken(book.CoverColour, 0.25)).AlignMiddle().AlignCenter().Element(e =>
                {
                    if (interiorPages >= PrintSpec.MinPagesForSpineText)
                    {
                        e.RotateLayoutClockwise().Text($"{book.Title} · {book.PenName}").FontFamily(TitleFont, TamilFont).SemiBold().FontSize(9).FontColor(Colors.White);
                    }
                });

                row.ConstantItem(panel, Unit.Inch).Element(e => Front(e, book, bleed));
            });
        });
    }

    /// <summary>The whole paperback cover (back, spine, front) as a small PNG, to check on a phone.</summary>
    public static byte[] FullCoverImage(LayoutBook book, int dpi = 50)
    {
        var pdfImages = Document.Create(doc => CoverPage(doc, book)).GenerateImages(new ImageGenerationSettings { RasterDpi = dpi, ImageFormat = ImageFormat.Png });
        return pdfImages.First();
    }

    /// <summary>The front cover alone as a PNG, for the app's screens and store listings.</summary>
    public static byte[] FrontCoverImage(LayoutBook book, int dpi = 150)
    {
        var images = Document.Create(doc => doc.Page(page =>
        {
            page.Size(new PageSize((float)book.TrimWidth, (float)book.TrimHeight, Unit.Inch));
            page.DefaultTextStyle(t => t.FontFamily(TextFont, TamilFont));
            page.Content().Element(e => Front(e, book, 0));
        })).GenerateImages(new ImageGenerationSettings { RasterDpi = dpi, ImageFormat = ImageFormat.Png });
        return images.First();
    }

    /// <summary>A printable PDF for Etsy on US Letter paper: one drawing per page, no blank backs.</summary>
    public static byte[] Printable(LayoutBook book) => Printable(book, PrintableSize.Letter);

    /// <summary>A printable PDF for Etsy on one home-printer paper size: the front cover laid out for that paper
    /// (edge to edge, never shrunk with white strips), then one drawing per page, no blank backs. For a
    /// full-picture front, <see cref="LayoutBook.CoverArt"/> should already be cut to the paper's shape.</summary>
    public static byte[] Printable(LayoutBook book, PrintableSize size)
    {
        var paper = new PageSize((float)size.WidthInches, (float)size.HeightInches, Unit.Inch);
        var certificate = !GrownUps.Are(book.AgeRange);
        var pages = 2 + book.Drawings.Count + book.AnswerPages + (certificate ? 1 : 0) + 1;
        return Document.Create(doc =>
        {
            PrintableCover(doc, book, size, paper);
            PrintableEndPage(doc, book, paper, e => WelcomePage(e, book, size, pages));
            for (var i = 0; i < book.Drawings.Count; i++)
            {
                PrintableSheet(doc, book, i, paper, i + 3);
            }

            AnswersPages(doc, book, paper);
            if (certificate)
            {
                PrintableEndPage(doc, book, paper, e => CertificatePage(e, book));
            }

            PrintableEndPage(doc, book, paper, e => GoodbyePage(e, book));
        }).GeneratePdf();
    }

    /// <summary>The printable's cover. A picture with the words painted in is shown whole, in a white margin that every home
    /// printer can print. Below it stand the logo, the facts about the book with the author, and the round age badge, so
    /// nothing covers the picture. Any other cover keeps its own design, edge to edge.</summary>
    /// <param name="front">The finished front as a picture, for a book whose cover has another shape than the paper (stories).</param>
    internal static void PrintableCover(IDocumentContainer doc, LayoutBook book, PrintableSize size, PageSize paper, byte[]? front = null) => doc.Page(page =>
    {
        var picture = book.FullPictureFront && book.WordsInPicture ? book.CoverArt : front;
        if (picture is null)
        {
            page.Size(paper);
            page.DefaultTextStyle(t => t.FontFamily(TextFont, TamilFont));
            page.Content().Element(e => Front(e, book, 0));
            return;
        }

        Setup(page, 0.4f, paper);
        page.DefaultTextStyle(t => t.FontFamily(TextFont, TamilFont).FontColor(Navy));
        page.Content().AlignCenter().AlignMiddle().Image(picture).FitArea();

        // A finished front has the logo and the age badge on it already; a painted picture gets them below it.
        var painted = ReferenceEquals(picture, book.CoverArt);
        page.Footer().PaddingTop(6).Row(row =>
        {
            row.Spacing(8);
            if (painted)
            {
                var logo = row.ConstantItem(StripHeight, Unit.Inch).Height(StripHeight, Unit.Inch).AlignMiddle();
                if (book.Logo is not null)
                {
                    logo.Image(book.Logo).FitArea();
                }
            }

            row.RelativeItem().AlignMiddle().Column(col =>
            {
                col.Spacing(3);
                col.Item().AlignCenter().Text(CoverLine(book, size)).FontSize(10).Bold().AlignCenter();
                if (!string.IsNullOrWhiteSpace(book.Author))
                {
                    col.Item().AlignCenter().Text($"{book.Words.AuthorLabel} {book.Author}".Trim()).FontSize(14).Bold().AlignCenter();
                }

                if (book.Words.Website.Length > 0)
                {
                    col.Item().AlignCenter().Text(book.Words.Website).FontSize(10);
                }
            });
            if (painted)
            {
                row.ConstantItem(StripHeight, Unit.Inch).AlignMiddle().Element(e => PlumAgeBadge(e, book, StripHeight));
            }
        });
    });

    /// <summary>The height of the logo and the age badge below the picture of a printable's cover, in inches.</summary>
    private const float StripHeight = 1.15f;

    /// <summary>"A4 PRINTABLE • AGES 3–6 • 10 COLOURING PAGES + FUN FACTS".</summary>
    internal static string CoverLine(LayoutBook book, PrintableSize size)
    {
        var ages = GrownUps.Are(book.AgeRange) ? "for adults" : $"ages {book.AgeRange.Replace('-', '–')}";
        var facts = !book.Activity && book.Pages.Any(p => p.Fact is not null) ? " + fun facts" : "";
        return $"{size.Name} printable • {ages} • {PagesText(book)}{facts}".ToUpperInvariant();
    }

    private static string PagesText(LayoutBook book) =>
        book.Words.PagesLabel.Replace("{count}", book.Drawings.Count.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);

    private static void PrintableSheet(IDocumentContainer doc, LayoutBook book, int index, PageSize paper, int number) => doc.Page(page =>
    {
        Setup(page, PrintableMargin, paper);
        page.Content().Element(e => DrawingPage(e, book, index, 0.15f, printable: true));
        PrintableFooter(page, book, number);
    });

    /// <summary>A page of words in the printable, made smaller when long words need it, so it is always one page.</summary>
    internal static void PrintableEndPage(IDocumentContainer doc, LayoutBook book, PageSize paper, Action<IContainer> content) => doc.Page(page =>
    {
        Setup(page, PrintableMargin, paper);
        page.Content().Element(content);
        PrintableFooter(page, book, null);
    });

    private const float PrintableMargin = 0.42f;

    /// <summary>The brand and the website on the left and the page number on the right, under a thin line.</summary>
    private static void PrintableFooter(PageDescriptor page, LayoutBook book, int? number) =>
        Footer(page.Footer().PaddingTop(8), book, number);

    internal static void Footer(IContainer container, LayoutBook book, int? number = null) =>
        container.BorderTop(1).BorderColor(Black).PaddingTop(4).DefaultTextStyle(t => t.FontSize(8.5f).FontColor(Black)).Row(row =>
        {
            row.RelativeItem().Text(book.Words.Website.Length > 0 ? $"{book.PenName} • {book.Words.Website}" : book.PenName).Bold();
            row.AutoItem().Text(t =>
            {
                if (number is { } n)
                {
                    t.Span(n.ToString(CultureInfo.InvariantCulture));
                }
                else
                {
                    t.CurrentPageNumber();
                }
            });
        });

    /// <summary>A few pages of the US Letter printable as pictures, so a store listing shows what the buyer gets.</summary>
    public static IReadOnlyList<byte[]> PrintablePreviews(LayoutBook book, int count)
    {
        EnsureFonts();
        var paper = new PageSize((float)PrintableSize.Letter.WidthInches, (float)PrintableSize.Letter.HeightInches, Unit.Inch);
        return PreviewImages(doc =>
        {
            foreach (var i in PreviewPages(book.Drawings.Count, count))
            {
                PrintableSheet(doc, book, i, paper, i + 3);
            }
        });
    }

    /// <summary>Which pages a listing shows: spread over the book from the first page, never the last one of a longer
    /// book (a story's ending stays a surprise).</summary>
    internal static IReadOnlyList<int> PreviewPages(int pages, int count) =>
        [.. Enumerable.Range(0, Math.Min(pages, count)).Select(i => i * pages / Math.Min(pages, count))];

    internal static IReadOnlyList<byte[]> PreviewImages(Action<IDocumentContainer> pages, int dpi = 150) =>
        [.. Document.Create(pages).GenerateImages(new ImageGenerationSettings { RasterDpi = dpi, ImageFormat = ImageFormat.Png })];

    /// <summary>The printable's second page, as in the owner's tiger sample: a welcome, the name box, a note for grown-ups and
    /// the licence. In black, so it can be printed without colour ink.</summary>
    internal static void WelcomePage(IContainer container, LayoutBook book, PrintableSize size, int pages)
    {
        var (words, own) = (book.Words, book.Printable);
        container.PaddingHorizontal(0.25f, Unit.Inch).ScaleToFit().Column(col =>
        {
            col.Spacing(9);
            GreyLogo(col, book, 1.35f);
            col.Item().AlignCenter().Text(words.WelcomeHeading).FontSize(28).Bold().AlignCenter();
            col.Item().AlignCenter().Text(own.Hello ?? book.Title).FontSize(14).Bold().AlignCenter();
            if ((own.Welcome ?? WelcomeLine(book)) is { Length: > 0 } line)
            {
                col.Item().PaddingTop(6).AlignCenter().Text(line).FontSize(13).LineHeight(1.35f).AlignCenter();
            }

            col.Item().PaddingTop(4).Border(1.2f).BorderColor(Black).CornerRadius(12).PaddingVertical(10).PaddingHorizontal(28).Column(name =>
            {
                name.Item().AlignCenter().Text(words.BelongsTo.TrimEnd(':') + ":").FontSize(13).Bold();
                name.Item().Height(30).BorderBottom(1.2f).BorderColor(Black);
            });

            col.Item().PaddingTop(6).Text(words.NoteHeading).FontSize(15).Bold();
            var tips = new[] { Fill(words.PrintTip), book.Examples.Count > 0 ? null : Fill(words.InkTip), own.Note };
            foreach (var tip in tips.Where(t => !string.IsNullOrWhiteSpace(t)))
            {
                col.Item().PaddingLeft(6).Row(row =>
                {
                    row.ConstantItem(14).Text("•").FontSize(11).Bold();
                    row.RelativeItem().Text(tip).FontSize(11).LineHeight(1.25f);
                });
            }

            col.Item().PaddingTop(4).LineHorizontal(1).LineColor(Black);
            col.Item().Text(words.LicenceHeading).FontSize(13).Bold();
            foreach (var part in (string[])[$"© {book.Year} {book.PenName}. All rights reserved.", .. PrintableWords.Lines(Fill(words.PrintableLicence)), Statement(book)])
            {
                col.Item().Text(part).FontSize(10).LineHeight(1.25f);
            }

            Tagline(col, book);
        });

        string Fill(string text) => text.Replace("{paper}", size.Name, StringComparison.Ordinal)
            .Replace("{last}", pages.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("{website}", book.Words.Website, StringComparison.Ordinal);
    }

    /// <summary>The certificate at the end of a children's printable, with the book's own title for the child.</summary>
    internal static void CertificatePage(IContainer container, LayoutBook book)
    {
        var (words, own) = (book.Words, book.Printable);
        // A puzzle or a step sheet says nothing on a certificate; a drawing does.
        var picture = !book.Activity && book.Steps is null;
        container.Border(1.6f).BorderColor(Black).CornerRadius(18).Padding(5).Border(0.8f).BorderColor(Black).CornerRadius(14)
            .PaddingVertical(0.2f, Unit.Inch).PaddingHorizontal(0.45f, Unit.Inch).Decoration(page =>
            {
                page.Before().MaxHeight(5.6f, Unit.Inch).ScaleToFit().Column(col =>
                {
                    col.Spacing(10);
                    GreyLogo(col, book, 1.45f);
                    col.Item().AlignCenter().Text(words.CertificateHeading).FontSize(13).Bold().AlignCenter();
                    col.Item().AlignCenter().Text(own.Award ?? words.ClosingHeading).FontSize(28).Bold().AlignCenter();
                    col.Item().AlignCenter().Text(words.CertificateLine).FontSize(13).AlignCenter();
                    col.Item().Height(36).BorderBottom(1.2f).BorderColor(Black);
                    col.Item().PaddingTop(4).AlignCenter().Text(words.AwardLine.Replace("{pages}", PagesText(book), StringComparison.Ordinal)).FontSize(13).Bold().AlignCenter();
                    col.Item().AlignCenter().Text(own.Learned ?? book.Title).FontSize(13).AlignCenter();
                });
                page.Content().PaddingVertical(14).AlignCenter().AlignMiddle().Element(e =>
                {
                    if (picture)
                    {
                        e.MaxWidth(3f, Unit.Inch).Image(book.Drawings[Math.Clamp(book.CoverIndex, 0, book.Drawings.Count - 1)]).FitArea();
                    }
                });
                page.After().MaxHeight(2f, Unit.Inch).ScaleToFit().Column(col =>
                {
                    if (own.Cheer is { } cheer)
                    {
                        col.Item().AlignCenter().Text(cheer.ToUpperInvariant()).FontSize(13).Bold().AlignCenter();
                    }

                    col.Item().PaddingTop(34).Row(row =>
                    {
                        row.Spacing(1.4f, Unit.Inch);
                        foreach (var label in (string[])["Date", "Parent / Teacher"])
                        {
                            row.RelativeItem().BorderTop(1.2f).BorderColor(Black).PaddingTop(6).AlignCenter().Text(label).FontSize(10);
                        }
                    });
                });
            });
    }

    /// <summary>The printable's last page: goodbye, the child's promise, where to find more, and the sources of the facts.</summary>
    internal static void GoodbyePage(IContainer container, LayoutBook book)
    {
        var (words, own) = (book.Words, book.Printable);
        var children = !GrownUps.Are(book.AgeRange);
        container.PaddingHorizontal(0.45f, Unit.Inch).ScaleToFit().Column(col =>
        {
            col.Spacing(10);
            GreyLogo(col, book, 1.45f);
            col.Item().AlignCenter().Text(words.FarewellHeading).FontSize(25).Bold().AlignCenter();
            if (children && book.WithHeroes && !string.IsNullOrWhiteSpace(words.FarewellHug))
            {
                col.Item().AlignCenter().Text(words.FarewellHug).FontSize(15).Bold().AlignCenter();
            }

            col.Item().PaddingTop(4).AlignCenter().Text(own.Farewell ?? words.FarewellLine).FontSize(13).LineHeight(1.35f).AlignCenter();
            if (children && own.Promise is not null)
            {
                col.Item().PaddingTop(4).Border(1.2f).BorderColor(Black).CornerRadius(12).PaddingVertical(10).PaddingHorizontal(16).Column(promise =>
                {
                    promise.Spacing(4);
                    if (own.PromiseHeading is { } heading)
                    {
                        promise.Item().PaddingBottom(4).AlignCenter().Text(heading).FontSize(14).Bold().AlignCenter();
                    }

                    foreach (var line in PrintableWords.Lines(own.Promise))
                    {
                        promise.Item().AlignCenter().Text(line).FontSize(11.5f).AlignCenter();
                    }
                });
            }

            if (words.Website.Length > 0)
            {
                col.Item().PaddingTop(12).AlignCenter().Text(words.MoreHeading).FontSize(15).Bold().AlignCenter();
                col.Item().AlignCenter().Width(1.35f, Unit.Inch).Image(QrCode.Png("https://" + words.Website)).FitWidth();
                col.Item().AlignCenter().Text(words.Website).FontSize(13).Bold();
                foreach (var line in PrintableWords.Lines(words.SocialLines))
                {
                    col.Item().AlignCenter().Text(line).FontSize(10.5f);
                }
            }

            if (own.Sources is not null)
            {
                col.Item().PaddingTop(4).LineHorizontal(1).LineColor(Black);
                col.Item().Text(words.SourcesHeading).FontSize(11).Bold();
                foreach (var line in PrintableWords.Lines(own.Sources))
                {
                    col.Item().Text(line).FontSize(9);
                }
            }

            Tagline(col, book);
        });
    }

    private static void GreyLogo(ColumnDescriptor col, LayoutBook book, float height)
    {
        if (book.Logo is not null)
        {
            col.Item().AlignCenter().Height(book.LogoCutOut ? height : height * 0.65f, Unit.Inch).Image(ColourPicture.Grey(book.Logo)).FitArea();
        }
    }

    private static void Tagline(ColumnDescriptor col, LayoutBook book)
    {
        if (!string.IsNullOrWhiteSpace(book.Words.BrandTagline))
        {
            col.Item().PaddingTop(4).AlignCenter().Text(book.Words.BrandTagline).FontSize(11).Bold().AlignCenter();
        }
    }

    /// <summary>The welcome page's line with the number of pictures filled in.</summary>
    internal static string WelcomeLine(LayoutBook book) =>
        book.Words.WelcomeLine.Replace("{count}", book.Drawings.Count.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);

    /// <summary>A drawing page: the heading on top, the drawing in a rounded frame, and the fact in a soft box
    /// with a tab label underneath. Pages without a heading or fact give the drawing all the room.</summary>
    private static void DrawingPage(IContainer container, LayoutBook book, int index, float framePadding, bool printable = false)
    {
        var (drawing, words) = (book.Drawings[index], book.PageAt(index));
        if (book.Examples.Count > 0)
        {
            ExamplePage(container, book, index);
            return;
        }

        if (book.Activity)
        {
            ActivityPage(container, book, drawing, words);
            return;
        }

        if (book.Steps is { } steps)
        {
            StepsPage(container, book, drawing, words, steps);
            return;
        }

        if (printable)
        {
            PrintableDrawing(container, book, drawing, words);
            return;
        }

        container.AlignCenter().Decoration(d =>
        {
            if (words.Heading is { } heading)
            {
                d.Before().PaddingBottom(10).AlignCenter().Text(heading).FontFamily(TitleFont, TamilFont).Bold().FontSize(HeadingSize(heading)).FontColor(book.CoverColour);
            }

            d.Content().Border(1.5f).BorderColor(SoftLine).CornerRadius(22).Padding(framePadding, Unit.Inch)
                .AlignCenter().AlignMiddle().Image(drawing).FitArea();

            if (words.Fact is { } fact)
            {
                d.After().PaddingTop(12).Column(box =>
                {
                    box.Item().PaddingLeft(18).AlignLeft().Background(Sun).CornerRadius(999).PaddingVertical(3).PaddingHorizontal(12)
                        .Text(book.Words.FactHeading).FontFamily(TitleFont, TamilFont).Bold().FontSize(12).FontColor(Ink);
                    box.Item().PaddingTop(-6).Background(FactPaper).Border(1.5f).BorderColor(Sun).CornerRadius(16)
                        .PaddingTop(12).PaddingBottom(10).PaddingHorizontal(16)
                        .Text(fact).FontSize(13).LineHeight(1.3f).FontColor(Ink);
                });
            }
        });
    }

    /// <summary>A drawing in the printable, as in the owner's tiger sample: a black heading, the drawing without a frame, and the
    /// fact in a plain box across the page. No colour ink is needed.</summary>
    private static void PrintableDrawing(IContainer container, LayoutBook book, byte[] drawing, LayoutPage words) => container.Decoration(d =>
    {
        if (words.Heading is { } heading)
        {
            d.Before().PaddingBottom(8).AlignCenter().Text(heading).FontSize(heading.Length <= 40 ? 22 : 17).Bold().FontColor(Black).AlignCenter();
        }

        d.Content().ExtendHorizontal().AlignCenter().AlignMiddle().Image(drawing).FitArea();
        if (words.Fact is { } fact)
        {
            d.After().PaddingTop(10).PaddingHorizontal(4).Border(1).BorderColor(Black).CornerRadius(10).PaddingVertical(9).PaddingHorizontal(13).Column(box =>
            {
                box.Spacing(4);
                box.Item().Text(book.Words.FactHeading.ToUpperInvariant()).FontSize(9.5f).Bold().FontColor(Black);
                box.Item().Text(fact).FontSize(12.5f).LineHeight(1.25f).FontColor(Black);
            });
        }
    });

    /// <summary>A page to colour with its example: the small finished picture at the top right, beside the page's name, the
    /// colour guide and the fact, and the drawing to colour across the rest of the page. Each page's name has its own colour.</summary>
    private static void ExamplePage(IContainer container, LayoutBook book, int index)
    {
        var example = book.Examples[index];
        var words = book.PageAt(index);
        container.Decoration(page =>
        {
            page.Before().Height(ExampleStripInches, Unit.Inch).PaddingBottom(ExampleGapInches, Unit.Inch).Row(strip =>
            {
                strip.Spacing(12);
                var (w, h) = ColourPicture.Size(example.Coloured);
                strip.RelativeItem().AlignMiddle().ScaleToFit().Column(col =>
                {
                    col.Spacing(5);
                    if (words.Heading is { } heading)
                    {
                        col.Item().Text(heading).FontFamily(TitleFont, TamilFont).Bold().FontSize(Math.Min(24, HeadingSize(heading))).FontColor(CoverColours.All[index % CoverColours.All.Count].Hex);
                    }

                    if (example.Guide.Count > 0)
                    {
                        col.Item().Text(book.Words.GuideHeading).FontSize(10.5f).Bold().FontColor(Ink);
                        col.Item().Row(guide =>
                        {
                            foreach (var colour in example.Guide)
                            {
                                guide.ConstantItem(47).Column(c =>
                                {
                                    c.Item().AlignCenter().Width(20).Height(20).Background(colour.Hex).Border(1).BorderColor(Ink).CornerRadius(10);
                                    c.Item().PaddingTop(2).AlignCenter().Text(colour.Name).FontSize(9).SemiBold().FontColor(Ink).AlignCenter();
                                });
                            }
                        });
                    }

                    if (words.Fact is { } fact)
                    {
                        col.Item().Text(text =>
                        {
                            text.DefaultTextStyle(t => t.FontSize(11).LineHeight(1.2f).FontColor(Ink));
                            text.Span(book.Words.FactHeading + " ").Bold();
                            text.Span(fact);
                        });
                    }
                });
                strip.ConstantItem((ExampleStripInches - ExampleGapInches) * w / h, Unit.Inch).Border(1.5f).BorderColor(SoftLine).Image(example.Coloured).FitArea();
            });
            page.Content().AlignCenter().AlignTop().Border(1.5f).BorderColor(SoftLine).Image(book.Drawings[index]).FitArea();
        });
    }

    /// <summary>The height of the strip with the small finished picture. It leaves a square drawing the page's full width.</summary>
    private const float ExampleStripInches = 1.9f;
    private const float ExampleGapInches = 0.12f;

    /// <summary>An empty frame for a drawing of the child's own, with a line for its name.</summary>
    private static void DrawYourOwnPage(IContainer container, LayoutBook book) => container.Decoration(d =>
    {
        d.Before().PaddingBottom(10).AlignCenter().Text(book.Words.DrawOwnHeading).FontFamily(TitleFont, TamilFont).Bold().FontSize(HeadingSize(book.Words.DrawOwnHeading)).FontColor(book.CoverColour);
        d.Content().Extend().Border(1.5f).BorderColor(SoftLine).CornerRadius(22);
        d.After().PaddingTop(14).PaddingHorizontal(110).Height(26).BorderBottom(1.5f).BorderColor(SoftLine);
    });

    /// <summary>An activity page: the title, the instruction on a sunny strip, and the puzzle (made by the app at the
    /// size of the drawing area, so it is never stretched).</summary>
    private static void ActivityPage(IContainer container, LayoutBook book, byte[] puzzle, LayoutPage words)
    {
        container.Decoration(d =>
        {
            d.Before().Column(top =>
            {
                if (words.Heading is { } heading)
                {
                    top.Item().AlignCenter().Text(heading).FontFamily(TitleFont, TamilFont).Bold().FontSize(HeadingSize(heading)).FontColor(book.CoverColour);
                }

                if (words.Fact is { } instruction)
                {
                    top.Item().PaddingTop(6).PaddingBottom(10).AlignCenter().Background(FactPaper).Border(1.5f).BorderColor(Sun).CornerRadius(999)
                        .PaddingVertical(5).PaddingHorizontal(16).Text(instruction).FontSize(13).SemiBold().FontColor(Ink).AlignCenter();
                }
            });
            d.Content().AlignCenter().AlignMiddle().Image(puzzle).FitArea();
        });
    }

    /// <summary>The answers section of an activity book: 6 small answers a page (2 across, 3 down), each labelled
    /// with its puzzle's page number. Nothing when the book has no answers.</summary>
    private static void AnswersPages(IDocumentContainer doc, LayoutBook book, PageSize? paper)
    {
        var per = BookStudio.Core.Activities.ActivityRules.AnswersPerPage;
        for (var start = 0; start < book.Answers.Count; start += per)
        {
            var chunk = book.Answers.Skip(start).Take(per).ToList();
            doc.Page(page =>
            {
                Setup(page, 0.6f, paper);
                page.Content().Column(col =>
                {
                    col.Spacing(8);
                    col.Item().AlignCenter().Text(book.Words.AnswersHeading).FontFamily(TitleFont, TamilFont).Bold().FontSize(26).FontColor(book.CoverColour);
                    for (var r = 0; r < 3; r++)
                    {
                        var row = chunk.Skip(r * 2).Take(2).ToList();
                        col.Item().Height(2.85f, Unit.Inch).Row(line =>
                        {
                            line.Spacing(12);
                            for (var c = 0; c < 2; c++)
                            {
                                if (c >= row.Count)
                                {
                                    line.RelativeItem();
                                    continue;
                                }

                                var answer = row[c];
                                line.RelativeItem().Border(1.2f).BorderColor(SoftLine).CornerRadius(14).Padding(6).Decoration(cell =>
                                {
                                    cell.Before().AlignCenter().Text(book.Words.AnswerLabel.Replace("{number}", answer.Number.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal))
                                        .FontFamily(TitleFont, TamilFont).SemiBold().FontSize(11).FontColor(Ink);
                                    cell.Content().AlignCenter().AlignMiddle().Image(answer.Picture).FitArea();
                                });
                            }
                        });
                    }
                });
            });
        }
    }

    /// <summary>A "how to draw" page: the heading, the numbered steps cut from the step sheet (the numbers are printed
    /// here, never drawn by the AI), and a "Now you try!" box filling the rest of the page, with a dotted copy of the
    /// finished drawing to trace for young children.</summary>
    private static void StepsPage(IContainer container, LayoutBook book, byte[] sheet, LayoutPage words, StepLayout layout)
    {
        var cells = BookStudio.Infrastructure.Imaging.StepSheet.Cut(BookStudio.Infrastructure.Imaging.GreyBitmap.FromImageBytes(sheet), layout.Count)
            .Select(c => c.ToPng(PrintSpec.Dpi)).ToList();
        var perRow = layout.Count <= 4 ? 2 : 3;
        var rows = (cells.Count + perRow - 1) / perRow;
        var cellHeight = (rows <= 1 ? 3.4f : 2.5f) * (perRow == 2 ? 1.05f : 1f);

        container.Decoration(d =>
        {
            if (words.Heading is { } heading)
            {
                d.Before().PaddingBottom(8).AlignCenter().Text(heading).FontFamily(TitleFont, TamilFont).Bold().FontSize(HeadingSize(heading)).FontColor(book.CoverColour);
            }

            d.Content().Decoration(page =>
            {
                page.Before().Column(grid =>
                {
                    grid.Spacing(8);
                    for (var r = 0; r < rows; r++)
                    {
                        var first = r * perRow;
                        grid.Item().Height(cellHeight, Unit.Inch).Row(row =>
                        {
                            row.Spacing(8);
                            for (var c = 0; c < perRow; c++)
                            {
                                var index = first + c;
                                if (index >= cells.Count)
                                {
                                    row.RelativeItem();
                                    continue;
                                }

                                var picture = cells[index];
                                row.RelativeItem().Border(1.5f).BorderColor(SoftLine).CornerRadius(14).Layers(cell =>
                                {
                                    cell.PrimaryLayer().Padding(0.14f, Unit.Inch).PaddingTop(0.22f, Unit.Inch).AlignCenter().AlignMiddle().Image(picture).FitArea();
                                    cell.Layer().AlignLeft().AlignTop().Padding(6).Width(24).Height(24).Background(book.CoverColour).CornerRadius(12)
                                        .AlignCenter().AlignMiddle().Text((index + 1).ToString(CultureInfo.InvariantCulture)).FontFamily(TitleFont, TamilFont).Bold().FontSize(13).FontColor(Colors.White);
                                });
                            }
                        });
                    }
                });

                page.Content().PaddingTop(14).Border(2).BorderColor(Sun).CornerRadius(22).Padding(12).Decoration(box =>
                {
                    box.Before().Row(title =>
                    {
                        title.AutoItem().Background(Sun).CornerRadius(999).PaddingVertical(3).PaddingHorizontal(14)
                            .Text(book.Words.TryHeading).FontFamily(TitleFont, TamilFont).Bold().FontSize(14).FontColor(Ink);
                        if (layout.Trace)
                        {
                            title.RelativeItem().PaddingLeft(10).AlignMiddle().Text(book.Words.TraceLine).FontSize(11).FontColor("#5C5870");
                        }
                    });
                    if (layout.Trace && cells.Count > 0)
                    {
                        var trace = BookStudio.Infrastructure.Imaging.StepSheet.Trace(
                            BookStudio.Infrastructure.Imaging.GreyBitmap.FromImageBytes(cells[^1])).ToPng(PrintSpec.Dpi);
                        box.Content().PaddingTop(8).Row(row =>
                        {
                            row.RelativeItem().AlignCenter().AlignMiddle().Image(trace).FitArea();
                            row.RelativeItem();
                        });
                    }
                    else
                    {
                        box.Content().MinHeight(1, Unit.Inch);
                    }
                });
            });
        });
    }

    /// <summary>The front: a brand banner with the logo, the title and a subtitle ribbon, then the drawing on a
    /// white card with a round age badge on its corner. <paramref name="bleed"/> is extra space on the outer
    /// edges that is cut off when printed.</summary>
    private static void Front(IContainer container, LayoutBook book, float bleed)
    {
        if (book.FullPictureFront)
        {
            FullFront(container, book, bleed);
            return;
        }

        container.Background(book.CoverColour).Layers(layers =>
        {
            layers.Layer().Svg(Confetti(book.Title, 850, 1100)).FitArea();
            layers.PrimaryLayer()
                .PaddingTop(0.4f + bleed, Unit.Inch).PaddingBottom(0.45f + bleed, Unit.Inch)
                .PaddingLeft(0.45f, Unit.Inch).PaddingRight(0.45f + bleed, Unit.Inch)
                .Decoration(d =>
                {
                    d.Before().PaddingBottom(16).Column(title =>
                    {
                        title.Spacing(6);
                        title.Item().AlignCenter().Element(e => Banner(e, book));
                        title.Item().PaddingTop(6).AlignCenter().Text(book.Words.CoverLabel).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(14).LetterSpacing(0.15f).FontColor(Sun);
                        title.Item().AlignCenter().Text(book.Title).FontFamily(TitleFont, TamilFont).Bold().FontSize(TitleSize(book.Title)).LineHeight(1.05f).FontColor(Colors.White);
                        if (!string.IsNullOrWhiteSpace(book.Subtitle))
                        {
                            title.Item().PaddingTop(2).AlignCenter().Background(Sun).CornerRadius(999).PaddingVertical(6).PaddingHorizontal(20)
                                .Text(book.Subtitle).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(16).FontColor(Ink);
                        }
                    });
                    d.Content().Layers(card =>
                    {
                        card.PrimaryLayer().Background(Colors.White).CornerRadius(26).Padding(book.CoverArt is null ? 0.3f : 0.12f, Unit.Inch)
                            .AlignCenter().AlignMiddle().Image(book.CoverDrawing).FitArea();
                        card.Layer().AlignRight().AlignBottom().Padding(14).Element(e => AgeCircle(e, book));
                    });
                });
        });
    }

    /// <summary>The company banner at the top of the front cover: the logo (or the pen name) on a white pill,
    /// with the tagline when there is one.</summary>
    private static void Banner(IContainer container, LayoutBook book)
    {
        if (book.LogoCutOut)
        {
            // A round badge stands on its own, a little larger, with the tagline on a pill beside it.
            container.Row(row =>
            {
                row.Spacing(12);
                row.AutoItem().AlignMiddle().Height(1.3f, Unit.Inch).Image(book.Logo!).FitArea();
                if (!string.IsNullOrWhiteSpace(book.Words.BrandTagline))
                {
                    row.AutoItem().AlignMiddle().Background(Colors.White).CornerRadius(999).PaddingVertical(6).PaddingHorizontal(14)
                        .MaxWidth(2.8f, Unit.Inch).Text(book.Words.BrandTagline).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(11).FontColor(Ink);
                }
            });
            return;
        }

        container.Background(Colors.White).CornerRadius(999).PaddingVertical(6).PaddingHorizontal(16).Row(row =>
        {
            row.Spacing(10);
            if (book.Logo is not null)
            {
                row.AutoItem().AlignMiddle().Height(0.55f, Unit.Inch).MaxWidth(2.2f, Unit.Inch).Image(book.Logo).FitArea();
            }
            else
            {
                row.AutoItem().AlignMiddle().Text(book.PenName).FontFamily(TitleFont, TamilFont).Bold().FontSize(14).FontColor(book.CoverColour);
            }

            if (!string.IsNullOrWhiteSpace(book.Words.BrandTagline))
            {
                row.AutoItem().AlignMiddle().MaxWidth(2.6f, Unit.Inch).Text(book.Words.BrandTagline).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(11).FontColor(Ink);
            }
        });
    }

    /// <summary>A round sunshine badge: "AGES" over the age range.</summary>
    private static void AgeCircle(IContainer container, LayoutBook book)
    {
        const float size = 1.25f;
        container.Width(size, Unit.Inch).Height(size, Unit.Inch).Background(Sun).Border(3).BorderColor(Colors.White).CornerRadius(size * 36)
            .AlignCenter().AlignMiddle().Column(col =>
            {
                col.Item().AlignCenter().Text(GrownUps.Badge(book.AgeRange).Top.ToUpperInvariant()).FontFamily(TitleFont, TamilFont).Bold().FontSize(12).LetterSpacing(0.1f).FontColor(Ink);
                col.Item().AlignCenter().Text(book.AgeRange).FontFamily(TitleFont, TamilFont).Bold().FontSize(book.AgeRange.Length <= 4 ? 26 : 18).FontColor(Ink);
            });
    }

    /// <summary>The back: the book's blurb, a "What's inside" checklist on a white card, four sample pages,
    /// the age badge and the maker. The bottom-right corner stays empty for the barcode KDP prints there.</summary>
    private static void Back(IContainer container, LayoutBook book, float bleed)
    {
        if (book.FullPictureFront)
        {
            FullBack(container, book, bleed);
            return;
        }

        var samples = Enumerable.Range(0, book.Drawings.Count).Where(i => book.CoverArt is not null || i != book.CoverIndex).Take(4).Select(i => book.Drawings[i]).ToList();
        container.Background(book.CoverColour).Layers(layers =>
        {
            layers.Layer().Svg(Confetti(book.Title + " back", 850, 1100)).FitArea();
            layers.PrimaryLayer()
                .PaddingTop(0.55f + bleed, Unit.Inch).PaddingBottom(0.45f + bleed, Unit.Inch)
                .PaddingLeft(0.55f + bleed, Unit.Inch).PaddingRight(0.55f, Unit.Inch)
                .Column(col =>
                {
                    col.Spacing(14);
                    col.Item().Text(book.Title).FontFamily(TitleFont, TamilFont).Bold().FontSize(24).LineHeight(1.1f).FontColor(Colors.White);
                    col.Item().Text(book.BackCoverText).FontSize(15).LineHeight(1.45f).FontColor(Colors.White);
                    if (book.BackBullets.Count > 0)
                    {
                        col.Item().PaddingTop(4).Background(Colors.White).CornerRadius(18).Padding(16).Column(list =>
                        {
                            list.Spacing(8);
                            list.Item().Text(book.Words.BackHeading).FontFamily(TitleFont, TamilFont).Bold().FontSize(17).FontColor(book.CoverColour);
                            foreach (var line in book.BackBullets)
                            {
                                list.Item().Row(r =>
                                {
                                    r.Spacing(10);
                                    r.ConstantItem(18).AlignMiddle().Svg(Tick);
                                    r.RelativeItem().AlignMiddle().Text(line).FontSize(13).FontColor(Ink);
                                });
                            }
                        });
                    }

                    if (samples.Count > 0)
                    {
                        col.Item().PaddingTop(4).Row(row =>
                        {
                            row.Spacing(10);
                            foreach (var sample in samples)
                            {
                                row.RelativeItem().Height(2.3f, Unit.Inch).Background(Colors.White).CornerRadius(12).Padding(6).AlignCenter().AlignMiddle().Image(sample).FitArea();
                            }
                        });
                    }

                    col.Item().ExtendVertical().AlignBottom().Row(row =>
                    {
                        row.RelativeItem().AlignBottom().Column(left =>
                        {
                            left.Spacing(10);
                            left.Item().Element(e => AgeBadge(e, book));
                            left.Item().Element(e => Maker(e, book, 0.6f));
                        });
                        // KDP prints the barcode in a 2 × 1.2 in box at the bottom right: keep it clear.
                        row.ConstantItem(2.3f, Unit.Inch);
                    });
                });
        });
    }

    private const string Navy = "#1B2A7A";
    private const string Wood = "#E9B56B";
    private const string WoodDark = "#8A5A2B";
    private const string Cream = "#FFF8E7";
    private const string Plum = "#5B2A86";
    private const string Leaf = "#3C8D2F";
    private const string Berry = "#A3261B";

    /// <summary>The front as in the brand's sample covers: the colour picture fills it edge to edge, with the
    /// brand name and series ribbon at the top, the title on a wooden sign, the logo in the bottom-left corner and
    /// a round ages badge in the bottom-right corner. Every word is printed as sharp text over the picture.</summary>
    private static void FullFront(IContainer container, LayoutBook book, float bleed)
    {
        container.Background(book.CoverColour).Layers(layers =>
        {
            layers.Layer().Image(book.CoverArt!).FitUnproportionally();
            if (book.Logo is not null)
            {
                layers.Layer().PaddingBottom(CornerInset + bleed, Unit.Inch).PaddingLeft(CornerInset, Unit.Inch)
                    .AlignLeft().AlignBottom().Element(e => CornerLogo(e, book));
            }

            layers.Layer().PaddingBottom(CornerInset + bleed, Unit.Inch).PaddingRight(CornerInset + bleed, Unit.Inch)
                .AlignRight().AlignBottom().Element(e => PlumAgeBadge(e, book));
            layers.PrimaryLayer()
                .PaddingTop(0.3f + bleed, Unit.Inch).PaddingBottom(0.45f + bleed, Unit.Inch)
                .PaddingLeft(0.45f, Unit.Inch).PaddingRight(0.45f + bleed, Unit.Inch)
                .Column(col =>
                {
                    col.Spacing(6);
                    if (book.WordsInPicture)
                    {
                        if (!string.IsNullOrWhiteSpace(book.Author))
                        {
                            col.Item().ExtendVertical().AlignBottom().AlignCenter().Element(e => AuthorPill(e, book));
                        }

                        return;
                    }

                    col.Item().AlignCenter().Element(e => FrontBrand(e, book));
                    col.Item().PaddingTop(4).AlignCenter().MaxWidth(7.2f, Unit.Inch).Background(Wood).Border(4).BorderColor(WoodDark).CornerRadius(24)
                        .PaddingVertical(10).PaddingHorizontal(24).Column(sign =>
                        {
                            sign.Spacing(6);
                            sign.Item().AlignCenter().Text(text =>
                            {
                                // Two colours, as in the samples: the first word navy, the rest berry red. A title of
                                // three or more words puts the first word on its own line ("Monsoon / Puddle Friends").
                                text.AlignCenter();
                                var (first, rest) = SplitFirstWord(book.Title);
                                var ownLine = rest.Contains(' ');
                                var size = ownLine ? TitleSize(rest.Length > first.Length ? rest : first) : TitleSize(book.Title);
                                text.Span(first).FontFamily(TitleFont, TamilFont).Bold().FontSize(size).LineHeight(1.05f).FontColor(Navy);
                                if (rest.Length > 0)
                                {
                                    text.Span((ownLine ? "\n" : " ") + rest).FontFamily(TitleFont, TamilFont).Bold().FontSize(size).LineHeight(1.05f).FontColor(Berry);
                                }
                            });
                            if (!string.IsNullOrWhiteSpace(book.Subtitle))
                            {
                                // Inside the sign, so the header stays short and off the characters.
                                sign.Item().AlignCenter().Text(book.Subtitle).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(15).FontColor(Navy).AlignCenter();
                            }

                            if (!string.IsNullOrWhiteSpace(book.Words.CoverLabel))
                            {
                                sign.Item().AlignCenter().Background(Cream).Border(2).BorderColor(Sun).CornerRadius(999).PaddingVertical(3).PaddingHorizontal(18)
                                    .Text(book.Words.CoverLabel).FontFamily(TitleFont, TamilFont).Bold().FontSize(14).LetterSpacing(0.05f).FontColor(Berry);
                            }
                        });

                    if (!string.IsNullOrWhiteSpace(book.Author))
                    {
                        // Between the logo and the ages badge.
                        col.Item().ExtendVertical().AlignBottom().AlignCenter().Element(e => AuthorPill(e, book));
                    }
                });
        });
    }

    /// <summary>"Author: …" on a cream pill, between the logo and the ages badge.</summary>
    private static void AuthorPill(IContainer container, LayoutBook book) =>
        container.MaxWidth(3.6f, Unit.Inch).Background(Cream).Border(2.5f).BorderColor(Leaf).CornerRadius(999)
            .PaddingVertical(6).PaddingHorizontal(20)
            .Text($"{book.Words.AuthorLabel} {book.Author}".Trim()).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(15).FontColor(Navy).AlignCenter();

    /// <summary>Distance of the logo and the ages badge from the trimmed bottom corners of the front.</summary>
    private const float CornerInset = 0.35f;

    /// <summary>The first word of a title and the rest, for the two-colour title.</summary>
    internal static (string First, string Others) SplitFirstWord(string text)
    {
        var trimmed = text.Trim();
        var space = trimmed.IndexOf(' ');
        return space < 0 ? (trimmed, "") : (trimmed[..space], trimmed[(space + 1)..].Trim());
    }

    /// <summary>The top of the front, as in the samples: the pen name in large letters with its last word on a red
    /// ribbon, then the series (or, without one, the tagline) on a sunshine ribbon. The logo is printed in the
    /// bottom-left corner instead.</summary>
    private static void FrontBrand(IContainer container, LayoutBook book)
    {
        container.Background("#E6FFFFFF").Border(2).BorderColor(Sun).CornerRadius(26).PaddingVertical(6).PaddingHorizontal(18).Column(col =>
        {
            col.Spacing(3);
            var name = book.PenName.Trim();
            var lastSpace = name.LastIndexOf(' ');
            if (lastSpace > 0)
            {
                col.Item().AlignCenter().Text(name[..lastSpace]).FontFamily(TitleFont, TamilFont).Bold().FontSize(40).LineHeight(1f).FontColor(Navy);
                col.Item().AlignCenter().Background(Berry).Border(2).BorderColor(Sun).CornerRadius(10).PaddingVertical(1).PaddingHorizontal(20)
                    .Text(name[(lastSpace + 1)..]).FontFamily(TitleFont, TamilFont).Bold().FontSize(28).FontColor(Colors.White);
            }
            else if (name.Length > 0)
            {
                col.Item().AlignCenter().Text(name).FontFamily(TitleFont, TamilFont).Bold().FontSize(40).FontColor(Navy);
            }

            var ribbon = !string.IsNullOrWhiteSpace(book.Series) ? book.Series : book.Words.BrandTagline;
            if (!string.IsNullOrWhiteSpace(ribbon))
            {
                col.Item().AlignCenter().Background(Sun).CornerRadius(999).PaddingVertical(3).PaddingHorizontal(14)
                    .Text(ribbon).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(13).FontColor(Navy);
            }
        });
    }

    /// <summary>The logo in the bottom-left corner of the front: a round badge on its own, any other logo on a
    /// white rounded card so it stays readable over the picture. The logo itself is never changed.</summary>
    private static void CornerLogo(IContainer container, LayoutBook book)
    {
        if (book.LogoCutOut)
        {
            container.Width(1.5f, Unit.Inch).Height(1.5f, Unit.Inch).Image(book.Logo!).FitArea();
        }
        else
        {
            container.Background(Colors.White).CornerRadius(14).Padding(6)
                .Width(1.5f, Unit.Inch).Height(1.1f, Unit.Inch).Image(book.Logo!).FitArea();
        }
    }

    /// <summary>The back as in the brand's samples, on a washed-out copy of the cover picture (no extra AI
    /// picture): the brand header, the blurb on a cream card, sample pages beside a wooden "This Book Helps Kids"
    /// sign, then the follow box and a small badge. The bottom-right corner stays clear for KDP's barcode.</summary>
    private static void FullBack(IContainer container, LayoutBook book, float bleed)
    {
        var samples = Enumerable.Range(0, book.Drawings.Count).Take(4).Select(i => book.Drawings[i]).ToList();
        container.Background(Cream).Layers(layers =>
        {
            layers.Layer().Image(book.CoverArt!).FitUnproportionally();
            layers.Layer().Background("#BFFFFFFF");
            layers.PrimaryLayer()
                .PaddingTop(0.35f + bleed, Unit.Inch).PaddingBottom(0.4f + bleed, Unit.Inch)
                .PaddingLeft(0.5f + bleed, Unit.Inch).PaddingRight(0.5f, Unit.Inch)
                .Column(col =>
                {
                    col.Spacing(12);
                    col.Item().AlignCenter().Element(e => BrandHeader(e, book, 0.75f));
                    col.Item().Background(Cream).Border(3).BorderColor(Sun).CornerRadius(28).PaddingVertical(14).PaddingHorizontal(20).Column(card =>
                    {
                        card.Spacing(6);
                        card.Item().AlignCenter().Text(book.Title).FontFamily(TitleFont, TamilFont).Bold().FontSize(20).FontColor(Navy).AlignCenter();
                        card.Item().Text(book.BackCoverText).FontSize(14).LineHeight(1.4f).FontColor(Ink).AlignCenter();
                    });

                    col.Item().Row(row =>
                    {
                        row.Spacing(12);
                        if (samples.Count > 0)
                        {
                            row.RelativeItem().Column(grid =>
                            {
                                grid.Spacing(8);
                                foreach (var pair in samples.Chunk(2))
                                {
                                    grid.Item().Row(r =>
                                    {
                                        r.Spacing(8);
                                        foreach (var sample in pair)
                                        {
                                            r.RelativeItem().Height(1.75f, Unit.Inch).Background(Colors.White).Border(1.5f).BorderColor(Sun).CornerRadius(12).Padding(5)
                                                .AlignCenter().AlignMiddle().Image(sample).FitArea();
                                        }

                                        if (pair.Length == 1)
                                        {
                                            r.RelativeItem();
                                        }
                                    });
                                }
                            });
                        }

                        if (book.BackBullets.Count > 0)
                        {
                            row.ConstantItem(3.5f, Unit.Inch).Background(Wood).Border(3).BorderColor(WoodDark).CornerRadius(20).Padding(7)
                                .Background(Cream).CornerRadius(14).Padding(12).Column(list =>
                                {
                                    list.Spacing(8);
                                    list.Item().Text(book.Words.BackHeading).FontFamily(TitleFont, TamilFont).Bold().FontSize(17).FontColor(Berry);
                                    foreach (var line in book.BackBullets)
                                    {
                                        list.Item().Row(r =>
                                        {
                                            r.Spacing(8);
                                            r.ConstantItem(17).AlignMiddle().Svg(GreenTick);
                                            r.RelativeItem().AlignMiddle().Text(line).FontSize(13).FontColor(Ink);
                                        });
                                    }
                                });
                        }
                    });

                    col.Item().ExtendVertical().AlignBottom().Row(row =>
                    {
                        row.Spacing(10);
                        if (book.FollowQr is not null || !string.IsNullOrWhiteSpace(book.FollowHandle))
                        {
                            row.AutoItem().AlignBottom().Background(Colors.White).Border(2).BorderColor(Sun).CornerRadius(18).Padding(10).Row(follow =>
                            {
                                follow.Spacing(10);
                                if (book.FollowQr is not null)
                                {
                                    follow.ConstantItem(0.95f, Unit.Inch).Height(0.95f, Unit.Inch).Image(book.FollowQr).FitArea();
                                }

                                follow.AutoItem().AlignMiddle().MaxWidth(2.1f, Unit.Inch).Column(words =>
                                {
                                    words.Spacing(4);
                                    words.Item().Text(book.Words.FollowHeading.Replace("{brand}", book.PenName, StringComparison.Ordinal)).FontFamily(TitleFont, TamilFont).Bold().FontSize(13).FontColor(Navy);
                                    if (!string.IsNullOrWhiteSpace(book.FollowHandle))
                                    {
                                        words.Item().Text(book.FollowHandle).FontSize(12).SemiBold().FontColor(Ink);
                                    }
                                });
                            });
                        }

                        if (!string.IsNullOrWhiteSpace(book.Words.BackBadge))
                        {
                            row.AutoItem().AlignBottom().Width(1.5f, Unit.Inch).Background(Cream).Border(2.5f).BorderColor(Wood).CornerRadius(14).PaddingVertical(10).PaddingHorizontal(8)
                                .Column(badge =>
                                {
                                    foreach (var word in book.Words.BackBadge.Split('·', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                                    {
                                        badge.Item().AlignCenter().Text(word).FontFamily(TitleFont, TamilFont).Bold().FontSize(14).FontColor(Navy).AlignCenter();
                                    }
                                });
                        }

                        // KDP prints the barcode in a 2 × 1.2 in box at the bottom right: keep it clear.
                        row.RelativeItem();
                        row.ConstantItem(2.3f, Unit.Inch);
                    });
                });
        });
    }

    /// <summary>The brand at the top of a full-picture cover: the logo, the pen name and the tagline on a
    /// white card.</summary>
    private static void BrandHeader(IContainer container, LayoutBook book, float logoHeight)
    {
        container.Background("#F2FFFFFF").Border(2).BorderColor(Sun).CornerRadius(26).PaddingVertical(6).PaddingHorizontal(16).Row(row =>
        {
            row.Spacing(12);
            if (book.Logo is not null)
            {
                row.AutoItem().AlignMiddle().Height(logoHeight, Unit.Inch).MaxWidth(1.6f, Unit.Inch).Image(book.Logo).FitArea();
            }

            row.AutoItem().AlignMiddle().Column(words =>
            {
                words.Spacing(4);
                words.Item().AlignCenter().Text(book.PenName).FontFamily(TitleFont, TamilFont).Bold().FontSize(logoHeight * 25).FontColor(Navy);
                if (!string.IsNullOrWhiteSpace(book.Words.BrandTagline))
                {
                    words.Item().AlignCenter().Background(Sun).CornerRadius(999).PaddingVertical(3).PaddingHorizontal(12)
                        .Text(book.Words.BrandTagline).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(11).FontColor(Ink);
                }
            });
        });
    }

    /// <summary>A round plum badge, "Ages" over the age range, as in the brand's samples.</summary>
    private static void PlumAgeBadge(IContainer container, LayoutBook book, float size = 1.25f)
    {
        container.Width(size, Unit.Inch).Height(size, Unit.Inch).Background(Plum).Border(4).BorderColor(Colors.White).CornerRadius(size * 36)
            .AlignCenter().AlignMiddle().Column(col =>
            {
                col.Item().AlignCenter().Text(GrownUps.Badge(book.AgeRange).Top).FontFamily(TitleFont, TamilFont).Bold().FontSize(15).FontColor(Colors.White);
                col.Item().AlignCenter().Text(book.AgeRange).FontFamily(TitleFont, TamilFont).Bold().FontSize(book.AgeRange.Length <= 4 ? 28 : 19).FontColor(Colors.White);
            });
    }

    private const string GreenTick =
        "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 20 20\"><circle cx=\"10\" cy=\"10\" r=\"10\" fill=\"#3C8D2F\"/><path d=\"M5.5 10.5 L8.7 13.5 L14.5 6.8\" fill=\"none\" stroke=\"#FFFFFF\" stroke-width=\"2.4\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/></svg>";

    /// <summary>A round sunshine tick for the back-cover checklist.</summary>
    private const string Tick =
        "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 20 20\"><circle cx=\"10\" cy=\"10\" r=\"10\" fill=\"#FFC845\"/><path d=\"M5.5 10.5 L8.7 13.5 L14.5 6.8\" fill=\"none\" stroke=\"#1E1B2E\" stroke-width=\"2.2\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/></svg>";

    /// <summary>The logo on a white badge when there is one, otherwise the pen name.</summary>
    private static void Maker(IContainer container, LayoutBook book, float logoHeight)
    {
        if (book.LogoCutOut)
        {
            container.AlignLeft().Height(logoHeight * 1.8f, Unit.Inch).Image(book.Logo!).FitArea();
        }
        else if (book.Logo is not null)
        {
            container.AlignLeft().Background(Colors.White).CornerRadius(14).PaddingVertical(6).PaddingHorizontal(10)
                .Height(logoHeight, Unit.Inch).MaxWidth(2.6f, Unit.Inch).Image(book.Logo).FitArea();
        }
        else
        {
            container.Text(book.PenName).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(14).FontColor(Colors.White);
        }
    }

    private static void AgeBadge(IContainer container, LayoutBook book) =>
        container.AlignLeft().Background(Sun).CornerRadius(999).PaddingVertical(8).PaddingHorizontal(18)
            .Text($"{GrownUps.Badge(book.AgeRange).Top} {GrownUps.Badge(book.AgeRange).Bottom}").FontFamily(TitleFont, TamilFont).Bold().FontSize(20).FontColor(Ink);

    private static void Setup(PageDescriptor page, float marginInches, PageSize? size = null)
    {
        page.Size(size ?? Trim);
        page.Margin(marginInches, Unit.Inch);
        page.DefaultTextStyle(t => t.FontFamily(TextFont, TamilFont).FontColor(Ink));
    }

    private static void BlankPage(IDocumentContainer doc) => doc.Page(page =>
    {
        page.Size(Trim);
        page.Content().Text("");
    });

    private static string Statement(LayoutBook book) =>
        string.IsNullOrWhiteSpace(book.Disclosure.Statement) ? "Some artwork was made with the help of AI tools." : book.Disclosure.Statement;

    /// <summary>Long page headings get a smaller size so they fit on one or two lines.</summary>
    internal static float HeadingSize(string heading) => heading.Length switch
    {
        <= 24 => 30,
        <= 40 => 24,
        _ => 18,
    };

    /// <summary>Long titles get a smaller size so they fit on two lines.</summary>
    internal static float TitleSize(string title) => title.Length switch
    {
        <= 18 => 48,
        <= 30 => 40,
        <= 45 => 34,
        _ => 28,
    };

    /// <summary>Soft dots and stars in the background, placed the same way each time for a given seed.</summary>
    internal static string Confetti(string seed, int width, int height)
    {
        var random = new Random(StableHash(seed));
        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture, $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {width} {height}\" preserveAspectRatio=\"xMidYMid slice\">");
        for (var i = 0; i < 26; i++)
        {
            var x = random.Next(width);
            var y = random.Next(height);
            var r = 6 + random.Next(22);
            svg.Append(CultureInfo.InvariantCulture, $"<circle cx=\"{x}\" cy=\"{y}\" r=\"{r}\" fill=\"#FFFFFF\" fill-opacity=\"0.10\"/>");
        }

        for (var i = 0; i < 8; i++)
        {
            var x = random.Next(width);
            var y = random.Next(height);
            var s = 10 + random.Next(14);
            svg.Append(CultureInfo.InvariantCulture,
                $"<path d=\"M{x} {y - s} L{x + s * 0.3:0.#} {y - s * 0.3:0.#} L{x + s} {y} L{x + s * 0.3:0.#} {y + s * 0.3:0.#} L{x} {y + s} L{x - s * 0.3:0.#} {y + s * 0.3:0.#} L{x - s} {y} L{x - s * 0.3:0.#} {y - s * 0.3:0.#} Z\" fill=\"#FFC845\" fill-opacity=\"0.35\"/>");
        }

        svg.Append("</svg>");
        return svg.ToString();
    }

    /// <summary>A darker shade of a hex colour, for the spine.</summary>
    internal static string Darken(string hex, double amount)
    {
        var value = Convert.ToInt32(hex.TrimStart('#'), 16);
        int Part(int shift) => (int)Math.Round(((value >> shift) & 0xFF) * (1 - amount));
        return $"#{Part(16):X2}{Part(8):X2}{Part(0):X2}";
    }

    private static int StableHash(string text)
    {
        var hash = 17;
        foreach (var ch in text)
        {
            hash = unchecked((hash * 31) + ch);
        }

        return hash;
    }
}
