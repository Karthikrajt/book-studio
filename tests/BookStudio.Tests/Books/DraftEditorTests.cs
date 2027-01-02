using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Layout;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Settings;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Books;

/// <summary>The owner's edits at Gate 2: one page with a new prompt, their own drawing, the cover, and the logo.</summary>
public sealed class DraftEditorTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    [Fact]
    public async Task A_page_prompt_redraws_only_that_page_in_a_new_version()
    {
        await using var services = new TestServices(database);
        var bookId = await DraftAsync(services);

        Guid oldImage, otherImage;
        using (var scope = services.Scope())
        {
            var book = await Load(services, scope, bookId);
            oldImage = book.CurrentVersion!.Pages.Single(p => p.Number == 2).ImageAssetId!.Value;
            otherImage = book.CurrentVersion.Pages.Single(p => p.Number == 3).ImageAssetId!.Value;
            await services.Get<DraftEditor>(scope).RedrawPageAsync(bookId, 2, "a duck on a pond", "make the duck bigger", now: true, "owner", 40);
        }

        using (var scope = services.Scope())
        {
            Assert.Equal(BookStatus.Generating, (await Load(services, scope, bookId)).Status);
            await services.Get<ColouringGenerator>(scope).RedoPagesAsync(bookId);
        }

        using (var scope = services.Scope())
        {
            var book = await Load(services, scope, bookId);
            Assert.Equal(BookStatus.DraftReady, book.Status);
            var versions = book.Versions.OrderBy(v => v.Number).ToList();
            var (before, after) = (versions[^2], versions[^1]);
            Assert.Equal("a duck on a pond", after.Pages.Single(p => p.Number == 2).Subject);
            Assert.NotEqual(oldImage, after.Pages.Single(p => p.Number == 2).ImageAssetId);
            Assert.Equal(otherImage, after.Pages.Single(p => p.Number == 3).ImageAssetId);

            // The old version still matches its drawing.
            Assert.NotEqual("a duck on a pond", before.Pages.Single(p => p.Number == 2).Subject);
            Assert.Equal(oldImage, before.Pages.Single(p => p.Number == 2).ImageAssetId);

            var newImage = after.Pages.Single(p => p.Number == 2).ImageAssetId;
            var asset = await services.Db(scope).Assets.SingleAsync(a => a.Id == newImage);
            Assert.Contains("a duck on a pond", asset.Prompt);
            Assert.Contains("make the duck bigger", asset.Prompt);

            var edits = await services.Db(scope).HumanEdits.Where(e => e.BookId == bookId).Select(e => e.Field).ToListAsync();
            Assert.Contains("Page 2 subject", edits);
            Assert.Contains("Page 2 prompt", edits);
        }
    }

    [Fact]
    public async Task A_page_prompt_is_refused_after_three_redos_and_for_unsafe_words()
    {
        await using var services = new TestServices(database);
        var bookId = await DraftAsync(services);
        using var scope = services.Scope();
        var db = services.Db(scope);
        var page = (await Load(services, scope, bookId)).CurrentVersion!.Pages.Single(p => p.Number == 4);
        page.RedoCount = Page.MaxRedos;
        await db.SaveChangesAsync();

        var editor = services.Get<DraftEditor>(scope);
        await Assert.ThrowsAsync<InvalidOperationException>(() => editor.RedrawPageAsync(bookId, 4, null, "make it nicer", now: false, "owner", 5));
        await Assert.ThrowsAsync<InvalidOperationException>(() => editor.RedrawPageAsync(bookId, 5, "a scary zombie with a gun", "", now: false, "owner", 5));
        await Assert.ThrowsAsync<InvalidOperationException>(() => editor.RedrawPageAsync(bookId, 5, null, "  ", now: false, "owner", 5));
    }

    [Fact]
    public async Task Own_drawing_replaces_one_page_in_a_new_version_and_relays_the_files()
    {
        await using var services = new TestServices(database);
        var bookId = await DraftAsync(services);
        var upload = (await new FakeImageModel().GenerateAsync(new ImageRequest("k", "a hen", 800, 1000))).Png;

        int oldNumber;
        using (var scope = services.Scope())
        {
            oldNumber = (await Load(services, scope, bookId)).CurrentVersion!.Number;
            await services.Get<DraftEditor>(scope).ReplaceDrawingAsync(bookId, 5, upload, "owner", 90);
        }

        using (var scope = services.Scope())
        {
            var book = await Load(services, scope, bookId);
            var version = book.CurrentVersion!;
            Assert.Equal(oldNumber + 1, version.Number);
            Assert.Equal(BookStatus.DraftReady, book.Status);
            var page = version.Pages.Single(p => p.Number == 5);
            var asset = await services.Db(scope).Assets.SingleAsync(a => a.Id == page.ImageAssetId);
            Assert.Equal("owner upload", asset.Model);
            Assert.NotEmpty(page.Checks);
            Assert.NotNull(version.InteriorPdfPath);
            Assert.True(File.Exists(Path.Combine(services.FilesRoot, version.InteriorPdfPath!)));
            Assert.Contains(await services.Db(scope).HumanEdits.Where(e => e.BookId == bookId).Select(e => e.Field).ToListAsync(), f => f == "Page 5 drawing");
        }

        using (var scope = services.Scope())
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                services.Get<DraftEditor>(scope).ReplaceDrawingAsync(bookId, 5, "not a picture"u8.ToArray(), "owner", 5));
        }
    }

    [Fact]
    public async Task Cover_changes_make_a_new_version_and_title_changes_are_logged()
    {
        await using var services = new TestServices(database);
        var bookId = await DraftAsync(services);
        using (var scope = services.Scope())
        {
            var editor = services.Get<DraftEditor>(scope);
            await editor.SaveCoverAsync(bookId, new CoverEdit("Happy Farm", "Big easy pictures", "Twelve friendly farm animals to colour.", 3, "#2F6B3A"), "owner", 60);
        }

        using (var scope = services.Scope())
        {
            var book = await Load(services, scope, bookId);
            Assert.Equal("Happy Farm", book.Title);
            var version = book.CurrentVersion!;
            Assert.Equal(3, version.CoverPageNumber);
            Assert.Equal("#2F6B3A", version.CoverColour);
            Assert.Equal("Twelve friendly farm animals to colour.", version.BackCoverText);
            Assert.Null(book.Versions.OrderBy(v => v.Number).First().CoverPageNumber);
            var fields = await services.Db(scope).HumanEdits.Where(e => e.BookId == bookId).Select(e => e.Field).ToListAsync();
            Assert.Contains("Title", fields);
            Assert.Contains("Cover colour", fields);

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                services.Get<DraftEditor>(scope).SaveCoverAsync(bookId, new CoverEdit("Happy Farm", null, null, 99, "#2F6B3A"), "owner", 5));
        }
    }

    [Fact]
    public async Task The_printables_own_words_are_saved_in_a_new_version_and_logged()
    {
        await using var services = new TestServices(database);
        var bookId = await DraftAsync(services);
        using var scope = services.Scope();
        var before = (await Load(services, scope, bookId)).CurrentVersion!;
        CoverEdit With(PrintableWords? words) => new("Happy Farm", null, null, 1, "#2F6B3A", Printable: words);

        await services.Get<DraftEditor>(scope).SaveCoverAsync(bookId, With(new PrintableWords { Award = " Junior Farmer ", Sources = "" }), "owner", 20);
        var book = await Load(services, scope, bookId);
        Assert.Equal(before.Number + 1, book.CurrentVersion!.Number);
        Assert.Equal(new PrintableWords { Award = "Junior Farmer" }, book.CurrentVersion.PrintableWords);
        Assert.Null(before.PrintableWordsJson);
        Assert.Contains(await services.Db(scope).HumanEdits.Where(e => e.BookId == bookId).ToListAsync(), e => e.Field == "Certificate title" && e.After == "Junior Farmer");

        // Saving the same words again, or none, keeps them and makes no version.
        await services.Get<DraftEditor>(scope).SaveCoverAsync(bookId, With(new PrintableWords { Award = "Junior Farmer" }), "owner", 20);
        await services.Get<DraftEditor>(scope).SaveCoverAsync(bookId, With(null), "owner", 20);
        Assert.Equal(before.Number + 1, (await Load(services, scope, bookId)).CurrentVersion!.Number);
        await Assert.ThrowsAsync<InvalidOperationException>(() => services.Get<DraftEditor>(scope).SaveCoverAsync(bookId, With(new PrintableWords { Cheer = new string('x', 301) }), "owner", 5));
    }

    [Fact]
    public async Task Draft_has_a_hero_page_names_facts_and_a_colour_cover()
    {
        await using var services = new TestServices(database);
        var bookId = await DraftAsync(services);
        using var scope = services.Scope();
        var version = (await Load(services, scope, bookId)).CurrentVersion!;

        Assert.False(string.IsNullOrWhiteSpace(version.Hero));
        Assert.All(version.Pages, p => Assert.False(string.IsNullOrWhiteSpace(p.Name)));
        Assert.All(version.Pages, p => Assert.False(string.IsNullOrWhiteSpace(p.Fact)));
        Assert.True(version.UsesCoverArt);

        var db = services.Db(scope);
        var art = await db.Assets.SingleAsync(a => a.Id == version.CoverArtAssetId);
        Assert.Equal(AssetKind.Cover, art.Kind);
        Assert.Equal("colouring.cover-art", art.PromptKey);
        Assert.Contains(version.Hero!, art.Prompt);

        // Every line-art prompt carries the hero, so the pages draw the same character.
        var pageAsset = await db.Assets.FirstAsync(a => a.BookId == bookId && a.Kind == AssetKind.LineArt);
        Assert.Contains(version.Hero!, pageAsset.Prompt);

        // The cover picture and its check were paid calls with cost rows.
        var purposes = await db.Costs.Where(c => c.BookId == bookId).Select(c => c.Purpose).ToListAsync();
        Assert.Contains("colour cover picture", purposes);
        Assert.Contains("cover picture check", purposes);
    }

    [Fact]
    public async Task Owner_can_change_page_words_and_switch_the_cover_back_to_a_page()
    {
        await using var services = new TestServices(database);
        var bookId = await DraftAsync(services);
        using (var scope = services.Scope())
        {
            var editor = services.Get<DraftEditor>(scope);
            await editor.SavePageWordsAsync(bookId, 3, "Sleepy Cow", "Cows can sleep standing up.", "owner", 20);
            await Assert.ThrowsAsync<InvalidOperationException>(() => editor.SavePageWordsAsync(bookId, 3, "Scary monster", null, "owner", 5));
        }

        using (var scope = services.Scope())
        {
            var book = await Load(services, scope, bookId);
            var versions = book.Versions.OrderBy(v => v.Number).ToList();
            var page = versions[^1].Pages.Single(p => p.Number == 3);
            Assert.Equal("Sleepy Cow", page.Name);
            Assert.Equal("Cows can sleep standing up.", page.Fact);
            Assert.NotEqual("Sleepy Cow", versions[^2].Pages.Single(p => p.Number == 3).Name);
            var fields = await services.Db(scope).HumanEdits.Where(e => e.BookId == bookId).Select(e => e.Field).ToListAsync();
            Assert.Contains("Page 3 name", fields);
            Assert.Contains("Page 3 fact", fields);

            await services.Get<DraftEditor>(scope).SaveCoverAsync(bookId, new CoverEdit(book.Title, book.Subtitle, null, 2, "#2F6B3A"), "owner", 10);
        }

        using (var scope = services.Scope())
        {
            var version = (await Load(services, scope, bookId)).CurrentVersion!;
            Assert.False(version.UsesCoverArt);
            Assert.Equal(2, DraftEditor.CoverNumber(version));
            var book = await Load(services, scope, bookId);
            await services.Get<DraftEditor>(scope).SaveCoverAsync(bookId, new CoverEdit(book.Title, book.Subtitle, null, BookVersion.CoverArtPage, "#2F6B3A"), "owner", 10);
        }

        using (var scope = services.Scope())
        {
            Assert.True((await Load(services, scope, bookId)).CurrentVersion!.UsesCoverArt);
        }
    }

    [Fact]
    public async Task Owner_can_ask_for_more_cover_pictures_and_pick_one()
    {
        await using var services = new TestServices(database);
        var bookId = await DraftAsync(services);
        Guid firstArt;
        using (var scope = services.Scope())
        {
            var version = (await Load(services, scope, bookId)).CurrentVersion!;
            firstArt = version.CoverArtAssetId!.Value;
            // The AI wrote the back-cover blurb with the page plan.
            Assert.StartsWith("Stand-in blurb", version.BackCoverText);

            var editor = services.Get<DraftEditor>(scope);
            await editor.RequestCoverOptionAsync(bookId, "the cow flying a kite", "owner", 15);
            Assert.Contains("DrawCoverOption", services.Jobs.Names);
            await Assert.ThrowsAsync<InvalidOperationException>(() => editor.RequestCoverOptionAsync(bookId, null, "owner", 5));
        }

        using (var scope = services.Scope())
        {
            await services.Get<ColouringGenerator>(scope).DrawCoverOptionAsync(bookId, "the cow flying a kite");
        }

        Guid newArt;
        using (var scope = services.Scope())
        {
            var db = services.Db(scope);
            var options = await db.Assets.Where(a => a.BookId == bookId && a.Kind == AssetKind.Cover).OrderBy(a => a.CreatedAt).ToListAsync();
            Assert.Equal(2, options.Count);
            Assert.True(options[1].CheckPassed);
            Assert.Contains("the cow flying a kite", options[1].Prompt);
            newArt = options[1].Id;

            // Offered, not used: the cover only changes when the owner picks it.
            var book = await Load(services, scope, bookId);
            Assert.Equal(firstArt, book.CurrentVersion!.CoverArtAssetId);
            Assert.Contains("ready", book.StatusNote);
            Assert.Contains("colour cover picture", await db.Costs.Where(c => c.BookId == bookId).Select(c => c.Purpose).ToListAsync());

            await services.Get<DraftEditor>(scope).SaveCoverAsync(bookId,
                new CoverEdit(book.Title, book.Subtitle, null, BookVersion.CoverArtPage, "#2F6B3A", newArt), "owner", 10);
        }

        using (var scope = services.Scope())
        {
            var book = await Load(services, scope, bookId);
            Assert.Equal(newArt, book.CurrentVersion!.CoverArtAssetId);
            Assert.True(book.CurrentVersion.UsesCoverArt);
            Assert.True(File.Exists(Path.Combine(services.FilesRoot, BookFiles.CoverPreview(bookId, book.CurrentVersion.Number))));

            // Two more are allowed (1 + 3 in all), then the editor says no.
            var db = services.Db(scope);
            for (var i = 0; i < 2; i++)
            {
                db.Assets.Add(new Asset { BookId = bookId, Kind = AssetKind.Cover, FilePath = $"x{i}.png" });
            }

            await db.SaveChangesAsync();
            book.StatusNote = null;
            await db.SaveChangesAsync();
            var problem = await Assert.ThrowsAsync<InvalidOperationException>(() => services.Get<DraftEditor>(scope).RequestCoverOptionAsync(bookId, null, "owner", 5));
            Assert.Contains("most allowed", problem.Message);
        }
    }

    [Fact]
    public async Task Pages_can_only_be_changed_at_gate_2()
    {
        await using var services = new TestServices(database);
        var bookId = await DraftAsync(services);
        using (var scope = services.Scope())
        {
            await services.Get<BookWorkflow>(scope).ApproveDraftAsync(bookId, "owner", null);
        }

        using (var scope = services.Scope())
        {
            var editor = services.Get<DraftEditor>(scope);
            await Assert.ThrowsAsync<InvalidOperationException>(() => editor.RedrawPageAsync(bookId, 1, null, "smaller", now: true, "owner", 5));
            await Assert.ThrowsAsync<InvalidOperationException>(() => editor.SaveCoverAsync(bookId, new CoverEdit("X", null, null, 1, "#2F6B3A"), "owner", 5));
            await Assert.ThrowsAsync<InvalidOperationException>(() => editor.SavePageWordsAsync(bookId, 1, "Cow", null, "owner", 5));
        }
    }

    [Fact]
    public async Task Logo_is_checked_saved_and_put_on_the_cover()
    {
        await using var services = new TestServices(database);
        using var scope = services.Scope();
        var branding = services.Get<Branding>(scope);

        Assert.NotNull(await branding.SaveLogoAsync("hello"u8.ToArray()));
        var tiny = new BookStudio.Infrastructure.Imaging.GreyBitmap(50, 50, 0).ToPng();
        Assert.Contains("too small", await branding.SaveLogoAsync(tiny));

        var logo = new BookStudio.Infrastructure.Imaging.GreyBitmap(600, 300, 0).ToPng();
        Assert.Null(await branding.SaveLogoAsync(logo));
        // A dark logo with no white edge keeps its size; it is stored as a PNG.
        Assert.Equal((600, 300), BookStudio.Infrastructure.Imaging.ColourPicture.Size((await branding.GetLogoAsync())!));

        var drawing = new BookStudio.Infrastructure.Imaging.GreyBitmap(400, 600).ToPng();
        var book = new LayoutBook("Cows", null, "Pen", "3-6", 2026, new BookStudio.Core.Publishing.AiDisclosure(), [drawing, drawing], "Back", "#1F5FA8", await branding.GetLogoAsync());
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(ColouringBookLayout.Cover(book), 0, 4));
        Assert.False(book.LogoCutOut);

        await branding.RemoveLogoAsync();
        Assert.Null(await branding.GetLogoAsync());
    }

    [Fact]
    public async Task The_brand_logo_is_put_in_place_once_and_the_owners_later_choice_stays()
    {
        await using var services = new TestServices(database);
        using var scope = services.Scope();
        var branding = services.Get<Branding>(scope);
        Assert.Null(await branding.SaveLogoAsync(new BookStudio.Infrastructure.Imaging.GreyBitmap(600, 300, 0).ToPng()));
        var before = (await branding.GetLogoPathAsync())!;

        Assert.True(await branding.UseBrandLogoAsync());
        var logo = (await branding.GetLogoAsync())!;
        Assert.True(BookStudio.Infrastructure.Imaging.LogoImage.HasClearCorners(logo)); // printed on its own, without a white card
        Assert.Equal(BookStudio.Infrastructure.Imaging.ColourPicture.Size(Branding.BrandLogo()), BookStudio.Infrastructure.Imaging.ColourPicture.Size(logo));
        Assert.True(File.Exists(Path.Combine(services.FilesRoot, before))); // the logo it replaced is kept

        await branding.RemoveLogoAsync();
        Assert.False(await branding.UseBrandLogoAsync());
        Assert.Null(await branding.GetLogoAsync());
    }

    [Fact]
    public async Task A_new_logo_lays_out_a_waiting_draft_again_but_not_an_approved_book()
    {
        await using var services = new TestServices(database);
        var bookId = await DraftAsync(services);
        async Task<List<string>> LayAgainAsync()
        {
            using var scope = services.Scope();
            var files = new DirectoryInfo(services.FilesRoot).GetFiles("*.pdf", SearchOption.AllDirectories);
            foreach (var file in files)
            {
                file.LastWriteTimeUtc = DateTime.UnixEpoch;
            }

            var before = files.Select(f => f.FullName).ToHashSet();
            await services.Get<BookStudio.Infrastructure.Jobs.BookJobs>(scope).RebuildDraftFiles(bookId, CancellationToken.None);
            return new DirectoryInfo(services.FilesRoot).GetFiles("*.pdf", SearchOption.AllDirectories)
                .Where(f => !before.Contains(f.FullName) || f.LastWriteTimeUtc != DateTime.UnixEpoch).Select(f => f.Name).ToList();
        }

        Assert.NotEmpty(await LayAgainAsync());

        using (var scope = services.Scope())
        {
            await services.Db(scope).Books.Where(b => b.Id == bookId).ExecuteUpdateAsync(s => s.SetProperty(b => b.Status, BookStatus.DraftApproved));
        }

        Assert.Empty(await LayAgainAsync());
    }

    [Fact]
    public async Task Owner_can_change_the_back_cover_checklist()
    {
        await using var services = new TestServices(database);
        var bookId = await DraftAsync(services);
        using (var scope = services.Scope())
        {
            var book = await Load(services, scope, bookId);
            var editor = services.Get<DraftEditor>(scope);
            Assert.NotNull(book.CurrentVersion!.HelpsKids);
            var edit = new CoverEdit(book.Title, book.Subtitle, null, DraftEditor.CoverNumber(book.CurrentVersion), "#2F6B3A", HelpsKids: "Learn farm animals\n\n Count to ten ");
            await editor.SaveCoverAsync(bookId, edit, "owner", 5);

            await Assert.ThrowsAsync<InvalidOperationException>(() => editor.SaveCoverAsync(bookId, edit with { HelpsKids = string.Join('\n', Enumerable.Repeat("x", 7)) }, "owner", 5));
        }

        using (var scope = services.Scope())
        {
            Assert.Equal("Learn farm animals\nCount to ten", (await Load(services, scope, bookId)).CurrentVersion!.HelpsKids);
        }
    }

    private static async Task<Guid> DraftAsync(TestServices services)
    {
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SeedAsync();
        }

        Guid bookId;
        using (var scope = services.Scope())
        {
            bookId = (await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
                new NewIdea(BookType.Colouring, "Farm animals for toddlers", "", "farm animals", "3-6", 10, "Farm Friends", null), "owner")).Id;
            await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(bookId, null);
        }

        using (var scope = services.Scope())
        {
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(bookId, "owner", null);
            await services.Get<ColouringGenerator>(scope).GenerateAsync(bookId);
        }

        services.Clock.Advance(TimeSpan.FromMinutes(1));
        return bookId;
    }

    private static Task<Book> Load(TestServices services, IServiceScope scope, Guid id) =>
        services.Db(scope).Books.Include(b => b.Versions).ThenInclude(v => v.Pages).AsSplitQuery().SingleAsync(b => b.Id == id);
}
