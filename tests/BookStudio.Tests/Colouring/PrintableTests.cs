using BookStudio.Core.Books;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Imaging;
using BookStudio.Infrastructure.Layout;
using BookStudio.Infrastructure.Settings;

namespace BookStudio.Tests.Colouring;

/// <summary>The Etsy printable comes in every home-printer paper size, laid out for that paper, with a welcome
/// page; and the heroes are described so they look the same on every page.</summary>
public sealed class PrintableTests
{
    private static LayoutBook Book() =>
        new("Monsoon Days", "A Rainy-Day Colouring Book", "Dhi-Ruv’s Adventure", "3-7", 2026, new BookStudio.Core.Publishing.AiDisclosure { Statement = "Made with AI." },
            Enumerable.Repeat(new GreyBitmap(400, 600).ToPng(), 3).ToList(), "Back")
        {
            Pages = Enumerable.Range(1, 3).Select(i => new LayoutPage($"Colour the Puddle {i}!", "Puddles form when it rains.")).ToList(),
            BlankBacks = false,
        };

    private static List<(double W, double H)> PageSizes(byte[] pdf) =>
        System.Text.RegularExpressions.Regex.Matches(System.Text.Encoding.Latin1.GetString(pdf), @"/MediaBox\s*\[\s*0\s+0\s+([\d.]+)\s+([\d.]+)\s*\]")
            .Select(m => (double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture)))
            .ToList();

    [Theory]
    [InlineData("letter", 612, 792)]
    [InlineData("a4", 595.3, 841.9)]
    public void Every_page_is_laid_out_for_the_paper(string key, double width, double height)
    {
        var size = PrintableSize.ForKey(key)!;
        var sizes = PageSizes(ColouringBookLayout.Printable(Book(), size));

        Assert.Equal(7, sizes.Count); // cover, welcome page, 3 drawings, certificate, goodbye
        Assert.All(sizes, s => Assert.True(Math.Abs(s.W - width) < 1.5 && Math.Abs(s.H - height) < 1.5, $"Page is {s.W} × {s.H} pt, not {width} × {height}."));
    }

    [Fact]
    public void The_longest_words_still_take_one_page_each()
    {
        var long300 = string.Join(' ', Enumerable.Repeat("colouring", 29));
        var book = Book() with
        {
            WithHeroes = true,
            Printable = new PrintableWords
            {
                Hello = long300, Welcome = long300, Note = long300, Award = long300, Learned = long300, Cheer = long300, Farewell = long300,
                PromiseHeading = long300, Promise = long300, Sources = string.Join('\n', Enumerable.Repeat("National Zoo: Tiger", 25)),
            },
        };
        Assert.Equal(7, PageSizes(ColouringBookLayout.Printable(book, PrintableSize.Letter)).Count);
    }

    /// <summary>The owner's wish: parents see at once for which ages the book is, and the logo stays. Both stand below the picture.</summary>
    [Theory]
    [InlineData("3-6")]
    [InlineData(GrownUps.AgeRange)]
    public void The_cover_shows_the_logo_and_the_age_badge_below_a_painted_picture(string ages)
    {
        var picture = new GreyBitmap(400, 600).ToPng();
        var painted = Book() with { AgeRange = ages, CoverArt = picture, FullPicture = true, WordsInPicture = true, Author = string.Join(' ', Enumerable.Repeat("Longname", 6)) };
        var logo = PngWriter.WriteRgb(1, 1, [255, 0, 0], 72);
        foreach (var size in new[] { PrintableSize.A4, PrintableSize.Letter })
        {
            Assert.Equal(GrownUps.Are(ages) ? 6 : 7, PageSizes(ColouringBookLayout.Printable(painted with { Logo = logo }, size)).Count);

            var paper = new QuestPDF.Helpers.PageSize((float)size.WidthInches, (float)size.HeightInches, QuestPDF.Infrastructure.Unit.Inch);
            var cover = StbImageSharp.ImageResult.FromMemory(
                Assert.Single(ColouringBookLayout.PreviewImages(doc => ColouringBookLayout.PrintableCover(doc, painted with { Logo = logo }, size, paper), 50)), StbImageSharp.ColorComponents.RedGreenBlue);
            (int R, int G, int B) At(double fromLeft, double fromBottom)
            {
                var i = ((cover.Height - (int)(fromBottom * 50)) * cover.Width + (int)(fromLeft * 50)) * 3;
                return (cover.Data[i], cover.Data[i + 1], cover.Data[i + 2]);
            }

            Assert.Equal((255, 0, 0), At(1.0, 1.0));
            Assert.Equal((0x5B, 0x2A, 0x86), At(size.WidthInches - 1.0, 0.57));
        }
    }

    [Fact]
    public void A_book_for_adults_gets_no_certificate()
    {
        var book = Book() with { AgeRange = GrownUps.AgeRange };
        Assert.Equal(6, PageSizes(ColouringBookLayout.Printable(book, PrintableSize.A4)).Count);
        Assert.StartsWith("A4 PRINTABLE • FOR ADULTS • 3 COLOURING PAGES", ColouringBookLayout.CoverLine(book, PrintableSize.A4));
    }

    [Fact]
    public void The_cover_line_says_what_is_inside() =>
        Assert.Equal("A4 PRINTABLE • AGES 3–7 • 3 COLOURING PAGES + FUN FACTS", ColouringBookLayout.CoverLine(Book(), PrintableSize.A4));

    [Fact]
    public void The_plan_brings_the_books_own_words_but_never_sources()
    {
        var plan = ColouringGenerator.ParsePageList("""
            {"pages":[{"subject":"a tiger on a rock","name":"Tiger on a Big Rock"}],
             "extras":{"hello":"Get ready!","note":"","award":"Junior Tiger Explorer","promise":["I will be kind.","I will keep away."],"sources":"Made up"}}
            """, 1);
        Assert.Equal(new PrintableWords { Hello = "Get ready!", Award = "Junior Tiger Explorer", Promise = "I will be kind.\nI will keep away." }, plan.Printable);
        Assert.Equal(plan.Printable, PrintableWords.Parse(plan.Printable.ToJson()));
        Assert.Null(ColouringGenerator.ParsePageList("""{"pages":["a cow"]}""", 1).Printable.ToJson());
    }

    [Fact]
    public void The_welcome_page_counts_the_pictures()
    {
        Assert.Equal("Grab your crayons and bring these 3 pictures to life. Colour them any way you like: there are no wrong colours!", ColouringBookLayout.WelcomeLine(Book()));
        Assert.Equal("Welcome, Little Artist!", new BookTexts().WelcomeHeading);
    }

    [Fact]
    public void Letter_keeps_the_old_file_name_and_other_sizes_sit_beside_it()
    {
        var id = Guid.NewGuid();
        var letter = BookFiles.Printable(id, 2, PrintableSize.Letter);
        Assert.Equal(BookFiles.Printable(id, 2), letter);
        Assert.EndsWith("/v2/printable-a4.pdf", BookFiles.Printable(id, 2, PrintableSize.A4));
        Assert.Equal(BookFiles.Printable(id, 2, PrintableSize.A4), BookFiles.PrintableBeside(letter, PrintableSize.A4));
        Assert.Equal(["US Letter", "A4"], PrintableSize.All.Select(s => s.Name));
    }

    [Fact]
    public void The_heroes_keep_their_own_hair_on_every_page()
    {
        var line = ColouringGenerator.HeroLine(BookDefaults.DefaultHeroes);
        Assert.Contains("the same on every page", line);
        Assert.Contains("never give one of them the other's hair", line);
        Assert.Contains("never tight curls", BookDefaults.DefaultHeroes);
        Assert.Contains("tight little curls", BookDefaults.DefaultHeroes);
        Assert.True(BookDefaults.DefaultHeroes.Length <= BookStudio.Core.Books.BookVersion.MaxHeroLength);
        Assert.Equal("", ColouringGenerator.HeroLine(" "));
    }
}
