using BookStudio.Core.Books;
using BookStudio.Core.Comics;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Settings;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace BookStudio.Infrastructure.Layout;

/// <summary>One story page: its full-colour picture (already cut to the page's shape) and its words.</summary>
/// <param name="Placement"><see cref="StoryRules.Top"/> or <see cref="StoryRules.Bottom"/>.</param>
public sealed record StoryLayoutPage(byte[] Picture, string Text, string Placement);

/// <summary>One story of a story collection: its title, then its parts in order, each a picture (already cut to
/// shape) followed by its paragraphs, and the kind's closing line.</summary>
public sealed record CollectionLayoutStory(string Title, IReadOnlyList<CollectionLayoutPart> Parts, string Closing)
{
    /// <summary>The true facts printed after a history story. Empty in other books.</summary>
    public IReadOnlyList<string> Facts { get; init; } = [];
}

/// <summary>A picture and the paragraphs that follow it.</summary>
public sealed record CollectionLayoutPart(byte[] Picture, IReadOnlyList<string> Paragraphs);

/// <summary>What the picture story interior needs.</summary>
public sealed record StoryLayoutBook(
    string Title,
    string? Subtitle,
    string PenName,
    string AgeRange,
    int Year,
    AiDisclosure Disclosure,
    IReadOnlyList<StoryLayoutPage> Pages)
{
    public string? Author { get; init; }
    public byte[]? Logo { get; init; }

    /// <summary>The approved story picture chart, printed on the "Meet the characters" page. Null leaves the page
    /// with its heading only.</summary>
    public byte[]? Chart { get; init; }

    public IReadOnlyList<string> Talk { get; init; } = [];
    public IReadOnlyList<string> Helps { get; init; } = [];
    public StoryTexts Texts { get; init; } = new();
    public string CopyrightNote { get; init; } = "";

    /// <summary>Null for the KDP interior (square pages with bleed). A home-printer paper size (US Letter, A4) for the
    /// Etsy printable: the same pages laid out on that paper with a printer's margin, the front cover first, and no
    /// blank pages.</summary>
    public PrintableSize? Paper { get; init; }

    /// <summary>The book's cover and words, for the printable's cover, welcome page, certificate, goodbye page and foot, as in every
    /// other printable (specs/086-printable-look). Ignored for the KDP interior.</summary>
    public LayoutBook? Cover { get; init; }

    /// <summary>The front cover picture, printed as the first page of a printable. Ignored for the KDP interior.</summary>
    public byte[]? FrontCover { get; init; }

    /// <summary>A comic's pages, lettered by the app (Phase 22): the book is then 8.5 × 11 in, with a
    /// "Make your own comic" page after "The End". Null for picture stories.</summary>
    public IReadOnlyList<ComicSheet>? ComicPages { get; init; }
}

/// <summary>The KDP interior of a picture story book: square 8.5 in pages with bleed, in full colour. Front matter
/// (title, copyright and dedication, the characters), one page per story page with its words set in a soft panel
/// over the picture's calm side, then "The End", the talk questions and what the book helps with. Blank pages make
/// up KDP's minimum and an even count (<see cref="StoryRules.InteriorPages"/>).</summary>
public static class StoryBookLayout
{
    private const string TitleFont = "Fredoka";
    private const string TextFont = "Nunito";
    private const string TamilFont = "Noto Sans Tamil";
    private const string Ink = "#1E1B2E";
    private const string Soft = "#FFF8E6";
    private const string Primary = "#4F3BD1";

    /// <summary>Inside KDP's safe area: 0.375 in from the trim, plus the bleed on the outer edges.</summary>
    private const float Safe = 0.6f;

    /// <summary>A home printer's margin, inside which a printable's pages are laid out.</summary>
    private const float PrinterMargin = 0.5f;

    private static PageSize SizeFor(StoryLayoutBook book) => book.Paper is { } paper
        ? new((float)paper.WidthInches, (float)paper.HeightInches, Unit.Inch)
        : book.ComicPages is not null
        ? new((float)ComicRules.PageWidthWithBleed, (float)ComicRules.PageHeightWithBleed, Unit.Inch)
        : new((float)StoryRules.PageWidthWithBleed, (float)StoryRules.PageHeightWithBleed, Unit.Inch);

    private static float SafeFor(StoryLayoutBook book) => book.Paper is null ? Safe : PrinterMargin;

