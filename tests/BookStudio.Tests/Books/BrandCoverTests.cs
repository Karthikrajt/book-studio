using BookStudio.Core.Books;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Imaging;
using BookStudio.Infrastructure.Layout;
using BookStudio.Infrastructure.Settings;
using BookStudio.Tests.Support;

namespace BookStudio.Tests.Books;

/// <summary>Covers in the style of the brand's samples: the picture fills the front, the brand's heroes are
/// in every book, and the back has the blurb, a "This Book Helps Kids" list and a follow box.</summary>
public sealed class BrandCoverTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    [Fact]
    public void A_full_picture_is_judged_across_the_whole_front()
    {
        Assert.Equal(118, CoverRules.FullPictureDpi(1024, 1536));
        Assert.Equal(3, CoverRules.FullPictureUpscaleFactor(1024, 1536));

        var sharp = CoverRules.Check(80, 1024, 1536, fullPicture: true).Single(c => c.Name == "Picture sharpness");
        Assert.True(sharp.Passed);
        Assert.Contains("118 DPI", sharp.Detail);

        Assert.False(CoverRules.Check(80, 512, 768, fullPicture: true).Single(c => c.Name == "Picture sharpness").Passed);
    }

    [Fact]
    public void The_cover_picture_is_cut_to_the_front_mostly_from_the_sky()
    {
        var rgb = new byte[100 * 150 * 3];
        for (var y = 0; y < 150; y++)
        {
            rgb[(y * 100) * 3] = (byte)y; // the row number in the red of the first pixel
        }

        var cut = ColourPicture.CropToAspect(PngWriter.WriteRgb(100, 150, rgb, 300), CoverRules.FullFrontWidth / CoverRules.FullFrontHeight, 0.75, 300);
        Assert.Equal((100, 130), ColourPicture.Size(cut));
        var first = StbImageSharp.ImageResult.FromMemory(cut, StbImageSharp.ColorComponents.RedGreenBlue);
        Assert.Equal(15, first.Data[0]); // 20 rows cut: 15 from the top, 5 from the bottom
    }

    [Fact]
    public void The_page_plan_can_say_what_the_book_helps_children_with()
    {
        var plan = ColouringGenerator.ParsePageList(
            """{"title":"T","helps":["Explore Onam traditions"," Learn family values ",""],"pages":[{"subject":"a"}]}""", 1);
        Assert.Equal(["Explore Onam traditions", "Learn family values"], plan.Helps);
    }

    [Fact]
    public void A_full_picture_cover_with_a_follow_box_lays_out()
    {
        var drawing = new GreyBitmap(400, 600).ToPng();
        var art = PngWriter.WriteRgb(64, 84, new byte[64 * 84 * 3], 300);
        var book = new LayoutBook("Kaanum Pongal", null, "Dhi-Ruv’s Adventure", "4+", 2026, new BookStudio.Core.Publishing.AiDisclosure(), [drawing, drawing, drawing], "Join Dishu and Ruva!", "#1F5FA8", null, 0, new BookTexts())
        {
            CoverArt = art,
            FullPicture = true,
            Series = "Pongal Special Collection",
            Author = "A. Author",
            FollowHandle = "@dhiruvsadventure",
            FollowQr = QrCode.Png("https://example.com/follow"),
            BackBullets = ["Explore traditions", "Learn family values"],
        };

        Assert.True(book.FullPictureFront);
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(ColouringBookLayout.Cover(book), 0, 4));
        Assert.NotEmpty(ColouringBookLayout.FullCoverImage(book, 20));
        Assert.False((book with { CoverArt = null }).FullPictureFront);
    }

    [Fact]
    public async Task The_brands_heroes_are_in_every_new_book()
    {
        await using var services = new TestServices(database);
        Guid bookId;
        using (var scope = services.Scope())
        {
            await services.Get<BookStudio.Infrastructure.Prompts.PromptLibrary>(scope).SeedAsync();
            bookId = (await services.Get<BookStudio.Infrastructure.Books.BookWorkflow>(scope).CreateIdeaAsync(
                new BookStudio.Infrastructure.Books.NewIdea(BookType.Colouring, "Kaanum Pongal outing", "", "Kaanum Pongal", "4-6", 10, "", null), "owner")).Id;
            await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(bookId, null);
        }

        using (var scope = services.Scope())
        {
            var version = services.Db(scope).BookVersions.Single(v => v.BookId == bookId);
            Assert.Equal(BookDefaults.DefaultHeroes, version.Hero);
            Assert.Contains("Dishu", version.Hero);
            Assert.Equal(4, version.HelpsKids!.Split('\n').Length);
        }
    }

    [Fact]
    public async Task Settings_saved_before_the_samples_get_the_tagline_and_new_heading_once()
    {
        await using var services = new TestServices(database);
        using var scope = services.Scope();
        var settings = services.Get<AppSettings>(scope);
        await settings.SetAsync(BookDefaultsStore.Key, """{"penName":"Dhi-Ruv’s Adventure","texts":{"brandTagline":"","backHeading":"What's inside"}}""");
        await settings.SaveAsync();
        var store = services.Get<BookDefaultsStore>(scope);

        var upgraded = await store.GetAsync();
        Assert.Equal(BookTexts.DefaultTagline, upgraded.Texts.BrandTagline);
        Assert.Equal("This Book Helps Kids:", upgraded.Texts.BackHeading);

        // Once saved again, an empty tagline is the owner's choice and stays empty.
        upgraded.Texts.BrandTagline = "";
        Assert.Null(await store.SaveAsync(upgraded));
        Assert.Equal("", (await store.GetAsync()).Texts.BrandTagline);

        upgraded.FollowLink = "http://not-secure.example";
        Assert.NotNull(await store.SaveAsync(upgraded));
        upgraded.FollowLink = "https://example.com/dhiruv";
        Assert.Null(await store.SaveAsync(upgraded));
    }

    [Fact]
    public void A_tamil_title_is_printed_with_the_embedded_tamil_font()
    {
        var drawing = new GreyBitmap(400, 600).ToPng();
        var book = new LayoutBook("பொங்கல் வண்ணம்", "Pongal colours", "Dhi-Ruv’s Adventure", "4+", 2026, new BookStudio.Core.Publishing.AiDisclosure(), [drawing, drawing, drawing], "தீபாவளி", "#1F5FA8", null, 0, new BookTexts());

        var cover = ColouringBookLayout.Cover(book);
        var interior = ColouringBookLayout.Interior(book);

        Assert.Contains("NotoSansTamil", System.Text.Encoding.Latin1.GetString(cover));
        Assert.Contains("NotoSansTamil", System.Text.Encoding.Latin1.GetString(interior));
    }
}
