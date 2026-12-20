using System.Globalization;
using System.Text;
using BookStudio.Core.Books;
using BookStudio.Core.Publishing;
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
    int CoverIndex = 0)
{
    public byte[] CoverDrawing => Drawings[Math.Clamp(CoverIndex, 0, Drawings.Count - 1)];
}

/// <summary>Builds the files for a colouring book: the KDP print interior (8.5 × 11 in, each drawing on
/// its own page with a blank back), the full paperback cover with spine, and a printable PDF for Etsy.</summary>
public static class ColouringBookLayout
{
    private const string TitleFont = "Fredoka";
    private const string TextFont = "Nunito";
    private const string Ink = "#1E1B2E";
    private const string Sun = "#FFC845";
    private const string SoftLine = "#C9C5D6";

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

    private static PageSize Trim => new((float)PrintSpec.TrimWidth, (float)PrintSpec.TrimHeight, Unit.Inch);

    /// <summary>The KDP print interior. No bleed: drawings stay inside the safe margins.</summary>
    public static byte[] Interior(LayoutBook book)
    {
        var totalPages = PrintSpec.InteriorPages(book.Drawings.Count);
        var used = PrintSpec.FrontMatterPages + book.Drawings.Count * 2 + 1;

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
                        col.Item().AlignCenter().Height(1.1f, Unit.Inch).Image(book.Logo).FitArea();
                    }

                    col.Item().PaddingTop(10).AlignCenter().Text(book.Title).FontFamily(TitleFont).FontSize(40).Bold().FontColor(Ink);
                    if (!string.IsNullOrWhiteSpace(book.Subtitle))
                    {
                        col.Item().AlignCenter().Text(book.Subtitle).FontSize(16).FontColor(Ink);
                    }

