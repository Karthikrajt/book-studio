using BookStudio.Core.Books;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Settings;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace BookStudio.Infrastructure.Layout;

/// <summary>One story page: its full-colour picture (already cut to the page's shape) and its words.</summary>
/// <param name="Placement"><see cref="StoryRules.Top"/> or <see cref="StoryRules.Bottom"/>.</param>
public sealed record StoryLayoutPage(byte[] Picture, string Text, string Placement);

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

    private static PageSize Size => new((float)StoryRules.PageWidthWithBleed, (float)StoryRules.PageHeightWithBleed, Unit.Inch);

    public static byte[] Interior(StoryLayoutBook book)
    {
        ColouringBookLayout.EnsureFonts();
        var total = StoryRules.InteriorPages(book.Pages.Count);
        var used = StoryRules.FrontMatterPages + book.Pages.Count + StoryRules.BackMatterPages;

        return Document.Create(doc =>
        {
            Page(doc, Soft, c => c.Padding(Safe, Unit.Inch).AlignMiddle().Column(col =>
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

            Page(doc, Colors.White, c => c.Padding(Safe, Unit.Inch).Column(col =>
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

            Page(doc, Soft, c => c.Padding(Safe, Unit.Inch).Column(col =>
            {
                col.Spacing(14);
                col.Item().AlignCenter().Text(book.Texts.MeetHeading).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(28).FontColor(Primary);
                if (book.Chart is not null)
                {
                    col.Item().ExtendVertical().AlignMiddle().Image(book.Chart).FitArea();
                }
            }));

            foreach (var page in book.Pages)
            {
                doc.Page(p =>
                {
                    p.Size(Size);
                    p.Margin(0);
                    p.DefaultTextStyle(t => t.FontFamily(TextFont, TamilFont).FontColor(Ink));
                    p.Content().Layers(layers =>
                    {
                        layers.Layer().Image(page.Picture).FitUnproportionally();
                        layers.PrimaryLayer().Padding(Safe, Unit.Inch).Element(e =>
                        {
                            var box = page.Placement == StoryRules.Top ? e.AlignTop() : e.AlignBottom();
                            box.Background("#E6FFFFFF").CornerRadius(14).PaddingVertical(12).PaddingHorizontal(16)
                                .Text(page.Text).FontSize(TextSize(page.Text)).LineHeight(1.3f).AlignCenter();
                        });
                    });
                });
            }

            Page(doc, Soft, c => c.AlignMiddle().AlignCenter().Text(book.Texts.TheEnd).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(48).FontColor(Primary));

            Page(doc, Colors.White, c => c.Padding(Safe, Unit.Inch).Column(col =>
            {
                col.Spacing(14);
                col.Item().PaddingTop(0.4f, Unit.Inch).Text(book.Texts.TalkHeading).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(26).FontColor(Primary);
                foreach (var question in book.Talk)
                {
                    col.Item().Text($"• {question}").FontSize(18);
                }
            }));

            Page(doc, Soft, c => c.Padding(Safe, Unit.Inch).Column(col =>
            {
                col.Spacing(12);
                col.Item().PaddingTop(0.4f, Unit.Inch).Text(book.Texts.HelpsHeading).FontFamily(TitleFont, TamilFont).SemiBold().FontSize(26).FontColor(Primary);
                foreach (var line in book.Helps)
                {
                    col.Item().Text($"• {line}").FontSize(18);
                }
            }));

            for (var i = used; i < total; i++)
            {
                Page(doc, Colors.White, _ => { });
            }
        }).GeneratePdf();
    }

    /// <summary>Longer pages get slightly smaller words so they fit the panel.</summary>
    internal static float TextSize(string text) => StoryRules.WordCount(text) switch
    {
        <= 20 => 22,
        <= 35 => 19,
        _ => 16,
    };

    private static void Page(IDocumentContainer doc, string background, Action<IContainer> content) =>
        doc.Page(p =>
        {
            p.Size(Size);
            p.Margin(0);
            p.PageColor(background);
            p.DefaultTextStyle(t => t.FontFamily(TextFont, TamilFont).FontColor(Ink));
            p.Content().Element(content);
        });
}
