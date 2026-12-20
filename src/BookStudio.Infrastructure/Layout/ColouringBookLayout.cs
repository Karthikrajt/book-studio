using BookStudio.Core.Books;
using BookStudio.Core.Publishing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace BookStudio.Infrastructure.Layout;

/// <summary>What the layout needs to know about a book.</summary>
public sealed record LayoutBook(
    string Title,
    string? Subtitle,
    string PenName,
    string AgeRange,
    int Year,
    AiDisclosure Disclosure,
    IReadOnlyList<byte[]> Drawings,
    string BackCoverText);

/// <summary>Builds the files for a colouring book: the KDP print interior (8.5 × 11 in, each drawing on
/// its own page with a blank back), the full paperback cover with spine, and a printable PDF for Etsy.</summary>
public static class ColouringBookLayout
{
    static ColouringBookLayout()
    {
        // QuestPDF Community licence: free for individuals and businesses under $1M a year.
        QuestPDF.Settings.License = LicenseType.Community;
    }

    private const string Primary = "#0E6B66";
    private const string DarkPanel = "#10312F";

    /// <summary>The KDP print interior. No bleed: drawings stay inside the safe margins.</summary>
    public static byte[] Interior(LayoutBook book)
    {
        var size = new PageSize((float)PrintSpec.TrimWidth, (float)PrintSpec.TrimHeight, Unit.Inch);
        var totalPages = PrintSpec.InteriorPages(book.Drawings.Count);
        var used = 2 + book.Drawings.Count * 2 + 1;

        return Document.Create(doc =>
        {
            // 1. Title page.
            doc.Page(page =>
            {
                page.Size(size);
                page.Margin(1, Unit.Inch);
                page.Content().AlignMiddle().Column(col =>
                {
                    col.Spacing(16);
                    col.Item().AlignCenter().Text(book.Title).FontSize(34).Bold();
                    if (!string.IsNullOrWhiteSpace(book.Subtitle))
                    {
                        col.Item().AlignCenter().Text(book.Subtitle).FontSize(16);
                    }

                    col.Item().AlignCenter().Text(book.PenName).FontSize(14);
                    col.Item().PaddingTop(40).AlignCenter().Text("This book belongs to:").FontSize(14);
                    col.Item().PaddingHorizontal(60).Height(30).BorderBottom(1);
                });
            });

            // 2. Copyright page, with the AI-use statement.
            doc.Page(page =>
            {
                page.Size(size);
                page.Margin(1, Unit.Inch);
                page.Content().AlignBottom().Column(col =>
                {
                    col.Spacing(8);
                    col.Item().Text($"{book.Title}").FontSize(11).Bold();
                    col.Item().Text($"Copyright © {book.Year} {book.PenName}. All rights reserved.").FontSize(10);
                    col.Item().Text("No part of this book may be copied or sold without permission, except that the buyer may colour the pages for personal use.").FontSize(10);
                    col.Item().Text("About this book: every picture was chosen, checked and arranged by the author. " +
                        (string.IsNullOrWhiteSpace(book.Disclosure.Statement) ? "Some artwork was made with the help of AI tools." : book.Disclosure.Statement)).FontSize(10);
                    col.Item().Text("Tip: place a sheet of card behind the page when using markers.").FontSize(10);
                });
            });

            // 3. Each drawing on a right-hand page, with a blank back so markers don't bleed through.
            foreach (var drawing in book.Drawings)
            {
                doc.Page(page =>
                {
                    page.Size(size);
                    page.Margin(0.75f, Unit.Inch);
                    page.Content().AlignCenter().AlignMiddle().Image(drawing).FitArea();
                });
                doc.Page(page =>
                {
                    page.Size(size);
                    page.Content().Text("");
                });
            }

            // 4. Closing page, then blank pages up to KDP's minimum and an even count.
            doc.Page(page =>
            {
                page.Size(size);
                page.Margin(1, Unit.Inch);
                page.Content().AlignMiddle().AlignCenter().Text("Well done! You finished the book.").FontSize(20).Bold();
            });
            for (var i = used; i < totalPages; i++)
            {
                doc.Page(page =>
                {
                    page.Size(size);
                    page.Content().Text("");
                });
            }
        }).GeneratePdf();
    }

