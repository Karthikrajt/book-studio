using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Files;
using BookStudio.Infrastructure.Imaging;

namespace BookStudio.Tests.Colouring;

public sealed class LineArtTests
{
    private static async Task<byte[]> FakeDrawing(string subject) =>
        (await new FakeImageModel().GenerateAsync(new ImageRequest("colouring.line-art", subject, 1024, 1536))).Png;

    [Fact]
    public void Png_round_trips_with_the_same_pixels()
    {
        var bitmap = new GreyBitmap(31, 17);
        bitmap.DrawLine(2, 2, 28, 14, 3);
        var copy = GreyBitmap.FromImageBytes(bitmap.ToPng());
        Assert.Equal(bitmap.Pixels, copy.Pixels);
    }

    [Fact]
    public async Task Clean_page_is_300_dpi_pure_black_and_white_and_passes_the_checks()
    {
        var page = LineArtProcessor.Clean(await FakeDrawing("a cow in a meadow"));

        Assert.Equal(PrintSpec.DrawingPixels, (page.Width, page.Height));
        Assert.All(page.Pixels, p => Assert.True(p is 0 or 255));
        var checks = PageChecker.CheckImage(page, "3-6");
        Assert.All(checks, c => Assert.True(c.Passed, $"{c.Name}: {c.Detail}"));
    }

    [Fact]
    public void Clean_up_removes_grey_and_specks()
    {
        var source = new GreyBitmap(400, 600);
        source.DrawEllipse(200, 300, 120, 160, 8);
        source.Pixels[10 * 400 + 10] = 0; // a speck
        for (var i = 0; i < 400 * 50; i++)
        {
            source.Pixels[i + 400 * 500] = 200; // light grey band
        }

        var page = LineArtProcessor.Clean(source.ToPng());
        Assert.True(page.GreyShare() < 0.002);
    }

    [Fact]
    public void Blank_or_shaded_pages_are_flagged()
    {
        var (w, h) = PrintSpec.DrawingPixels;
        var blank = new GreyBitmap(w, h);
        Assert.Contains(PageChecker.CheckImage(blank, "4-8"), c => c.Name == "Enough white space" && !c.Passed);

        var grey = new GreyBitmap(w, h, 128);
        Assert.Contains(PageChecker.CheckImage(grey, "4-8"), c => c.Name == "No grey shading" && !c.Passed);
    }

    [Fact]
    public void Drawing_touching_the_edge_is_flagged()
    {
        var (w, h) = PrintSpec.DrawingPixels;
        var page = new GreyBitmap(w, h);
        page.DrawEllipse(w / 2f, h / 2f, w / 2f, h / 3f, 12);
        Assert.Contains(PageChecker.CheckImage(page, "4-8"), c => c.Name == "Inside safe margins" && !c.Passed);
    }

    [Fact]
    public void Unsafe_subject_is_flagged() =>
        Assert.False(PageChecker.CheckSubject(new ContentSafety(), "Mickey Mouse with a gun").Passed);

    [Fact]
    public void File_store_refuses_paths_outside_its_folder()
    {
        var store = new LocalFileStore(Path.GetTempPath());
        Assert.Throws<ArgumentException>(() => store.FullPath("../etc/passwd"));
        Assert.Throws<ArgumentException>(() => store.FullPath("/etc/passwd"));
        Assert.Throws<ArgumentException>(() => store.FullPath("books//x.png"));
        Assert.EndsWith("books/a/b.png", store.FullPath("books/a/b.png"));
    }

    [Fact]
    public void Page_list_is_cut_to_the_page_count()
    {
        var (title, _, hero, blurb, pages) = ColouringGenerator.ParsePageList("""{"title":"T","pages":[{"subject":"a"},{"subject":"b"},{"subject":" "},{"subject":"c"}]}""", 2);
        Assert.Equal("T", title);
        Assert.Equal(["a", "b"], pages.Select(p => p.Subject));
        Assert.All(pages, p => Assert.Null(p.Name));
        Assert.Null(hero);
        Assert.Null(blurb);
    }

    [Fact]
    public void Page_list_reads_each_page_name_and_fact()
    {
        var (_, _, hero, blurb, pages) = ColouringGenerator.ParsePageList(
            """{"hero":"a girl named Meena in a yellow dress","blurb":" Twelve sunny pictures. ","pages":[{"subject":"a bee on a flower","name":" Busy Bee ","fact":"Bees make honey."},{"subject":"a kite","name":"","fact":3}]}""", 5);
        Assert.Equal("a girl named Meena in a yellow dress", hero);
        Assert.Equal("Twelve sunny pictures.", blurb);
        Assert.Equal(2, pages.Count);
        Assert.Equal("Busy Bee", pages[0].Name);
        Assert.Equal("Bees make honey.", pages[0].Fact);
        Assert.Null(pages[1].Name);
        Assert.Null(pages[1].Fact);
    }
}

public sealed class LayoutTests
{
    [Fact]
    public async Task Cover_is_one_page_and_interior_has_blank_backs()
    {
        var drawing = (await new FakeImageModel().GenerateAsync(new ImageRequest("k", "a cow", 512, 768))).Png;
        var page = LineArtProcessor.Clean(drawing).ToPng();
        var book = new BookStudio.Infrastructure.Layout.LayoutBook("Cows", "Ten cows", "Pen", "3-6", 2026,
            new BookStudio.Core.Publishing.AiDisclosure { Statement = "Made with AI." }, Enumerable.Repeat(page, 10).ToList(), "Back text");

        var cover = BookStudio.Infrastructure.Layout.ColouringBookLayout.Cover(book);
        var interior = BookStudio.Infrastructure.Layout.ColouringBookLayout.Interior(book);

        Assert.Equal(1, CountPages(cover));
        Assert.Equal(PrintSpec.InteriorPages(10), CountPages(interior));
    }

    [Fact]
    public async Task Interior_without_blank_backs_has_headings_and_facts_and_one_page_per_drawing()
    {
        var drawing = (await new FakeImageModel().GenerateAsync(new ImageRequest("k", "a bee", 512, 768))).Png;
        var page = LineArtProcessor.Clean(drawing).ToPng();
        var words = Enumerable.Range(1, 30).Select(i => new BookStudio.Infrastructure.Layout.LayoutPage($"Colour the Busy Bee {i}!", "Bees visit flowers to collect sweet nectar.")).ToList();
        var book = new BookStudio.Infrastructure.Layout.LayoutBook("Bees", "Busy bees", "Pen", "3-6", 2026,
            new BookStudio.Core.Publishing.AiDisclosure { Statement = "Made with AI." }, Enumerable.Repeat(page, 30).ToList(), "Back text")
        {
            Pages = words,
            BlankBacks = false,
        };

        var interior = BookStudio.Infrastructure.Layout.ColouringBookLayout.Interior(book);
        var printable = BookStudio.Infrastructure.Layout.ColouringBookLayout.Printable(book, BookStudio.Infrastructure.Layout.ColouringBookLayout.FrontCoverImage(book, 30));

        Assert.Equal(PrintSpec.InteriorPages(30, blankBacks: false), CountPages(interior));
        Assert.Equal(34, PrintSpec.InteriorPages(30, blankBacks: false));
        Assert.Equal(32, CountPages(printable));
    }

    private static int CountPages(byte[] pdf) =>
        System.Text.RegularExpressions.Regex.Matches(System.Text.Encoding.Latin1.GetString(pdf), @"/Type\s*/Page[^s]").Count;
}
