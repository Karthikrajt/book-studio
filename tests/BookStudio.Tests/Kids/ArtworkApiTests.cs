using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using BookStudio.Core.Common;
using BookStudio.Core.Kids;
using BookStudio.Infrastructure.Imaging;
using BookStudio.Infrastructure.Kids;
using BookStudio.Tests.Shop;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Kids;

/// <summary>Children's own pictures in an account: kept apart, never lost when two phones change one, and nothing but pictures.</summary>
public sealed class ArtworkApiTests(ShopSite site) : IClassFixture<ShopSite>
{
    private const string V1 = "/api/mobile/v1";
    private static readonly byte[] Thumb = PngWriter.WriteRgb(40, 54, new byte[40 * 54 * 3], 72);

    private static byte[] Zip(string text)
    {
        using var packed = new MemoryStream();
        using (var zip = new GZipStream(packed, CompressionLevel.Fastest)) zip.Write(Encoding.UTF8.GetBytes(text));
        return packed.ToArray();
    }

    private static byte[] Steps(int x) => Zip($$"""{"v":1,"width":1400,"height":1900,"steps":[{"k":"fill","x":{{x}},"y":4,"c":255}]}""");

    private static object Picture(int basedOn, int x = 1, bool finished = false, string name = "w:sun", byte[]? steps = null, byte[]? thumb = null, bool favourite = false) =>
        new { basedOn, name, finished, favourite, steps = steps ?? Steps(x), thumb = thumb ?? Thumb };

    private async Task<HttpClient> PhoneAsync(string subject)
    {
        var keys = await site.Browser(ownHeader: false).PostAsync($"{V1}/auth/google", new { idToken = site.Google.Statement(subject, $"{subject}@example.com", "n1"), nonce = "n1", adult = true, consentVersion = "2027-01", device = new { name = "Test phone", platform = "android" } }, HttpStatusCode.OK);
        var phone = site.Browser(ownHeader: false);
        phone.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", keys.GetProperty("accessToken").GetString());
        return phone;
    }

    private static async Task<JsonElement> SendAsync(HttpClient phone, HttpMethod method, string path, object? body, HttpStatusCode expected)
    {
        using var request = new HttpRequestMessage(method, V1 + path) { Content = body is null ? null : new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };
        using var answer = await phone.SendAsync(request);
        var text = await answer.Content.ReadAsStringAsync();
        Assert.True(answer.StatusCode == expected, $"{(int)answer.StatusCode}: {text}");
        return text.Length == 0 ? default : JsonSerializer.Deserialize<JsonElement>(text);
    }

    private static Task<JsonElement> SaveAsync(HttpClient phone, Guid id, object picture, HttpStatusCode expected = HttpStatusCode.OK) => SendAsync(phone, HttpMethod.Put, $"/artworks/{id}", picture, expected);

    private static async Task<List<JsonElement>> ListAsync(HttpClient phone) => [.. (await phone.GetAsync($"{V1}/artworks", HttpStatusCode.OK)).GetProperty("artworks").EnumerateArray()];

    [Fact]
    public async Task A_picture_goes_on_on_the_other_phone_and_nobody_elses_sees_it()
    {
        var (first, second, stranger) = (await PhoneAsync("artist"), await PhoneAsync("artist"), await PhoneAsync("curious"));
        var id = Guid.NewGuid();
        Assert.Equal(1, (await SaveAsync(first, id, Picture(0))).GetProperty("version").GetInt32());
        Assert.Equal(1, (await SaveAsync(first, id, Picture(0))).GetProperty("version").GetInt32()); // The answer got lost: sent once more.
        Assert.Equal("w:sun", Assert.Single(await ListAsync(second)).GetProperty("name").GetString());
        Assert.Equal(Steps(1), await second.GetByteArrayAsync($"{V1}/artworks/{id}/steps"));
        Assert.Equal(2, (await SaveAsync(second, id, Picture(1, x: 2, finished: true))).GetProperty("version").GetInt32());
        Assert.Equal(3, (await SaveAsync(second, id, Picture(2, x: 2, finished: true, favourite: true))).GetProperty("version").GetInt32()); // Only a heart.
        Assert.Equal(Steps(2), await first.GetByteArrayAsync($"{V1}/artworks/{id}/steps"));

        Assert.Empty(await ListAsync(stranger));
        foreach (var file in new[] { "steps", "thumb" }) await stranger.GetAsync($"{V1}/artworks/{id}/{file}", HttpStatusCode.NotFound);
        await SendAsync(stranger, HttpMethod.Delete, $"/artworks/{id}?basedOn=3", null, HttpStatusCode.NotFound);
        Assert.Equal(1, (await SaveAsync(stranger, id, Picture(3, x: 9))).GetProperty("version").GetInt32()); // The same number in another account is another picture.
        Assert.Equal(Steps(2), await first.GetByteArrayAsync($"{V1}/artworks/{id}/steps"));
        await site.Browser(ownHeader: false).GetAsync($"{V1}/artworks/{id}/steps", HttpStatusCode.Unauthorized);
        Assert.Equal(1, (await first.GetAsync($"{V1}/me", HttpStatusCode.OK)).GetProperty("pictures").GetInt32());
    }