    /// <summary>The full paperback cover: back, spine and front, with 0.125 in bleed on every side.</summary>
    public static byte[] Cover(LayoutBook book, byte[] frontDrawing)
    {
        var interiorPages = PrintSpec.InteriorPages(book.Drawings.Count);
        var (width, height) = PrintSpec.CoverSize(interiorPages);
        var spine = (float)PrintSpec.SpineWidth(interiorPages);
        var panel = (float)(PrintSpec.TrimWidth + PrintSpec.Bleed);

        return Document.Create(doc => doc.Page(page =>
        {
            page.Size(new PageSize((float)width, (float)height, Unit.Inch));
            page.Content().Row(row =>
            {
                // Back cover: short description; the bottom-right stays empty for KDP's barcode.
                row.ConstantItem(panel, Unit.Inch).Background(Primary).Padding(0.75f, Unit.Inch).Column(col =>
                {
                    col.Spacing(12);
                    col.Item().Text(book.Title).FontSize(20).Bold().FontColor(Colors.White);
                    col.Item().Text(book.BackCoverText).FontSize(12).FontColor(Colors.White).LineHeight(1.4f);
                    col.Item().Text($"Ages {book.AgeRange}").FontSize(12).FontColor(Colors.White);
                });

                // Spine: text only when the book is thick enough (KDP: 79+ pages).
                row.ConstantItem(spine, Unit.Inch).Background(DarkPanel).AlignMiddle().AlignCenter().Element(e =>
                {
                    if (interiorPages >= PrintSpec.MinPagesForSpineText)
                    {
                        e.RotateLayoutClockwise().Text($"{book.Title} · {book.PenName}").FontSize(9).FontColor(Colors.White);
                    }
                });

                row.ConstantItem(panel, Unit.Inch).Element(e => Front(e, book, frontDrawing));
            });
        })).GeneratePdf();
    }

    /// <summary>The front cover alone as a PNG, for the app's screens and store listings.</summary>
    public static byte[] FrontCoverImage(LayoutBook book, byte[] frontDrawing, int dpi = 150)
    {
        var images = Document.Create(doc => doc.Page(page =>
        {
            page.Size(new PageSize((float)PrintSpec.TrimWidth, (float)PrintSpec.TrimHeight, Unit.Inch));
            page.Content().Element(e => Front(e, book, frontDrawing));
        })).GenerateImages(new ImageGenerationSettings { RasterDpi = dpi, ImageFormat = ImageFormat.Png });
        return images.First();
    }

    /// <summary>A printable PDF for Etsy: one drawing per letter-size page, no blank backs.</summary>
    public static byte[] Printable(LayoutBook book, byte[] frontCoverPng)
    {
        var size = new PageSize((float)PrintSpec.TrimWidth, (float)PrintSpec.TrimHeight, Unit.Inch);
        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(size);
                page.Content().Image(frontCoverPng).FitArea();
            });
            doc.Page(page =>
            {
                page.Size(size);
                page.Margin(1, Unit.Inch);
                page.Content().AlignBottom().Column(col =>
                {
                    col.Spacing(8);
                    col.Item().Text($"Copyright © {book.Year} {book.PenName}. For personal use only: print as many copies as you like for your family or classroom; please don't resell or share the file.").FontSize(10);
                    col.Item().Text(string.IsNullOrWhiteSpace(book.Disclosure.Statement) ? "Some artwork was made with the help of AI tools." : book.Disclosure.Statement).FontSize(10);
                });
            });
            foreach (var drawing in book.Drawings)
            {
                doc.Page(page =>
                {
                    page.Size(size);
                    page.Margin(0.5f, Unit.Inch);
                    page.Content().AlignCenter().AlignMiddle().Image(drawing).FitArea();
                });
            }
        }).GeneratePdf();
    }

    private static void Front(IContainer container, LayoutBook book, byte[] drawing)
    {
        // Decoration keeps the title band and the footer on the page and gives the drawing what is left.
        container.Background(Colors.White).Decoration(d =>
        {
            d.Before().Background(Primary).PaddingVertical(0.5f, Unit.Inch).PaddingHorizontal(0.6f, Unit.Inch).Column(title =>
            {
                title.Spacing(6);
                title.Item().AlignCenter().Text(book.Title).FontSize(30).Bold().FontColor(Colors.White);
                if (!string.IsNullOrWhiteSpace(book.Subtitle))
                {
                    title.Item().AlignCenter().Text(book.Subtitle).FontSize(14).FontColor(Colors.White);
                }
            });
            d.Content().Padding(0.6f, Unit.Inch).AlignCenter().AlignMiddle().Image(drawing).FitArea();
            d.After().Background(DarkPanel).PaddingVertical(0.3f, Unit.Inch).AlignCenter()
                .Text($"{book.PenName} · Ages {book.AgeRange}").FontSize(13).FontColor(Colors.White);
        });
    }
}
