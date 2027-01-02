using System.Text.Json;
using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Kids;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Imaging;
using BookStudio.Infrastructure.Kids;
using BookStudio.Infrastructure.Shop;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace BookStudio.Tests.Kids;

/// <summary>Books on their way from Book Studio into the kids' app.</summary>
public sealed class ReleaseTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();
    private TestServices services = null!;

    public async Task InitializeAsync()
    {
        await database.InitializeAsync();
        services = new TestServices(database);
        await RunAsync(sp => sp.GetRequiredService<KidsDbContext>().Database.MigrateAsync());
    }

    public async Task DisposeAsync()
    {
        await services.DisposeAsync();
        await database.DisposeAsync();
    }

    private async Task RunAsync(Func<IServiceProvider, Task> work)
    {
        using var scope = services.Scope();
        await work(scope.ServiceProvider);
    }

    private async Task<T> GetAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        using var scope = services.Scope();
        return await work(scope.ServiceProvider);
    }

    private static ReleaseContent Content(Release release) => JsonSerializer.Deserialize<ReleaseContent>(release.ContentJson, ShopJson.Options)!;

    private Task<KidsRuleException> RefusedAsync(Func<TitleService, Task> work) => Assert.ThrowsAsync<KidsRuleException>(() => RunAsync(sp => work(sp.GetRequiredService<TitleService>())));

    [Theory]
    [InlineData("4-8", 4, 8)]
    [InlineData("3+", 3, 12)]
    [InlineData("10-99", 10, 18)]
    [InlineData("Adults", null, null)]
    public void Ages_are_read_from_the_books_range(string range, int? from, int? to) => Assert.Equal(from is null ? null : (from.Value, to!.Value), ReleaseRules.Ages(range));

    [Fact]
    public void A_replaced_copy_stays_replaced_and_none_goes_back_to_review()
    {
        foreach (var from in Enum.GetValues<ReleaseState>())
        {
            Assert.False(ReleaseRules.CanMove(from, ReleaseState.InReview));
            Assert.False(ReleaseRules.CanMove(ReleaseState.Replaced, from));
        }

        Assert.True(ReleaseRules.CanMove(ReleaseState.InReview, ReleaseState.Published));
        Assert.True(ReleaseRules.CanMove(ReleaseState.Withdrawn, ReleaseState.Published));
        Assert.False(ReleaseRules.CanMove(ReleaseState.InReview, ReleaseState.Withdrawn));
    }

    [Fact]
    public async Task Only_a_finished_safe_childrens_book_can_be_picked()
    {
        var unfinished = await GetAsync(sp => KidsBooks.BookAsync(sp, gates: 2));
        var adults = await GetAsync(sp => KidsBooks.BookAsync(sp, change: b => b.AgeRange = "Adults"));
        var puzzles = await GetAsync(sp => KidsBooks.BookAsync(sp, BookType.Activity));
        var unsafePage = await GetAsync(sp => KidsBooks.BookAsync(sp, change: b => b.CurrentVersion!.Pages[1].Checks.Add(new PageCheck { Name = "Safe subject", Passed = false })));
        foreach (var book in new[] { unfinished, adults, puzzles, unsafePage, Guid.NewGuid() })
        {
            await RefusedAsync(t => t.AddAsync(book, "owner"));
        }

        Assert.Empty(await GetAsync(sp => sp.GetRequiredService<TitleService>().ShelfAsync()));
    }

    [Fact]
    public async Task A_story_gets_a_fixed_copy_with_small_pictures_and_goes_into_the_app_when_the_owner_says_so()
    {
        var book = await GetAsync(sp => KidsBooks.BookAsync(sp));
        var shelf = await GetAsync(sp => KidsBooks.PrepareAsync(sp, book));
        Assert.Equal((3, 6, "Bear looks for a button & finds a friend.", TitleKind.Story), (shelf.Title!.AgeFrom, shelf.Title.AgeTo, shelf.Title.Blurb, shelf.Title.Kind));
        Assert.Null(shelf.InApp);
        var release = shelf.Waiting!;
        var content = Content(release);
        Assert.Equal(["Bear looked under the mat 1.", "Bear looked under the mat 2.", "Bear looked under the mat 3."], content.Pages.Select(p => p.Text));
        Assert.Equal("Made with the help of AI.", content.Ai);
        Assert.Equal((1236, 1600), (content.Pages[0].Picture.Width, content.Pages[0].Picture.Height));
        Assert.DoesNotContain("secret", release.ContentJson, StringComparison.Ordinal);
        Assert.DoesNotContain("books/", release.ContentJson, StringComparison.Ordinal);
        await RunAsync(async sp =>
        {
            var files = sp.GetRequiredService<IFileStore>();
            var hashes = await sp.GetRequiredService<KidsDbContext>().ReleaseFiles.Where(f => f.ReleaseId == release.Id).ToListAsync();
            Assert.Equal(8, hashes.Count);
            Assert.Equal(content.Bytes, hashes.Sum(h => h.Bytes));
            Assert.All(hashes, h => Assert.True(files.Exists(ReleaseBuilder.PathOf(h.Hash))));
            Assert.Equal("RIFF"u8.ToArray(), (await files.ReadAsync(ReleaseBuilder.PathOf(content.Cover.Large)))[..4]);
        });

        Assert.Contains("KDP Select", (await RefusedAsync(t => t.PublishAsync(release.Id, notInKdpSelect: false, "owner"))).Message, StringComparison.Ordinal);
        await RunAsync(sp => sp.GetRequiredService<TitleService>().PublishAsync(release.Id, notInKdpSelect: true, "Karthik"));
        var inApp = (await GetAsync(sp => sp.GetRequiredService<TitleService>().FindAsync(book)))!;
        Assert.Equal((ReleaseState.Published, "Karthik"), (inApp.InApp!.State, inApp.InApp.PublishedBy));
        Assert.Equal("Karthik", inApp.Title!.NotInKdpSelectBy);
    }

    [Fact]
    public async Task The_same_book_prepared_again_makes_the_same_files_and_leaves_none_behind()
    {
        var book = await GetAsync(sp => KidsBooks.BookAsync(sp));
        var first = (await GetAsync(sp => KidsBooks.PrepareAsync(sp, book))).Waiting!;
        var second = (await GetAsync(sp => KidsBooks.PrepareAsync(sp, book))).Waiting!;
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal((first.ContentHash, 1), (second.ContentHash, second.Number));
        Assert.Equal(1, await GetAsync(sp => sp.GetRequiredService<KidsDbContext>().Releases.CountAsync())); // A copy nobody published isn't kept.

        // A redrawn page: the old picture's files go, the others stay.
        var gone = Content(second).Pages[0].Picture;
        await RunAsync(sp => sp.GetRequiredService<IFileStore>().SaveAsync($"books/{book:N}/pages/1.png", KidsBooks.Picture(40)));
        var third = (await GetAsync(sp => KidsBooks.PrepareAsync(sp, book))).Waiting!;
        await RunAsync(sp =>
        {
            var files = sp.GetRequiredService<IFileStore>();
            Assert.False(files.Exists(ReleaseBuilder.PathOf(gone.Large)));
            Assert.All(Content(third).Pages, p => Assert.True(files.Exists(ReleaseBuilder.PathOf(p.Picture.Small))));
            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task A_job_that_runs_twice_makes_one_copy_and_a_missing_picture_is_told_in_words()
    {
        var book = await GetAsync(sp => KidsBooks.BookAsync(sp));
        await RunAsync(async sp =>
        {
            var titles = sp.GetRequiredService<TitleService>();
            var title = await titles.AddAsync(book, "owner");
            Assert.Equal(title.Id, (await titles.AddAsync(book, "owner")).Id);
            await titles.PrepareAsync(title.Id, "Bear", "", 3, 5, "owner");
            var job = Assert.Single(services.Jobs.Queued, j => j.Type == typeof(KidsJobs));
            var asked = (DateTimeOffset)job.Args[1]!;
            await sp.GetRequiredService<KidsJobs>().Prepare(title.Id, asked, "owner", default);
            await sp.GetRequiredService<KidsJobs>().Prepare(title.Id, asked, "owner", default);
            Assert.Equal((1, "Bear"), (await titles.FindAsync(book)) is { } s ? (s.Releases.Count, s.Waiting!.Name) : default);

            sp.GetRequiredService<IFileStore>().Delete($"books/{book:N}/pages/2.png");
        });
        var shelf = await GetAsync(sp => KidsBooks.PrepareAsync(sp, book));
        Assert.Equal("The picture of page 2 is missing.", shelf.Title!.Problem);
        Assert.Null(shelf.Title.PreparingSince);
        Assert.Single(shelf.Releases); // The copy from before is still there.
    }

    [Fact]
    public async Task A_new_copy_takes_the_place_of_the_old_one_only_when_it_is_published()
    {
        var book = await GetAsync(sp => KidsBooks.BookAsync(sp));
        var one = await GetAsync(sp => KidsBooks.PublishAsync(sp, book));
        var waiting = await GetAsync(sp => KidsBooks.PrepareAsync(sp, book, "Bear's Found Button"));
        Assert.Equal((one.Id, 2), (waiting.InApp!.Id, waiting.Waiting!.Number));
        await RunAsync(sp => sp.GetRequiredService<TitleService>().PublishAsync(waiting.Waiting.Id, true, "owner"));
        var after = (await GetAsync(sp => sp.GetRequiredService<TitleService>().FindAsync(book)))!;
        Assert.Equal(("Bear's Found Button", ReleaseState.Replaced), (after.InApp!.Name, after.Releases.Single(r => r.Id == one.Id).State));
        await RefusedAsync(t => t.PublishAsync(one.Id, true, "owner"));
        await RunAsync(sp => sp.GetRequiredService<TitleService>().PublishAsync(after.InApp.Id, true, "owner")); // A second tap does nothing.
    }

    [Fact]
    public async Task The_database_refuses_to_change_or_delete_what_children_saw()
    {
        var book = await GetAsync(sp => KidsBooks.BookAsync(sp));
        var release = await GetAsync(sp => KidsBooks.PublishAsync(sp, book));
        foreach (var sql in new[]
        {
            "UPDATE kids.\"Releases\" SET \"Name\" = 'x'", "UPDATE kids.\"Releases\" SET \"ContentJson\" = '{{}}'", "UPDATE kids.\"Releases\" SET \"State\" = 'InReview'", "UPDATE kids.\"Releases\" SET \"PublishedAt\" = NULL",
            "DELETE FROM kids.\"Releases\"", "DELETE FROM kids.\"ReleaseFiles\"", "UPDATE kids.\"ReleaseFiles\" SET \"Bytes\" = 1",
        })
        {
            await Assert.ThrowsAsync<PostgresException>(() => RunAsync(sp => sp.GetRequiredService<KidsDbContext>().Database.ExecuteSqlRawAsync(sql)));
        }

        Assert.Equal("Bear's Lost Button", (await GetAsync(sp => sp.GetRequiredService<KidsDbContext>().Releases.SingleAsync(r => r.Id == release.Id))).Name);
    }

    [Fact]
    public async Task Taking_out_and_putting_back_keep_the_same_copy()
    {
        var book = await GetAsync(sp => KidsBooks.BookAsync(sp));
        var release = await GetAsync(sp => KidsBooks.PublishAsync(sp, book));
        Assert.True(await GetAsync(sp => sp.GetRequiredService<TitleService>().TakeOutAsync(release.TitleId, "Typing mistake", "owner")));
        Assert.False(await GetAsync(sp => sp.GetRequiredService<TitleService>().TakeOutAsync(release.TitleId, "Again", "owner")));
        var shelf = (await GetAsync(sp => sp.GetRequiredService<TitleService>().FindAsync(book)))!;
        Assert.Equal((release.Id, "Typing mistake"), (shelf.TakenOut!.Id, shelf.TakenOut.WithdrawnWhy));
        await RunAsync(sp => sp.GetRequiredService<TitleService>().PublishAsync(release.Id, true, "owner"));
        Assert.Equal(release.Id, (await GetAsync(sp => sp.GetRequiredService<TitleService>().FindAsync(book)))!.InApp!.Id);
    }

    [Fact]
    public async Task A_book_that_leaves_gate_3_leaves_the_app_and_the_owner_hears_of_it_once()
    {
        var book = await GetAsync(sp => KidsBooks.BookAsync(sp));
        var release = await GetAsync(sp => KidsBooks.PublishAsync(sp, book));
        await RunAsync(sp => sp.GetRequiredService<KidsJobs>().WatchBooks(default));
        Assert.Empty(await GetAsync(sp => sp.GetRequiredService<BookStudioDbContext>().Alerts.ToListAsync()));

        // Open for an update (spec 088), the app keeps its fixed copy.
        async Task ChangeAsync(Action<Book> change) => await RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<BookStudioDbContext>();
            change(await db.Books.SingleAsync(b => b.Id == book));
            await db.SaveChangesAsync();
        });
        await ChangeAsync(b => b.OpenForUpdate());
        await RunAsync(sp => sp.GetRequiredService<KidsJobs>().WatchBooks(default));
        Assert.Empty(await GetAsync(sp => sp.GetRequiredService<BookStudioDbContext>().Alerts.ToListAsync()));
        await ChangeAsync(b => b.TakeBackUpdate());

        await RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<BookStudioDbContext>();
            var found = await db.Books.Include(b => b.Approvals).SingleAsync(b => b.Id == book);
            foreach (var next in new[] { BookStatus.Queued, BookStatus.Publishing, BookStatus.InStoreReview, BookStatus.Rejected }) found.MoveTo(next);
            await db.SaveChangesAsync();
        });
        await RunAsync(sp => sp.GetRequiredService<KidsJobs>().WatchBooks(default));
        await RunAsync(sp => sp.GetRequiredService<KidsJobs>().WatchBooks(default));
        Assert.Contains("taken out of the kids' app", Assert.Single(await GetAsync(sp => sp.GetRequiredService<BookStudioDbContext>().Alerts.ToListAsync())).Message, StringComparison.Ordinal);
        await RefusedAsync(t => t.PublishAsync(release.Id, true, "owner"));
    }

    [Fact]
    public async Task Colouring_pages_keep_their_names_collections_their_story_titles_and_comics_their_bubbles()
    {
        var colouring = Content((await GetAsync(async sp => await KidsBooks.PrepareAsync(sp, await KidsBooks.BookAsync(sp, BookType.Colouring, 2)))).Waiting!);
        Assert.Equal([("Bear 1", "Bears like honey 1."), ("Bear 2", "Bears like honey 2.")], colouring.Pages.Select(p => (p.Heading!, p.Text)));

        var collection = Content((await GetAsync(async sp => await KidsBooks.PrepareAsync(sp, await KidsBooks.BookAsync(sp, BookType.StoryCollection, 4, change: b =>
        {
            var version = b.CurrentVersion!;
            version.StoryParts = [new StoryPart { Number = 1, Title = "The Mat" }, new StoryPart { Number = 2, Title = "The Hat" }];
            foreach (var page in version.Pages) page.StoryNumber = page.Number <= 2 ? 1 : 2;
        })))).Waiting!);
        Assert.Equal(["The Mat", null, "The Hat", null], collection.Pages.Select(p => p.Heading));

        var comic = Content((await GetAsync(async sp => await KidsBooks.PrepareAsync(sp, await KidsBooks.BookAsync(sp, BookType.Comic, 1)))).Waiting!);
        Assert.Contains("Part 3", Assert.Single(comic.Pages).Text, StringComparison.Ordinal);
        Assert.Equal(1600, comic.Pages[0].Picture.Height);
        var picture = await GetAsync(sp => sp.GetRequiredService<IFileStore>().ReadAsync(ReleaseBuilder.PathOf(comic.Pages[0].Picture.Large)));
        Assert.True(picture.Length > 5000);
    }
}
