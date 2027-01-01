using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using BookStudio.Core.Books;
using BookStudio.Core.Kids;
using BookStudio.Infrastructure.Kids;
using BookStudio.Tests.Shop;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Kids;

/// <summary>Two phones of one grown-up, the sums of a day, and what the owner adds to a page.</summary>
public sealed class SyncApiTests(ShopSite site) : IClassFixture<ShopSite>
{
    private const string V1 = "/api/mobile/v1";

    private async Task<Release> PublishAsync(Func<IServiceProvider, Guid, Task>? between = null)
    {
        Release release = null!;
        await site.RunAsync(async sp =>
        {
            var book = await KidsBooks.BookAsync(sp, pages: 2, title: "Bear " + Guid.NewGuid().ToString("N")[..6]);
            if (between is not null)
            {
                await between(sp, (await sp.GetRequiredService<TitleService>().AddAsync(book, "owner")).Id);
            }

            release = await KidsBooks.PublishAsync(sp, book);
        });
        return release;
    }

    private async Task<HttpClient> PhoneAsync(string subject)
    {
        var keys = await site.Browser(ownHeader: false).PostAsync($"{V1}/auth/google", new { idToken = site.Google.Statement(subject, $"{subject}@example.com", "n1"), nonce = "n1", adult = true, consentVersion = "2027-01", device = new { name = "Test phone", platform = "android" } }, HttpStatusCode.OK);
        var phone = site.Browser(ownHeader: false);
        phone.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", keys.GetProperty("accessToken").GetString());
        return phone;
    }