    public static byte[] Interior(StoryLayoutBook book)
    {
        ColouringBookLayout.EnsureFonts();
        var comic = book.ComicPages;
        var total = book.Paper is not null ? 0 : comic is not null ? ComicRules.InteriorPages(comic.Count) : StoryRules.InteriorPages(book.Pages.Count);
        var used = comic is not null
            ? ComicRules.FrontMatterPages + comic.Count + ComicRules.BackMatterPages
            : StoryRules.FrontMatterPages + book.Pages.Count + StoryRules.BackMatterPages;

        return Document.Create(doc =>
        {
            FrontMatter(doc, book);

            StorySheets(doc, book);

            Page(doc, book, Soft, c => c.AlignMiddle().AlignCenter().Text(book.Texts.TheEnd).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(48).FontColor(Primary));

            if (comic is not null)
            {
                // Free: empty frames and bubbles for the child's own comic.
                Page(doc, book, Colors.White, c => c.Padding(SafeFor(book) * 0.6f, Unit.Inch).Column(col =>
                {
                    col.Spacing(6);
                    col.Item().AlignCenter().Text(book.Texts.MakeYourOwnHeading).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(26).FontColor(Primary);
                    col.Item().ExtendVertical().AlignCenter().Draw(ComicSvg.MakeYourOwn());
                }));
            }

            Page(doc, book, Colors.White, c => c.Padding(SafeFor(book), Unit.Inch).Column(col =>
            {
                col.Spacing(14);
                col.Item().PaddingTop(0.4f, Unit.Inch).Text(book.Texts.TalkHeading).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(26).FontColor(Primary);
                foreach (var question in book.Talk)
                {
                    col.Item().Text($"• {question}").FontSize(18);
                }
            }));

            Page(doc, book, Soft, c => c.Padding(SafeFor(book), Unit.Inch).Column(col =>
            {
                col.Spacing(12);
                col.Item().PaddingTop(0.4f, Unit.Inch).Text(book.Texts.HelpsHeading).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(26).FontColor(Primary);
                foreach (var line in book.Helps)
                {
                    col.Item().Text($"• {line}").FontSize(18);
                }
            }));

            BackMatter(doc, book);

            for (var i = used; i < total; i++)
            {
                Page(doc, book, Colors.White, _ => { });
            }
        }).GeneratePdf();
    }

    /// <summary>The pages of a comic or a picture story, without the front and back matter.</summary>
    private static void StorySheets(IDocumentContainer doc, StoryLayoutBook book)
    {
        var safe = SafeFor(book);
        foreach (var sheet in book.ComicPages ?? [])
        {
            // A comic page is drawn whole by the app; on home paper the panels fill the space inside the printer's margin.
            doc.Page(p =>
            {
                p.Size(SizeFor(book));
                p.Margin(book.Paper is null ? 0 : PrinterMargin, Unit.Inch);
                Foot(p, book);
                p.PageColor(Colors.White);
                p.Content().AlignCenter().AlignMiddle().Draw(book.Paper is null ? sheet : sheet.WithoutMargin());
            });
        }

        foreach (var page in book.Pages)
        {
            doc.Page(p =>
            {
                p.Size(SizeFor(book));
                p.DefaultTextStyle(t => t.FontFamily(TextFont, TamilFont).FontColor(Ink));
                if (book.Paper is not null)
                {
                    // Home paper isn't square: the picture fills the width and the words sit above or below it.
                    p.Margin(PrinterMargin, Unit.Inch);
                    Foot(p, book);
                    void Words(IContainer c) => c.Background(Soft).CornerRadius(14).PaddingVertical(12).PaddingHorizontal(16)
                        .Text(page.Text).FontSize(TextSize(page.Text)).LineHeight(1.3f).AlignCenter();
                    if (StoryRules.WordCount(page.Text) > LongPageWords || book.Paper.HeightInches < PrintableSize.A4.HeightInches)
                    {
                        // Long words, and all words on the shorter Letter paper, take the room they need and the picture shrinks into the
                        // rest, so both stay on one sheet.
                        p.Content().Decoration(sheet =>
                        {
                            if (page.Placement == StoryRules.Top)
                            {
                                sheet.Before().PaddingBottom(14).Element(Words);
                            }
                            else
                            {
                                sheet.After().PaddingTop(14).Element(Words);
                            }

                            sheet.Content().AlignCenter().AlignMiddle().Image(page.Picture).FitArea();
                        });
                        return;
                    }

                    p.Content().AlignMiddle().Column(col =>
                    {
                        col.Spacing(14);
                        if (page.Placement == StoryRules.Top)
                        {
                            col.Item().Element(Words);
                        }

                        col.Item().AlignCenter().MaxHeight((float)book.Paper.WidthInches - 2 * PrinterMargin + 0.1f, Unit.Inch).Image(page.Picture).FitArea();
                        if (page.Placement != StoryRules.Top)
                        {
                            col.Item().Element(Words);
                        }
                    });
                    return;
                }

                p.Margin(0);
                p.Content().Layers(layers =>
                {
                    layers.Layer().Image(page.Picture).FitUnproportionally();
                    layers.PrimaryLayer().Padding(safe, Unit.Inch).Element(e =>
                    {
                        var box = page.Placement == StoryRules.Top ? e.AlignTop() : e.AlignBottom();
                        box.Background("#E6FFFFFF").CornerRadius(14).PaddingVertical(12).PaddingHorizontal(16)
                            .Text(page.Text).FontSize(TextSize(page.Text)).LineHeight(1.3f).AlignCenter();
                    });
                });
            });
        }
    }