    [Fact]
    public async Task A_picture_changed_on_two_phones_is_never_replaced()
    {
        var (first, second) = (await PhoneAsync("both"), await PhoneAsync("both"));
        var id = Guid.NewGuid();
        await SaveAsync(first, id, Picture(0));
        await SaveAsync(second, id, Picture(1, x: 2, finished: true));
        var no = await SaveAsync(first, id, Picture(1, x: 3), HttpStatusCode.Conflict);
        Assert.Equal("newer_version", no.GetProperty("code").GetString());
        Assert.Equal((2, true), (no.GetProperty("current").GetProperty("version").GetInt32(), no.GetProperty("current").GetProperty("finished").GetBoolean()));
        Assert.Equal(Steps(2), await first.GetByteArrayAsync($"{V1}/artworks/{id}/steps"));

        // Thrown away on a phone that hadn't heard of the change: it stays.
        await SendAsync(first, HttpMethod.Delete, $"/artworks/{id}?basedOn=1", null, HttpStatusCode.Conflict);
        Assert.Equal(3, (await SendAsync(first, HttpMethod.Delete, $"/artworks/{id}?basedOn=2", null, HttpStatusCode.OK)).GetProperty("version").GetInt32());
        Assert.NotEqual(JsonValueKind.Null, Assert.Single(await ListAsync(second)).GetProperty("deletedAt").ValueKind);

        // Changed on the other phone after that: it comes back.
        await SaveAsync(second, id, Picture(2, x: 5));
        Assert.Equal(JsonValueKind.Null, Assert.Single(await ListAsync(first)).GetProperty("deletedAt").ValueKind);
    }

