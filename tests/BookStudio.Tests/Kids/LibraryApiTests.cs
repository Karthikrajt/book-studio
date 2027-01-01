using System.Diagnostics;
using System.Net;
using System.Text.Json;
using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Kids;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Kids;
using BookStudio.Tests.Shop;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Kids;

/// <summary>Books as the phone gets them, through the real addresses.</summary>
public sealed class LibraryApiTests(ShopSite site) : IClassFixture<ShopSite>
{
    private const string Api = "/api/mobile/v1/";

    private async Task<T> GetAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        T result = default!;
        await site.RunAsync(async sp => result = await work(sp));
        return result;
    }

    private Task<Release> PublishAsync(BookType type = BookType.PictureStory, Action<Book>? change = null) => GetAsync(async sp => await KidsBooks.PublishAsync(sp, await KidsBooks.BookAsync(sp, type, 2, title: "Bear " + Guid.NewGuid().ToString("N")[..6], change: change)));

    private static List<string?> Names(JsonElement answer) => [.. answer.GetProperty("books").EnumerateArray().Select(b => b.GetProperty("name").GetString())];

    [Fact]
    public async Task A_published_book_is_on_home_in_its_list_and_opens_with_its_pictures()
    {
        var phone = site.Browser(ownHeader: false);
        var release = await PublishAsync();
        await site.RunAsync(sp => sp.GetRequiredService<TitleService>().FeatureAsync(release.TitleId, true));
        var rows = (await phone.GetAsync(Api + "home", HttpStatusCode.OK)).GetProperty("rows").EnumerateArray().ToDictionary(r => r.GetProperty("key").GetString()!, Names);
        Assert.Contains(release.Name, rows["first"]);
        Assert.Contains(release.Name, rows["new"]);
        Assert.Contains(release.Name, Names(await phone.GetAsync(Api + "books?kind=story&age=4&language=English", HttpStatusCode.OK)));
        Assert.DoesNotContain(release.Name, Names(await phone.GetAsync(Api + "books?kind=colouring", HttpStatusCode.OK)));
        Assert.DoesNotContain(release.Name, Names(await phone.GetAsync(Api + "books?age=9", HttpStatusCode.OK)));
        Assert.Empty(Names(await phone.GetAsync(Api + "books?kind=nonsense", HttpStatusCode.OK)));

        var answer = await phone.GetAsync($"{Api}books/{release.TitleId}");
        var text = await answer.Content.ReadAsStringAsync();
        foreach (var inside in new[] { "secret", "books/", "owner", "@", "cost", "prompt", "path" }) Assert.DoesNotContain(inside, text, StringComparison.OrdinalIgnoreCase);
        var page = JsonDocument.Parse(text).RootElement.GetProperty("pages")[0];
        Assert.Equal("Bear looked under the mat 1.", page.GetProperty("text").GetString());
        var picture = await phone.GetAsync($"{Api}files/{page.GetProperty("picture").GetProperty("small").GetString()}");
        Assert.Equal(("image/webp", "public, max-age=31536000, immutable"), (picture.Content.Headers.ContentType!.MediaType, picture.Headers.CacheControl!.ToString().Replace("public, immutable, max-age=31536000", "public, max-age=31536000, immutable", StringComparison.Ordinal)));
        Assert.Equal("RIFF"u8.ToArray(), (await picture.Content.ReadAsByteArrayAsync())[..4]);

        using var again = new HttpRequestMessage(HttpMethod.Get, $"{Api}books/{release.TitleId}");
        again.Headers.IfNoneMatch.Add(answer.Headers.ETag!);
        Assert.Equal(HttpStatusCode.NotModified, (await phone.SendAsync(again)).StatusCode);
    }

    [Fact]
    public async Task What_isnt_published_cant_be_fetched_and_what_is_taken_out_goes_with_its_pictures()
    {
        var phone = site.Browser(ownHeader: false);
        var shelf = await GetAsync(async sp =>
        {
            var book = await KidsBooks.BookAsync(sp, title: "Draft " + Guid.NewGuid());
            await sp.GetRequiredService<IFileStore>().SaveAsync(BookFiles.FrontCover(book, 1), KidsBooks.Picture(7, 900, 1300)); // A cover no other book has.
            return await KidsBooks.PrepareAsync(sp, book);
        });
        var (id, cover) = (shelf.Title!.Id, shelf.Waiting!.Cover);
        async Task IsGoneAsync()
        {
            Assert.Equal("gone", (await phone.GetAsync($"{Api}books/{id}", HttpStatusCode.NotFound)).GetProperty("code").GetString());
            await phone.GetAsync($"{Api}files/{cover}", HttpStatusCode.NotFound);
            Assert.DoesNotContain(shelf.Title.Name, Names(await phone.GetAsync(Api + "books", HttpStatusCode.OK)));
        }

        await IsGoneAsync();
        await site.RunAsync(sp => sp.GetRequiredService<TitleService>().PublishAsync(shelf.Waiting.Id, true, "owner"));
        await phone.GetAsync($"{Api}books/{id}", HttpStatusCode.OK);
        Assert.Equal(HttpStatusCode.OK, (await phone.GetAsync($"{Api}files/{cover}")).StatusCode);
        await site.RunAsync(sp => sp.GetRequiredService<TitleService>().TakeOutAsync(id, "mistake", "owner"));
        await IsGoneAsync();

        foreach (var wrong in new[] { $"books/{Guid.NewGuid()}", "files/abc", "files/..%2F..%2Fcode.txt", "files/" + new string('a', 64) })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await phone.GetAsync(Api + wrong)).StatusCode);
        }
    }

    [Fact]
    public async Task The_same_book_in_another_language_is_named()
    {
        var english = await PublishAsync();
        var original = await GetAsync(async sp => (await sp.GetRequiredService<KidsDbContext>().Titles.FindAsync(english.TitleId))!.BookId);
        var tamil = await PublishAsync(change: b => (b.EditionOfId, b.Language) = (original, "Tamil"));
        var languages = (await site.Browser(ownHeader: false).GetAsync($"{Api}books/{english.TitleId}", HttpStatusCode.OK)).GetProperty("languages");
        Assert.Equal(("Tamil", tamil.TitleId), (languages[0].GetProperty("language").GetString(), languages[0].GetProperty("id").GetGuid()));
    }

    [Fact]
    public async Task A_library_of_500_books_answers_quickly_and_page_by_page()
    {
        await site.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<KidsDbContext>();
            for (var i = 0; i < 500; i++)
            {
                var title = new KidsTitle { BookId = Guid.NewGuid(), OriginalBookId = Guid.NewGuid(), Name = $"Many {i}", AgeFrom = 14, AgeTo = 15 };
                db.Titles.Add(title);
                db.Releases.Add(new Release { TitleId = title.Id, Number = 1, Name = title.Name, Language = "English", AgeFrom = 14, AgeTo = 15, State = ReleaseState.Published, PublishedAt = DateTimeOffset.UtcNow.AddDays(-1000) });
            }

            await db.SaveChangesAsync();
        });
        var phone = site.Browser(ownHeader: false);
        var first = await phone.GetAsync(Api + "books?age=14", HttpStatusCode.OK);
        var clock = Stopwatch.StartNew();
        await phone.GetAsync(Api + "home", HttpStatusCode.OK);
        var second = await phone.GetAsync(Api + "books?age=14&page=2", HttpStatusCode.OK);
        Assert.InRange(clock.ElapsedMilliseconds, 0, 1000); // Two answers; generous, because GitHub's computers are slow.
        Assert.Equal((24, true), (Names(first).Count, first.GetProperty("more").GetBoolean()));
        Assert.Empty(Names(first).Intersect(Names(second)));
        var last = await phone.GetAsync(Api + "books?age=14&page=21", HttpStatusCode.OK);
        Assert.Equal((20, false), (Names(last).Count, last.GetProperty("more").GetBoolean()));
    }
}