    [Fact]
    public async Task What_was_read_on_one_phone_goes_on_on_the_other()
    {
        var book = (await PublishAsync()).TitleId;
        var (first, second, stranger) = (await PhoneAsync("reader"), await PhoneAsync("reader"), await PhoneAsync("stranger"));
        var at = DateTimeOffset.UtcNow.AddMinutes(-5);
        var lines = new { reading = new[] { new { book, page = 2, furthest = 2, finishedAt = (DateTimeOffset?)at, at }, new { book = Guid.NewGuid(), page = 1, furthest = 1, finishedAt = (DateTimeOffset?)null, at } }, favourites = new[] { new { book, on = true, at } } };
        var answer = await first.PostAsync($"{V1}/sync", lines, HttpStatusCode.OK);
        Assert.Equal(1, answer.GetProperty("refused").GetArrayLength());
        Assert.Equal(answer.ToString(), (await first.PostAsync($"{V1}/sync", lines, HttpStatusCode.OK)).ToString());

        var there = await second.PostAsync($"{V1}/sync", new { }, HttpStatusCode.OK);
        Assert.Equal(2, there.GetProperty("reading")[0].GetProperty("page").GetInt32());
        Assert.True(there.GetProperty("favourites")[0].GetProperty("on").GetBoolean());
        Assert.Equal(book, there.GetProperty("books")[0].GetProperty("id").GetGuid());

        var other = await stranger.PostAsync($"{V1}/sync", new { }, HttpStatusCode.OK);
        Assert.Equal(0, other.GetProperty("reading").GetArrayLength());
        await site.Browser(ownHeader: false).PostAsync($"{V1}/sync", lines, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_clock_that_runs_ahead_doesnt_win_for_ever()
    {
        var book = (await PublishAsync()).TitleId;
        var phone = await PhoneAsync("clock");
        object Heart(bool on, DateTimeOffset at) => new { favourites = new[] { new { book, on, at } } };
        await phone.PostAsync($"{V1}/sync", Heart(true, DateTimeOffset.UtcNow.AddYears(5)), HttpStatusCode.OK);
        await Task.Delay(5);
        var after = await phone.PostAsync($"{V1}/sync", Heart(false, DateTimeOffset.UtcNow), HttpStatusCode.OK);
        Assert.False(after.GetProperty("favourites")[0].GetProperty("on").GetBoolean());
    }

    [Fact]
    public async Task Sums_of_a_day_make_a_book_popular_and_say_nothing_about_who()
    {
        var book = (await PublishAsync()).TitleId;
        var phone = site.Browser(ownHeader: false);
        object Sums(int count) => new { counts = new object[] { new { measure = "opened", book, count }, new { measure = "made up", book, count }, new { measure = "opened", book = Guid.NewGuid(), count } } };
        async Task<bool> IsPopularAsync() => (await phone.GetAsync($"{V1}/home", HttpStatusCode.OK)).GetProperty("rows").EnumerateArray().Any(r => r.GetProperty("key").GetString() == "popular" && r.ToString().Contains(book.ToString(), StringComparison.Ordinal));

        await phone.PostAsync($"{V1}/counts", Sums(5000), HttpStatusCode.NoContent);
        await phone.PostAsync($"{V1}/counts", Sums(-3), HttpStatusCode.NoContent);
        Assert.False(await IsPopularAsync());
        await phone.PostAsync($"{V1}/counts", Sums(5), HttpStatusCode.NoContent);
        Assert.True(await IsPopularAsync());
        await site.RunAsync(async sp =>
        {
            var all = await sp.GetRequiredService<KidsDbContext>().DailyCounts.Where(c => c.TitleId == book).ToListAsync();
            Assert.Equal(("opened", 10L), (Assert.Single(all).Measure, all[0].Count));
            Assert.DoesNotContain(typeof(DailyCount).GetProperties(), p => p.Name.Contains("User", StringComparison.Ordinal) || p.Name.Contains("Phone", StringComparison.Ordinal));
        });
    }

    [Fact]
    public async Task What_the_owner_adds_to_a_page_comes_with_the_next_copy()
    {
        var release = await PublishAsync((sp, title) => sp.GetRequiredService<TitleService>().SaveExtrasAsync(title, 2, PageLayout.PictureOnly, PageMotion.Float,
            [new(.5, .25, .1, SpotKind.Speak, " Bear ", "Hello!", 1), new(.2, .2, .1, SpotKind.Go, "Door", "x", 1)]));
        var phone = site.Browser(ownHeader: false);
        var pages = (await phone.GetAsync($"{V1}/books/{release.TitleId}", HttpStatusCode.OK)).GetProperty("pages");
        Assert.Equal(JsonValueKind.Null, pages[0].GetProperty("spots").ValueKind);
        Assert.Equal(("pictureonly", "float"), (pages[1].GetProperty("layout").GetString(), pages[1].GetProperty("motion").GetString()));
        var spot = pages[1].GetProperty("spots")[0];
        Assert.Equal(("speak", "Bear", "Hello!", JsonValueKind.Null), (spot.GetProperty("kind").GetString(), spot.GetProperty("label").GetString(), spot.GetProperty("say").GetString(), spot.GetProperty("page").ValueKind));
        Assert.Equal(1, pages[1].GetProperty("spots")[1].GetProperty("page").GetInt32());

        await site.RunAsync(async sp =>
        {
            var titles = sp.GetRequiredService<TitleService>();
            await Assert.ThrowsAsync<KidsRuleException>(() => titles.SaveExtrasAsync(release.TitleId, 9, PageLayout.Normal, PageMotion.None, []));
            await Assert.ThrowsAsync<KidsRuleException>(() => titles.SaveExtrasAsync(release.TitleId, 1, PageLayout.Normal, PageMotion.None, [new(.5, .5, .1, SpotKind.Go, "Door", null, 7)]));
        });
    }

    [Fact]
    public async Task Books_are_found_by_a_part_of_their_name_and_signs_mean_themselves()
    {
        var release = await PublishAsync();
        var phone = site.Browser(ownHeader: false);
        async Task<int> FoundAsync(string words) => (await phone.GetAsync($"{V1}/books?q={Uri.EscapeDataString(words)}", HttpStatusCode.OK)).GetProperty("books").GetArrayLength();
        Assert.Equal(1, await FoundAsync(" " + release.Name.ToUpperInvariant()[2..]));
        Assert.Equal(0, await FoundAsync("%"));
        Assert.Equal(0, await FoundAsync("_\\"));
    }
}