    [Fact]
    public async Task Two_phones_that_save_at_the_same_moment_dont_both_win()
    {
        var (first, second) = (await PhoneAsync("race"), await PhoneAsync("race"));
        var id = Guid.NewGuid();
        await SaveAsync(first, id, Picture(0));
        HttpContent Body(int x) => new StringContent(JsonSerializer.Serialize(Picture(1, x)), Encoding.UTF8, "application/json");
        var answers = await Task.WhenAll(first.PutAsync($"{V1}/artworks/{id}", Body(7)), second.PutAsync($"{V1}/artworks/{id}", Body(8)));
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], answers.Select(a => a.StatusCode).Order());
    }

    [Fact]
    public async Task What_isnt_a_picture_is_refused()
    {
        var phone = await PhoneAsync("harmful");
        var id = Guid.NewGuid();
        var bomb = Zip("{\"width\":9,\"height\":9,\"steps\":[],\"x\":\"" + new string('a', ArtworkRules.MostOpen + 1) + "\"}");
        foreach (var steps in new[] { Encoding.UTF8.GetBytes("<script>alert(1)</script>"), Zip("<html>"), Zip("[]"), Zip("""{"width":1400,"height":1900,"steps":[1]}"""), Zip("""{"width":1400,"height":1900,"lines":"../../x","steps":[]}"""), Zip("""{"width":99999,"height":1900,"steps":[]}"""), bomb, [] })
        {
            await SaveAsync(phone, id, Picture(0, steps: steps), HttpStatusCode.BadRequest);
        }

        await SaveAsync(phone, id, Picture(0, thumb: Encoding.UTF8.GetBytes("<svg onload='x'/>")), HttpStatusCode.BadRequest);
        await SendAsync(phone, HttpMethod.Put, $"/artworks/{id}", new { basedOn = 0, page = 3, steps = Steps(1), thumb = Thumb }, HttpStatusCode.BadRequest);
        Assert.Empty(await ListAsync(phone));
    }

    [Fact]
    public async Task An_account_has_room_for_so_many_pictures_and_the_bin_makes_room()
    {
        var phone = await PhoneAsync("full");
        var one = Guid.NewGuid();
        await SaveAsync(phone, one, Picture(0));
        await site.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<KidsDbContext>();
            var user = await db.Artworks.Where(a => a.Id == one).Select(a => a.UserId).FirstAsync();
            db.Artworks.AddRange(Enumerable.Range(1, ArtworkRules.MostPictures - 1).Select(_ => new Artwork { UserId = user, Id = Guid.NewGuid(), Version = 1, ChangedAt = DateTimeOffset.UtcNow }));
            await db.SaveChangesAsync();
        });
        Assert.Equal("full", (await SaveAsync(phone, Guid.NewGuid(), Picture(0), HttpStatusCode.RequestEntityTooLarge)).GetProperty("code").GetString());
        await SaveAsync(phone, one, Picture(1, x: 2)); // One that is there can go on.
        await SendAsync(phone, HttpMethod.Delete, $"/artworks/{one}?basedOn=2", null, HttpStatusCode.OK);
        await SaveAsync(phone, Guid.NewGuid(), Picture(0));
    }

    [Fact]
    public async Task Old_versions_old_bins_and_a_deleted_accounts_files_go()
    {
        var phone = await PhoneAsync("leaving");
        var (id, thrown) = (Guid.NewGuid(), Guid.NewGuid());
        await SaveAsync(phone, id, Picture(0, x: 1, finished: true));
        for (var i = 1; i <= 7; i++) await SaveAsync(phone, id, Picture(i, x: i + 1));
        await SaveAsync(phone, thrown, Picture(0));
        await SendAsync(phone, HttpMethod.Delete, $"/artworks/{thrown}?basedOn=1", null, HttpStatusCode.OK);
        await site.RunAsync(async sp =>
        {
            var (db, files, works) = (sp.GetRequiredService<KidsDbContext>(), sp.GetRequiredService<IFileStore>(), sp.GetRequiredService<ArtworkService>());
            Assert.Equal([1, 4, 5, 6, 7, 8], await db.ArtworkVersions.Where(v => v.ArtworkId == id).Select(v => v.Number).Order().ToListAsync()); // The finished one stays.
            var user = await db.Artworks.Where(a => a.Id == id).Select(a => a.UserId).FirstAsync();
            var place = Path.GetDirectoryName(files.FullPath((await ArtworkService.FilesOfAsync(db, user, default))[0]))!;
            var account = Path.GetDirectoryName(place)!;
            Assert.Equal(14, Directory.GetFiles(account, "*", SearchOption.AllDirectories).Length);

            await db.Artworks.Where(a => a.Id == thrown).ExecuteUpdateAsync(a => a.SetProperty(x => x.DeletedAt, DateTimeOffset.UtcNow.AddDays(-31)));
            foreach (var file in Directory.GetFiles(account, "*", SearchOption.AllDirectories)) File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddDays(-2));
            await works.CleanAsync(default);
            Assert.False(await db.Artworks.AnyAsync(a => a.Id == thrown));
            Assert.Equal(12, Directory.GetFiles(account, "*", SearchOption.AllDirectories).Length);

            await sp.GetRequiredService<KidsSessions>().ForgetAsync(user, default);
            Assert.Empty(Directory.GetFiles(account, "*", SearchOption.AllDirectories));
            Assert.False(await db.ArtworkVersions.AnyAsync(v => v.UserId == user));
        });
    }

    [Fact]
    public async Task Badges_join_from_two_phones_and_made_up_ones_dont()
    {
        var (first, second) = (await PhoneAsync("badges"), await PhoneAsync("badges"));
        var (early, late) = (DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddDays(-1));
        await first.PostAsync($"{V1}/sync", new { badges = new[] { new { badge = "stories_1", at = late }, new { badge = "king", at = late } } }, HttpStatusCode.OK);
        var answer = await second.PostAsync($"{V1}/sync", new { badges = new[] { new { badge = "stories_1", at = early }, new { badge = "games_1", at = late } } }, HttpStatusCode.OK);
        var earned = answer.GetProperty("badges").EnumerateArray().ToDictionary(b => b.GetProperty("badge").GetString()!, b => b.GetProperty("at").GetDateTimeOffset());
        Assert.Equal(["games_1", "stories_1"], earned.Keys.Order());
        Assert.Equal(early, earned["stories_1"], TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public void Every_badge_has_its_own_key_and_counts_something()
    {
        Assert.Equal(BadgeRules.All.Count, BadgeRules.All.Select(b => b.Key).Distinct().Count());
        Assert.All(BadgeRules.All, b => Assert.True(b.At > 0 && b.Key == $"{b.Count}_{b.At}"));
    }
}