    /// <summary>A few pages of the printable as pictures, so a store listing shows what the buyer gets. For a
    /// collection: the opening page of a few stories.</summary>
    public static IReadOnlyList<byte[]> PrintablePreviews(StoryLayoutBook book, IReadOnlyList<CollectionLayoutStory>? stories, int count)
    {
        ColouringBookLayout.EnsureFonts();
        var paper = book with { Paper = PrintableSize.Letter };
        IReadOnlyList<T> Some<T>(IReadOnlyList<T> all) => [.. ColouringBookLayout.PreviewPages(all.Count, count).Select(i => all[i])];
        if (stories is not null)
        {
            return [.. Some(stories).Select(story => ColouringBookLayout.PreviewImages(doc => StoryPages(doc, paper, story, section: null))[0])];
        }

        var some = paper with { Pages = Some(book.Pages), ComicPages = book.ComicPages is { } comic ? Some(comic) : null };
        return ColouringBookLayout.PreviewImages(doc => StorySheets(doc, some));
    }

    /// <summary>Title page, copyright and dedication, and "Meet the characters" with the chart. A printable starts
    /// with its front cover.</summary>
    private static void FrontMatter(IDocumentContainer doc, StoryLayoutBook book)
    {
        if (book is { Paper: { } paper, Cover: { } cover })
        {
            ColouringBookLayout.PrintableCover(doc, cover, paper, SizeFor(book), book.FrontCover);
            ColouringBookLayout.PrintableEndPage(doc, cover, SizeFor(book), e => ColouringBookLayout.WelcomePage(e, cover, paper, 0));
            MeetPage(doc, book);
            return;
        }

        Page(doc, book, Soft, c => c.Padding(SafeFor(book), Unit.Inch).AlignMiddle().Column(col =>
        {
            col.Spacing(16);
            if (book.Logo is not null)
            {
                col.Item().AlignCenter().Height(1.1f, Unit.Inch).Image(book.Logo).FitArea();
            }

            col.Item().AlignCenter().Text(book.Title).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(ColouringBookLayout.TitleSize(book.Title)).FontColor(Primary).AlignCenter();
            if (!string.IsNullOrWhiteSpace(book.Subtitle))
            {
                col.Item().AlignCenter().Text(book.Subtitle).FontSize(18).FontColor(Ink).AlignCenter();
            }

            col.Item().PaddingTop(20).AlignCenter().Text(book.Author ?? book.PenName).FontSize(16).FontColor(Ink);
        }));

        Page(doc, book, Colors.White, c => c.Padding(SafeFor(book), Unit.Inch).Column(col =>
        {
            col.Item().PaddingTop(1.2f, Unit.Inch).AlignCenter().Text(book.Texts.Dedication).Italic().FontSize(16).FontColor(Ink).AlignCenter();
            col.Item().ExtendVertical().AlignBottom().Column(small =>
            {
                small.Spacing(6);
                small.Item().Text($"{book.Title}. Copyright © {book.Year} {book.PenName}. All rights reserved.").FontSize(9).FontColor(Ink);
                if (!string.IsNullOrWhiteSpace(book.CopyrightNote))
                {
                    small.Item().Text(book.CopyrightNote).FontSize(9).FontColor(Ink);
                }

                small.Item().Text(string.IsNullOrWhiteSpace(book.Disclosure.Statement) ? "The pictures were made with the help of AI tools and chosen, checked and edited by the author." : book.Disclosure.Statement).FontSize(9).FontColor(Ink);
            });
        }));

        MeetPage(doc, book);
    }

