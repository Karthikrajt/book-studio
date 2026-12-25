using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Money;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Imaging;
using BookStudio.Infrastructure.Layout;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Settings;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Books;

/// <summary>Phase 33: colouring books with a small finished colour picture and a colour guide at the top of every page to colour.</summary>
public sealed class ColourExampleTests : IAsyncLifetime
{
    private static readonly IReadOnlyList<string> Names = new BookTexts().GuideNames();
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    /// <summary>A 1024 × 1536 test picture: blue sky and an orange ball, with or without black outlines.</summary>
    private static byte[] Picture(bool outlines = true, bool hatched = false, bool blackBall = false)
    {
        const int w = 1024, h = 1536;
        var rgb = new byte[w * h * 3];
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var d = Math.Sqrt((x - 512) * (x - 512) + (y - 768) * (y - 768));
                var (r, g, b) = d < 300 ? (240, 140, 40) : (150, 205, 250);
                if ((outlines && Math.Abs(d - 300) < 6) || (blackBall && d < 300) || (hatched && d < 420 && (x + y) % 20 < 11))
                {
                    (r, g, b) = (15, 15, 20);
                }

                var i = (y * w + x) * 3;
                (rgb[i], rgb[i + 1], rgb[i + 2]) = ((byte)r, (byte)g, (byte)b);
            }
        }

        return PngWriter.WriteRgb(w, h, rgb, 100);
    }

    private static bool Passed(byte[] picture, string check) => ColourTrace.Check(picture, ColourTrace.Lines(picture)).Single(c => c.Name == check).Passed;

    [Fact]
    public void The_page_to_colour_keeps_the_outlines_and_drops_the_colours()
    {
        var picture = Picture();
        var lines = ColourTrace.Lines(picture);

        // The same shape as the picture, so both pages match, and big enough for print.
        Assert.Equal(1024d / 1536, (double)lines.Width / lines.Height, 3);
        Assert.True(lines.Width >= PrintSpec.DrawingPixels.Width && lines.Height >= PrintSpec.DrawingPixels.Height);
        Assert.All(lines.Pixels.Distinct(), p => Assert.True(p is 0 or 255));
        var scale = lines.Width / 1024d;
        Assert.Equal(255, lines[(int)(512 * scale), (int)(768 * scale)]);
        Assert.Equal(255, lines[(int)(100 * scale), (int)(100 * scale)]);
        Assert.Equal(0, lines[(int)(812 * scale), (int)(768 * scale)]);
        Assert.All(ColourTrace.Check(picture, lines), c => Assert.True(c.Passed, c.Detail));
    }

    [Fact]
    public void A_picture_without_black_outlines_is_flagged() => Assert.False(Passed(Picture(outlines: false), ColourTrace.OutlinesCheck));

    [Fact]
    public void Dense_black_lines_are_flagged() => Assert.False(Passed(Picture(hatched: true), ColourTrace.PatchesCheck));

    [Fact]
    public void A_black_shape_becomes_an_outline_to_colour_in()
    {
        var picture = Picture(blackBall: true);
        var lines = ColourTrace.Lines(picture);
        var scale = lines.Width / 1024d;

        Assert.Equal(255, lines[(int)(512 * scale), (int)(768 * scale)]);
        Assert.Equal(0, lines[(int)(815 * scale), (int)(768 * scale)]);
        Assert.True(Passed(picture, ColourTrace.PatchesCheck));
    }

    [Fact]
    public void The_guide_names_the_colours_of_the_picture()
    {
        var guide = ColourGuide.From(Picture(), Names);

        Assert.Equal(["Orange", "Light blue"], guide.Select(c => c.Name));
        Assert.Equal("#F08C28", guide[0].Hex);
    }

    [Theory]
    [InlineData(220, 30, 30, "Red")]
    [InlineData(250, 215, 50, "Yellow")]
    [InlineData(40, 130, 50, "Green")]
    [InlineData(165, 225, 140, "Light green")]
    [InlineData(35, 80, 190, "Blue")]
    [InlineData(130, 60, 180, "Purple")]
    [InlineData(250, 150, 190, "Pink")]
    [InlineData(130, 80, 45, "Brown")]
    [InlineData(250, 205, 165, "Peach")]
    [InlineData(160, 160, 160, "Grey")]
    public void Every_colour_gets_the_name_a_child_would_use(int r, int g, int b, string name)
    {
        var rgb = new byte[60 * 60 * 3];
        for (var i = 0; i < 3600; i++)
        {
            (rgb[i * 3], rgb[i * 3 + 1], rgb[i * 3 + 2]) = ((byte)r, (byte)g, (byte)b);
        }

        Assert.Equal([name], ColourGuide.From(PngWriter.WriteRgb(60, 60, rgb, 100), Names).Select(c => c.Name));
    }

    [Theory]
    [InlineData(10, 26, 1)]   // 25 used, rounded up to an even count
    [InlineData(20, 46, 1)]
    [InlineData(27, 60, 1)]   // too far from 72 pages to fill up
    [InlineData(28, 72, 11)]
    [InlineData(30, 72, 7)]
    [InlineData(40, 86, 1)]
    public void Books_near_72_pages_are_filled_up_to_the_cheaper_printing(int pictures, int pages, int own)
    {
        Assert.Equal(pages, ColourExample.InteriorPages(pictures));
        Assert.Equal(own, ColourExample.DrawYourOwnPages(pictures));
        Assert.Equal(pages >= 72, ColourExample.StandardColour(pages));
    }

    [Fact]
    public void The_book_limit_is_that_of_a_colour_book() => Assert.Equal(300m, new SpendLimits().BookLimitInr(BookType.ColourByExample));

    [Fact]
    public void The_printed_colour_names_are_checked_before_saving()
    {
        Assert.Null(new BookTexts().Problem());
        Assert.NotNull(new BookTexts { GuideColours = "Red, Blue" }.Problem());
        Assert.NotNull(new BookTexts { ExampleHeading = "Your turn" }.Problem());
    }

    private static async Task<Guid> IdeaAsync(TestServices services, int pictures)
    {
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();
        var book = await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
            new NewIdea(BookType.ColourByExample, "Characters with a film feeling", "Star Characters", "characters", "6-10", pictures, null, null, HeroPresence: HeroPresence.SomePages), "owner");
        await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(book.Id, null);
        return book.Id;
    }

    [Fact]
    public async Task One_picture_makes_the_example_and_the_drawing_on_every_page()
    {
        await using var services = new TestServices(database);
        var id = await IdeaAsync(services, 10);

        // Gate 1 shows a real pair although "sample at Gate 1" is off in Settings.
        using (var scope = services.Scope())
        {
            var first = (await TestBooks.LoadAsync(services, scope, id)).CurrentVersion!.Pages.Single(p => p.Number == 1);
            Assert.Equal("example.picture", first.Image!.PromptKey);
            Assert.Equal(first.Image.Width, first.Image.Height); // a square fills the width under the small picture
            Assert.True(File.Exists(Path.Combine(services.FilesRoot, BookFiles.Coloured(first.Image.FilePath))));
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(id, "owner", null);
            await services.Get<ColouringGenerator>(scope).GenerateAsync(id);
        }

        using (var scope = services.Scope())
        {
            var book = await TestBooks.LoadAsync(services, scope, id);
            var version = book.CurrentVersion!;
            Assert.Equal(BookStatus.DraftReady, book.Status);

            // One paid drawing a picture (the fake never needs a redraw), never two.
            Assert.Equal(10, await services.Db(scope).Assets.CountAsync(a => a.BookId == id && a.PromptKey == "example.picture"));
            Assert.All(version.Pages, p =>
            {
                Assert.Contains(p.Checks, c => c.Name == ColourTrace.OutlinesCheck && c.Passed);
                Assert.Contains(p.Checks, c => c.Name == ColourTrace.PatchesCheck && c.Passed);
            });

            var checks = await services.Get<PrintChecker>(scope).CheckAsync(version, type: book.Type);
            Assert.NotEmpty(checks);
            Assert.All(checks, c => Assert.True(c.Passed, $"{c.Name}: {c.Detail}"));
            var interior = PdfInspector.Read(await File.ReadAllBytesAsync(Path.Combine(services.FilesRoot, version.InteriorPdfPath!)));
            Assert.Equal(ColourExample.InteriorPages(10), interior.PageCount);
            Assert.True(interior.Images >= 20); // the small example and the drawing on each of the 10 pages
        }
    }

    [Fact]
    public async Task An_uploaded_colour_picture_is_traced_and_a_black_and_white_one_refused()
    {
        await using var services = new TestServices(database);
        var id = await IdeaAsync(services, 10);
        using (var scope = services.Scope())
        {
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(id, "owner", null);
            await services.Get<ColouringGenerator>(scope).GenerateAsync(id);
        }

        var lines = (await new FakeImageModel().GenerateAsync(new ImageRequest("k", "a hen", 800, 1000))).Png;
        using (var scope = services.Scope())
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => services.Get<DraftEditor>(scope).ReplaceDrawingAsync(id, 3, lines, "owner", 5));
        }

        var upload = Picture();
        using (var scope = services.Scope())
        {
            await services.Get<DraftEditor>(scope).ReplaceDrawingAsync(id, 3, upload, "owner", 5);
        }

        using (var scope = services.Scope())
        {
            var page = (await TestBooks.LoadAsync(services, scope, id)).CurrentVersion!.Pages.Single(p => p.Number == 3);
            Assert.Equal(upload, await File.ReadAllBytesAsync(Path.Combine(services.FilesRoot, BookFiles.Coloured(page.Image!.FilePath))));
            var traced = GreyBitmap.FromImageBytes(await File.ReadAllBytesAsync(Path.Combine(services.FilesRoot, page.Image.FilePath)));
            Assert.Equal(255, traced[traced.Width / 2, traced.Height / 2]);
            Assert.Contains(page.Checks, c => c.Name == ColourTrace.OutlinesCheck && c.Passed);
        }
    }

    [Fact]
    public async Task The_prompts_ask_for_new_characters_only()
    {
        await using var services = new TestServices(database);
        using var scope = services.Scope();
        var prompts = services.Get<PromptLibrary>(scope);
        await prompts.SeedAsync();

        Assert.Contains("Never copy or hint at a real person", (await prompts.GetAsync("example.page-plan")).Text, StringComparison.Ordinal);
        Assert.Contains("no known characters", (await prompts.GetAsync("example.picture")).Text, StringComparison.Ordinal);
        Assert.Contains("film stars or other real people", (await prompts.GetAsync("example.vision-check")).Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Its_paperback_and_download_get_their_own_prices()
    {
        var products = BookStudio.Infrastructure.Listings.ListingBuilder.Products(new BookDefaults(), BookType.ColourByExample, [], []).ToList();
        Assert.Equal([(Store.Kdp, 12.99m), (Store.Etsy, 4.99m), (Store.Gumroad, 5m)], products.Select(p => (p.Store, p.Price)));
    }
}
