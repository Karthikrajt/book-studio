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

        Assert.Equal(5, sizes.Count); // cover, welcome page, 3 drawings
        Assert.All(sizes, s => Assert.True(Math.Abs(s.W - width) < 1.5 && Math.Abs(s.H - height) < 1.5, $"Page is {s.W} × {s.H} pt, not {width} × {height}."));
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