    /// <summary>A printable ends with the certificate and the goodbye page. Nothing for the KDP interior.</summary>
    private static void BackMatter(IDocumentContainer doc, StoryLayoutBook book)
    {
        if (book is not { Paper: not null, Cover: { } cover })
        {
            return;
        }

        if (!GrownUps.Are(book.AgeRange))
        {
            ColouringBookLayout.PrintableEndPage(doc, cover, SizeFor(book), e => ColouringBookLayout.CertificatePage(e, cover));
        }

        ColouringBookLayout.PrintableEndPage(doc, cover, SizeFor(book), e => ColouringBookLayout.GoodbyePage(e, cover));
    }

    /// <summary>The brand, the website and the page number at the foot of a printable's page. Nothing for the KDP interior.</summary>
    private static void Foot(PageDescriptor page, StoryLayoutBook book)
    {
        if (book is { Paper: not null, Cover: { } cover })
        {
            page.MarginBottom(FootMargin, Unit.Inch);
            page.Footer().Height(FootHeight, Unit.Inch).PaddingTop(3).Element(e => ColouringBookLayout.Footer(e, cover));
        }
    }

    private const float FootMargin = 0.3f;
    private const float FootHeight = 0.3f;

    private static void MeetPage(IDocumentContainer doc, StoryLayoutBook book) =>
        Page(doc, book, Soft, c => c.Padding(SafeFor(book), Unit.Inch).Column(col =>
        {
            col.Spacing(14);
            col.Item().AlignCenter().Text(book.Texts.MeetHeading).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(28).FontColor(Primary);
            if (book.Chart is not null)
            {
                col.Item().ExtendVertical().AlignMiddle().Image(book.Chart).FitArea();
            }
        }));

    /// <summary>The interior of a story collection (Phase 15): the front matter, a contents page with each story's
    /// page number, every story starting on a new page with its pictures between its paragraphs and the kind's
    /// closing line, then what the book helps with. <paramref name="blankPages"/> blank pages at the end make up
    /// KDP's minimum and an even count (the caller lays out once to count, then again with the blanks).</summary>
    public static byte[] CollectionInterior(StoryLayoutBook book, IReadOnlyList<CollectionLayoutStory> stories, int blankPages = 0)
    {
        ColouringBookLayout.EnsureFonts();

        // In the printed book every story starts on a right-hand (odd) page, as in a bought story book: a blank page
        // goes before a story that would start on the left. Each story is laid out on its own first to count its
        // pages. A home printable has no left and right, so it needs no blanks.
        var blankBefore = StoryStarts(book, stories).Select(s => s.BlankBefore).ToArray();
        return Document.Create(doc =>
        {
            FrontMatter(doc, book);

            Page(doc, book, Colors.White, c => c.Padding(SafeFor(book), Unit.Inch).Column(col =>
            {
                col.Spacing(10);
                col.Item().PaddingBottom(10).Text(book.Texts.ContentsHeading).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(28).FontColor(Primary);
                for (var i = 0; i < stories.Count; i++)
                {
                    var section = $"story-{i + 1}";
                    var title = stories[i].Title;
                    col.Item().Row(row =>
                    {
                        row.ConstantItem(28).Text($"{i + 1}.").FontSize(15).FontColor(Primary).SemiBold();
                        row.RelativeItem().Text(title).FontSize(15);
                        row.ConstantItem(40).AlignRight().Text(t => t.BeginPageNumberOfSection(section).FontSize(15));
                    });
                }
            }));

            for (var i = 0; i < stories.Count; i++)
            {
                if (blankBefore[i])
                {
                    Page(doc, book, Colors.White, _ => { });
                }

                StoryPages(doc, book, stories[i], $"story-{i + 1}");
            }

            Page(doc, book, Soft, c => c.Padding(SafeFor(book), Unit.Inch).Column(col =>
            {
                col.Spacing(12);
                col.Item().PaddingTop(0.4f, Unit.Inch).Text(book.Texts.HelpsHeading).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(26).FontColor(Primary);
                foreach (var line in book.Helps)
                {
                    col.Item().Text($"• {line}").FontSize(18);
                }
            }));

            BackMatter(doc, book);

            for (var i = 0; i < blankPages; i++)
            {
                Page(doc, book, Colors.White, _ => { });
            }
        }).GeneratePdf();
    }