                    col.Item().AlignCenter().Text(book.PenName).FontSize(13).FontColor("#5C5870");
                    col.Item().PaddingTop(50).PaddingHorizontal(0.4f, Unit.Inch)
                        .Border(2).BorderColor(book.CoverColour).CornerRadius(18).Padding(22).Column(name =>
                        {
                            name.Spacing(18);
                            name.Item().AlignCenter().Text("This book belongs to").FontFamily(TitleFont).SemiBold().FontSize(18).FontColor(book.CoverColour);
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
                    col.Item().Text("No part of this book may be copied or sold without permission, except that the buyer may colour the pages for personal use.").FontSize(10);
                    col.Item().Text("About this book: every picture was chosen, checked and arranged by the author. " + Statement(book)).FontSize(10);
                    col.Item().Text("Tip: place a sheet of card behind the page when using markers.").FontSize(10);
                });
            });

            // 3. Colour-test page, so children can try their pens first, then its blank back.
            doc.Page(page =>
            {
                Setup(page, 0.9f);
                page.Content().Column(col =>
                {
                    col.Spacing(10);
                    col.Item().AlignCenter().Text("Test your colours").FontFamily(TitleFont).SemiBold().FontSize(28).FontColor(book.CoverColour);
                    col.Item().AlignCenter().Text("Try each pen or crayon in a box before you start.").FontSize(12).FontColor("#5C5870");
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
            BlankPage(doc);

            // 4. Each drawing on a right-hand page, with a blank back so markers don't bleed through.
            for (var i = 0; i < book.Drawings.Count; i++)
            {
                var drawing = book.Drawings[i];
                var number = i + 1;
                doc.Page(page =>
                {
                    Setup(page, 0.6f);
                    page.Content().Border(1.5f).BorderColor(SoftLine).CornerRadius(22).Padding(0.18f, Unit.Inch)
                        .AlignCenter().AlignMiddle().Image(drawing).FitArea();
                    page.Footer().PaddingTop(6).AlignCenter().Text(number.ToString(CultureInfo.InvariantCulture)).FontSize(9).FontColor("#8A869A");
                });
                BlankPage(doc);
            }

            // 5. A certificate to finish, then blank pages up to KDP's minimum and an even count.
            doc.Page(page =>
            {
                Setup(page, 0.9f);
                page.Content().Border(3).BorderColor(book.CoverColour).CornerRadius(28).Padding(0.5f, Unit.Inch).AlignMiddle().Column(col =>
                {
                    col.Spacing(18);
                    col.Item().AlignCenter().Text("Well done!").FontFamily(TitleFont).Bold().FontSize(44).FontColor(book.CoverColour);
                    col.Item().AlignCenter().Text("You coloured every page of").FontSize(16);
                    col.Item().AlignCenter().Text(book.Title).FontFamily(TitleFont).SemiBold().FontSize(22).FontColor(Ink);
                    col.Item().PaddingTop(30).AlignCenter().Text("Awarded to").FontSize(13).FontColor("#5C5870");
                    col.Item().PaddingHorizontal(60).Height(26).BorderBottom(1.5f).BorderColor(SoftLine);
                    col.Item().PaddingTop(10).AlignCenter().Text("Date").FontSize(13).FontColor("#5C5870");
                    col.Item().PaddingHorizontal(120).Height(26).BorderBottom(1.5f).BorderColor(SoftLine);
                    if (book.Logo is not null)
                    {
                        col.Item().PaddingTop(30).AlignCenter().Height(0.7f, Unit.Inch).Image(book.Logo).FitArea();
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
    public static byte[] Cover(LayoutBook book)
    {
        var interiorPages = PrintSpec.InteriorPages(book.Drawings.Count);
        var (width, height) = PrintSpec.CoverSize(interiorPages);
        var spine = (float)PrintSpec.SpineWidth(interiorPages);
        var panel = (float)(PrintSpec.TrimWidth + PrintSpec.Bleed);
        var bleed = (float)PrintSpec.Bleed;

        return Document.Create(doc => doc.Page(page =>
        {
            page.Size(new PageSize((float)width, (float)height, Unit.Inch));
            page.DefaultTextStyle(t => t.FontFamily(TextFont));
            page.Content().Row(row =>
            {
                row.ConstantItem(panel, Unit.Inch).Element(e => Back(e, book, bleed));

                // Spine: text only when the book is thick enough (KDP: 79+ pages).
                row.ConstantItem(spine, Unit.Inch).Background(Darken(book.CoverColour, 0.25)).AlignMiddle().AlignCenter().Element(e =>
                {
                    if (interiorPages >= PrintSpec.MinPagesForSpineText)
                    {
                        e.RotateLayoutClockwise().Text($"{book.Title} · {book.PenName}").FontFamily(TitleFont).SemiBold().FontSize(9).FontColor(Colors.White);
                    }
                });

                row.ConstantItem(panel, Unit.Inch).Element(e => Front(e, book, bleed));
            });
        })).GeneratePdf();
    }

    /// <summary>The front cover alone as a PNG, for the app's screens and store listings.</summary>
    public static byte[] FrontCoverImage(LayoutBook book, int dpi = 150)
    {
        var images = Document.Create(doc => doc.Page(page =>
        {
            page.Size(Trim);
            page.DefaultTextStyle(t => t.FontFamily(TextFont));
            page.Content().Element(e => Front(e, book, 0));
        })).GenerateImages(new ImageGenerationSettings { RasterDpi = dpi, ImageFormat = ImageFormat.Png });
        return images.First();
    }

    /// <summary>A printable PDF for Etsy: one drawing per letter-size page, no blank backs.</summary>
    public static byte[] Printable(LayoutBook book, byte[] frontCoverPng)
    {
        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(Trim);
                page.Content().Image(frontCoverPng).FitArea();
            });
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

                    col.Item().Text($"Copyright © {book.Year} {book.PenName}. For personal use only: print as many copies as you like for your family or classroom; please don't resell or share the file.").FontSize(10);
                    col.Item().Text(Statement(book)).FontSize(10);
                });
            });
            for (var i = 0; i < book.Drawings.Count; i++)
            {
                var drawing = book.Drawings[i];
                var number = i + 1;
                doc.Page(page =>
                {
                    Setup(page, 0.5f);
                    page.Content().Border(1.5f).BorderColor(SoftLine).CornerRadius(22).Padding(0.15f, Unit.Inch)
                        .AlignCenter().AlignMiddle().Image(drawing).FitArea();
                    page.Footer().PaddingTop(4).AlignCenter().Text($"{book.Title} · {number}").FontSize(8).FontColor("#8A869A");
                });
            }
        }).GeneratePdf();
    }

    /// <summary>The front: title at the top, the drawing on a white card, the logo and age badge at the bottom.
    /// <paramref name="bleed"/> is extra space on the outer edges that is cut off when printed.</summary>
    private static void Front(IContainer container, LayoutBook book, float bleed)
    {
        container.Background(book.CoverColour).Layers(layers =>
        {
            layers.Layer().Svg(Confetti(book.Title, 850, 1100)).FitArea();
            layers.PrimaryLayer()
                .PaddingTop(0.45f + bleed, Unit.Inch).PaddingBottom(0.45f + bleed, Unit.Inch)
                .PaddingLeft(0.45f, Unit.Inch).PaddingRight(0.45f + bleed, Unit.Inch)
                .Decoration(d =>
                {
                    d.Before().PaddingBottom(14).Column(title =>
                    {
                        title.Spacing(4);
                        title.Item().AlignCenter().Text("COLOURING BOOK").FontFamily(TitleFont).SemiBold().FontSize(14).LetterSpacing(0.15f).FontColor(Sun);
                        title.Item().AlignCenter().Text(book.Title).FontFamily(TitleFont).Bold().FontSize(TitleSize(book.Title)).LineHeight(1.05f).FontColor(Colors.White);
                        if (!string.IsNullOrWhiteSpace(book.Subtitle))
                        {
                            title.Item().AlignCenter().Text(book.Subtitle).FontSize(18).FontColor(Colors.White);
                        }
                    });
                    d.Content().Background(Colors.White).CornerRadius(26).Padding(0.3f, Unit.Inch)
                        .AlignCenter().AlignMiddle().Image(book.CoverDrawing).FitArea();
                    d.After().PaddingTop(14).Row(row =>
                    {
                        row.RelativeItem().AlignLeft().AlignMiddle().Element(e => Maker(e, book, 0.75f));
                        row.AutoItem().AlignMiddle().Element(e => AgeBadge(e, book));
                    });
                });
        });
    }

    /// <summary>The back: what's inside, three sample pages, the age badge and the maker. The bottom-right
    /// corner stays empty for the barcode KDP prints there.</summary>
    private static void Back(IContainer container, LayoutBook book, float bleed)
    {
        var samples = Enumerable.Range(0, book.Drawings.Count).Where(i => i != book.CoverIndex).Take(3).Select(i => book.Drawings[i]).ToList();
        container.Background(book.CoverColour).Layers(layers =>
        {
            layers.Layer().Svg(Confetti(book.Title + " back", 850, 1100)).FitArea();
            layers.PrimaryLayer()
                .PaddingTop(0.6f + bleed, Unit.Inch).PaddingBottom(0.5f + bleed, Unit.Inch)
                .PaddingLeft(0.6f + bleed, Unit.Inch).PaddingRight(0.6f, Unit.Inch)
                .Column(col =>
                {
                    col.Spacing(16);
                    col.Item().Text("What's inside").FontFamily(TitleFont).Bold().FontSize(26).FontColor(Colors.White);
                    col.Item().Text(book.BackCoverText).FontSize(14).LineHeight(1.45f).FontColor(Colors.White);
                    if (samples.Count > 0)
                    {
                        col.Item().PaddingTop(8).Row(row =>
                        {
                            row.Spacing(12);
                            foreach (var sample in samples)
                            {
                                row.RelativeItem().Height(2.6f, Unit.Inch).Background(Colors.White).CornerRadius(14).Padding(8).AlignCenter().AlignMiddle().Image(sample).FitArea();
                            }
                        });
                    }

                    col.Item().PaddingTop(6).Element(e => AgeBadge(e, book));
                    col.Item().ExtendVertical().AlignBottom().Row(row =>
                    {
                        row.RelativeItem().AlignBottom().Element(e => Maker(e, book, 0.65f));
                        // KDP prints the barcode in a 2 × 1.2 in box at the bottom right.
                        row.ConstantItem(2.3f, Unit.Inch);
                    });
                });
        });
    }

    /// <summary>The logo on a white badge when there is one, otherwise the pen name.</summary>
    private static void Maker(IContainer container, LayoutBook book, float logoHeight)
    {
        if (book.Logo is not null)
        {
            container.AlignLeft().Background(Colors.White).CornerRadius(14).PaddingVertical(6).PaddingHorizontal(10)
                .Height(logoHeight, Unit.Inch).MaxWidth(2.6f, Unit.Inch).Image(book.Logo).FitArea();
        }
        else
        {
            container.Text(book.PenName).FontFamily(TitleFont).SemiBold().FontSize(14).FontColor(Colors.White);
        }
    }

    private static void AgeBadge(IContainer container, LayoutBook book) =>
        container.AlignLeft().Background(Sun).CornerRadius(999).PaddingVertical(8).PaddingHorizontal(18)
            .Text($"Ages {book.AgeRange}").FontFamily(TitleFont).Bold().FontSize(20).FontColor(Ink);

    private static void Setup(PageDescriptor page, float marginInches)
    {
        page.Size(Trim);
        page.Margin(marginInches, Unit.Inch);
        page.DefaultTextStyle(t => t.FontFamily(TextFont).FontColor(Ink));
    }

    private static void BlankPage(IDocumentContainer doc) => doc.Page(page =>
    {
        page.Size(Trim);
        page.Content().Text("");
    });

    private static string Statement(LayoutBook book) =>
        string.IsNullOrWhiteSpace(book.Disclosure.Statement) ? "Some artwork was made with the help of AI tools." : book.Disclosure.Statement;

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