    /// <summary>Where each story of a collection starts, and whether a blank page goes before it so that it starts on
    /// a right-hand (odd) page. The front matter and contents take <see cref="StoryPartRules.FrontMatterPages"/> pages.
    /// A printable (<see cref="StoryLayoutBook.Paper"/>) has no blanks.</summary>
    internal static List<(int Start, bool BlankBefore)> StoryStarts(StoryLayoutBook book, IReadOnlyList<CollectionLayoutStory> stories)
    {
        var starts = new List<(int, bool)>();
        var next = StoryPartRules.FrontMatterPages + 1;
        foreach (var story in stories)
        {
            var blank = book.Paper is null && next % 2 == 0;
            if (blank)
            {
                next++;
            }

            starts.Add((next, blank));
            next += PdfInspector.Read(Document.Create(d => StoryPages(d, book, story, section: null)).GeneratePdf()).PageCount;
        }

        return starts;
    }

    /// <summary>One story of a collection: its title (marked as a section for the contents page, when given), its
    /// pictures and paragraphs, and the closing line, with page numbers.</summary>
    private static void StoryPages(IDocumentContainer doc, StoryLayoutBook book, CollectionLayoutStory story, string? section) =>
        doc.Page(p =>
        {
            p.Size(SizeFor(book));
            p.Margin(SafeFor(book), Unit.Inch);
            p.PageColor(Colors.White);
            p.DefaultTextStyle(t => t.FontFamily(TextFont, TamilFont).FontColor(Ink));
            p.Content().Column(col =>
            {
                col.Spacing(10);
                var title = col.Item();
                if (section is not null)
                {
                    title = title.Section(section);
                }

                title.Text(story.Title).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(ColouringBookLayout.TitleSize(story.Title) * 0.75f).FontColor(Primary);
                foreach (var part in story.Parts)
                {
                    col.Item().PaddingVertical(4).Height(3.8f, Unit.Inch).AlignCenter().Image(part.Picture).FitArea();
                    foreach (var paragraph in part.Paragraphs)
                    {
                        col.Item().Text(paragraph).FontSize(15).LineHeight(1.45f);
                    }
                }

                col.Item().PaddingTop(12).AlignCenter().Text(story.Closing).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(20).FontColor(Primary);
                if (story.Facts.Count > 0)
                {
                    col.Item().PaddingTop(12).Background(Soft).Padding(14).Column(facts =>
                    {
                        facts.Spacing(6);
                        facts.Item().EnsureSpace(80).Text(book.Texts.FactsHeading).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(18).FontColor(Primary);
                        foreach (var fact in story.Facts)
                        {
                            facts.Item().ShowEntire().Text($"• {fact}").FontSize(13).LineHeight(1.35f);
                        }

                        facts.Item().ShowEntire().PaddingTop(4).Text(book.Texts.FactsNote).Italic().FontSize(11).LineHeight(1.35f);
                    });
                }
            });
            if (book is { Paper: not null, Cover: not null })
            {
                Foot(p, book);
                return;
            }

            p.Footer().AlignCenter().Text(t => t.CurrentPageNumber().FontSize(10).FontColor(Ink));
        });

    /// <summary>Above this many words an A4 printable shrinks the picture to make room. On Letter paper, which has little to spare under a
    /// full-width square picture, it always may.</summary>
    private const int LongPageWords = 45;

    /// <summary>About how much of a page's height, in percent, its words cover from the edge, with a little to spare. For the
    /// picture check: a short sentence hides much less than the third that the drawing leaves calm, which is the most it says.</summary>
    internal static int WordsPercent(string text)
    {
        const float averageLetter = 0.5f;
        var size = TextSize(text);
        var width = ((float)StoryRules.TrimSize - 2 * Safe) * 72 - 2 * 16;
        var lines = Math.Max(1, Math.Ceiling(text.Length * size * averageLetter / width));
        var height = Safe * 72 + 2 * 12 + lines * size * 1.3;
        var percent = height / (StoryRules.TrimSize * 72) * 100;
        return Math.Min(35, (int)Math.Ceiling(percent / 5) * 5);
    }

    /// <summary>Longer pages get slightly smaller words so they fit the panel.</summary>
    internal static float TextSize(string text) => StoryRules.WordCount(text) switch
    {
        <= 20 => 22,
        <= 35 => 19,
        <= 60 => 16,
        _ => 14,
    };

    private static void Page(IDocumentContainer doc, StoryLayoutBook book, string background, Action<IContainer> content) =>
        doc.Page(p =>
        {
            p.Size(SizeFor(book));
            p.Margin(0);
            p.PageColor(background);
            p.DefaultTextStyle(t => t.FontFamily(TextFont, TamilFont).FontColor(Ink));
            p.Content().Element(content);
        });
}
