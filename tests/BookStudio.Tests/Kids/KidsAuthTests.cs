using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BookStudio.Core.Kids;
using BookStudio.Infrastructure.Kids;
using BookStudio.Infrastructure.Shop;
using BookStudio.Tests.Shop;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Kids;

/// <summary>A grown-up signs in on a phone, as the app does it.</summary>
public sealed class KidsAuthTests(ShopSite site) : IClassFixture<ShopSite>, IAsyncLifetime
{
    private const HttpStatusCode Ok = HttpStatusCode.OK, Out = HttpStatusCode.Unauthorized, Done = HttpStatusCode.NoContent, Bad = HttpStatusCode.BadRequest;
    private const string V1 = "/api/mobile/v1";

    public Task InitializeAsync() => SaveAsync(new KidsSettings());

    public Task DisposeAsync() => Task.CompletedTask;

    private Task SaveAsync(KidsSettings settings) => site.RunAsync(sp => sp.GetRequiredService<KidsSettingsStore>().SaveAsync(settings, "test"));

    private static object Request(string statement, string nonce = "n1", bool adult = true) =>
        new { idToken = statement, nonce, adult, consentVersion = "2027-01", device = new { name = "Test phone", platform = "android" } };

    private async Task<JsonElement> SignInAsync(string subject, string? email = null) =>
        await site.Browser(ownHeader: false).PostAsync($"{V1}/auth/google", Request(site.Google.Statement(subject, email ?? $"{subject}@example.com", "n1")), Ok);

    private HttpClient Phone(JsonElement keys)
    {
        var http = site.Browser(ownHeader: false);
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", keys.GetProperty("accessToken").GetString());
        return http;
    }

    private async Task<JsonElement> RenewAsync(JsonElement keys, HttpStatusCode expected = Ok) =>
        await site.Browser(ownHeader: false).PostAsync($"{V1}/auth/refresh", new { refreshToken = keys.GetProperty("refreshToken").GetString() }, expected);

    [Fact]
    public async Task Two_phones_sign_in_and_signing_out_everywhere_ends_both()
    {
        var first = await SignInAsync("two-phones");
        Assert.True(first.GetProperty("account").GetProperty("isNew").GetBoolean());
        var second = await SignInAsync("two-phones");
        Assert.False(second.GetProperty("account").GetProperty("isNew").GetBoolean());

        var me = await Phone(first).GetAsync($"{V1}/me", Ok);
        Assert.Equal("Goo Gle", me.GetProperty("name").GetString());
        Assert.Equal(2, me.GetProperty("phones").GetArrayLength());

        await Phone(first).PutAsync($"{V1}/me/preferences", new StringContent("{\"language\":\"ta\"}", System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal("ta", (await Phone(second).GetAsync($"{V1}/me", Ok)).GetProperty("preferences").GetProperty("language").GetString());

        await Phone(first).PostAsync($"{V1}/auth/logout?all=true", new { }, Done);
        Assert.Equal("signed_out", (await Phone(second).GetAsync($"{V1}/me", Out)).GetProperty("code").GetString());
        await RenewAsync(second, Out);
    }

    [Fact]
    public async Task Signing_out_on_one_phone_leaves_the_other_alone()
    {
        var (first, second) = (await SignInAsync("one-out"), await SignInAsync("one-out"));
        await Phone(first).PostAsync($"{V1}/auth/logout", new { }, Done);
        await Phone(first).GetAsync($"{V1}/me", Out);
        await Phone(second).GetAsync($"{V1}/me", Ok);
    }

    public static TheoryData<string> Spoilt => ["forged", "aud", "iss", "exp", "nonce"];

    [Theory]
    [MemberData(nameof(Spoilt))]
    public async Task A_statement_that_isnt_right_opens_nothing(string what)
    {
        var statement = site.Google.Statement($"bad-{what}", $"bad-{what}@example.com", "n1", spoil: c => c[what] = what == "exp" ? DateTimeOffset.UtcNow.AddHours(-1).ToUnixTimeSeconds() : "wrong");
        await site.Browser(ownHeader: false).PostAsync($"{V1}/auth/google", Request(statement), Out);
        await site.RunAsync(async sp => Assert.False(await sp.GetRequiredService<ShopDbContext>().Users.AnyAsync(u => u.Email == $"bad-{what}@example.com")));
    }

    [Fact]
    public async Task One_statement_opens_one_session()
    {
        var statement = site.Google.Statement("once", "once@example.com", "n1");
        var http = site.Browser(ownHeader: false);
        await http.PostAsync($"{V1}/auth/google", Request(statement), Ok);
        await http.PostAsync($"{V1}/auth/google", Request(statement), Out);
        // The same statement with its signature written in another way.
        await http.PostAsync($"{V1}/auth/google", Request(statement + "="), Out);
        await http.PostAsync($"{V1}/auth/google", Request("nonsense"), Out);
    }

    [Fact]
    public async Task A_used_renewal_key_that_comes_back_ends_the_session()
    {
        var first = await SignInAsync("stolen");
        var second = await RenewAsync(first);
        await Phone(second).GetAsync($"{V1}/me", Ok); // The new pair arrived and is in use.
        await RenewAsync(first, Out);
        await Phone(second).GetAsync($"{V1}/me", Out);
        await RenewAsync(second, Out);
    }

    [Fact]
    public async Task A_phone_whose_answer_got_lost_may_ask_again()
    {
        var first = await SignInAsync("lost");
        var lost = await RenewAsync(first);
        var again = await RenewAsync(first);
        await Phone(again).GetAsync($"{V1}/me", Ok);
        await RenewAsync(lost, Out);
        await RenewAsync(again);
    }

    [Fact]
    public async Task An_email_with_a_shop_password_is_never_joined_silently()
    {
        var email = ShopWorld.NewEmail();
        await site.Browser().PostAsync("/api/v1/auth/register", new { name = "Shop Person", email, password = "long enough" }, Ok);
        var answer = await site.Browser(ownHeader: false).PostAsync($"{V1}/auth/google", Request(site.Google.Statement("other", email, "n1")), Bad);
        Assert.Contains("link Google", answer.GetProperty("detail").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_blocked_account_is_out_at_once()
    {
        var keys = await SignInAsync("blocked");
        await site.RunAsync(sp => sp.GetRequiredService<ShopDbContext>().Users.Where(u => u.Email == "blocked@example.com").ExecuteUpdateAsync(s => s.SetProperty(u => u.Blocked, true)));
        await Phone(keys).GetAsync($"{V1}/me", Out);
        await RenewAsync(keys, Out);
        var again = await site.Browser(ownHeader: false).PostAsync($"{V1}/auth/google", Request(site.Google.Statement("blocked", "blocked@example.com", "n1")), HttpStatusCode.Forbidden);
        Assert.Equal("blocked", again.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Children_an_old_app_and_a_closed_door_are_told_why()
    {
        var http = site.Browser(ownHeader: false);
        var statement = site.Google.Statement("door", "door@example.com", "n1");
        Assert.Equal("adult", (await http.PostAsync($"{V1}/auth/google", Request(statement, adult: false), Bad)).GetProperty("field").GetString());

        await SaveAsync(new KidsSettings { MinAppVersion = "2.0.0" });
        http.DefaultRequestHeaders.Add("App-Version", "1.9.0");
        Assert.Equal("update_app", (await http.PostAsync($"{V1}/auth/google", Request(statement), HttpStatusCode.UpgradeRequired)).GetProperty("code").GetString());

        await SaveAsync(new KidsSettings { AccountRule = AccountRule.Off });
        Assert.Equal("accounts_off", (await http.PostAsync($"{V1}/auth/google", Request(statement), HttpStatusCode.Forbidden)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Other_doors_stay_shut()
    {
        // A shop customer's cookie opens nothing in the app, and the app's key nothing in the shop or the studio.
        var shopper = site.Browser();
        await site.GoogleAsync(shopper, "cookie", "cookie@example.com");
        await shopper.GetAsync($"{V1}/me", Out);
        var phone = Phone(await SignInAsync("cookie"));
        phone.DefaultRequestHeaders.Add("X-Requested-With", "shop");
        await phone.GetAsync("/api/v1/admin/dashboard", Out);
        Assert.NotEqual(Ok, (await phone.GetAsync("/studio/")).StatusCode);
    }

    [Fact]
    public async Task Only_fingerprints_of_keys_are_kept()
    {
        var keys = await SignInAsync("hashes");
        await site.RunAsync(async sp => Assert.DoesNotContain(keys.GetProperty("refreshToken").GetString(), await sp.GetRequiredService<KidsDbContext>().Sessions.Select(s => s.KeyHash).ToListAsync()));
    }

    private async Task<JsonElement> DeleteAsync(JsonElement keys, string subject, HttpStatusCode expected)
    {
        var request = new HttpRequestMessage(HttpMethod.Delete, $"{V1}/me") { Content = JsonContent.Create(new { idToken = site.Google.Statement(subject, $"{subject}@example.com", "n2"), nonce = "n2" }) };
        var answer = await Phone(keys).SendAsync(request);
        var text = await answer.Content.ReadAsStringAsync();
        Assert.True(answer.StatusCode == expected, text);
        return JsonSerializer.Deserialize<JsonElement>(text);
    }

    private async Task<(bool Shop, bool Kids)> KnownAsync(string subject)
    {
        var known = (false, false);
        await site.RunAsync(async sp =>
        {
            var id = await sp.GetRequiredService<ShopDbContext>().Users.Where(u => u.Email == $"{subject}@example.com").Select(u => u.Id).FirstOrDefaultAsync();
            known = (id is not null, await sp.GetRequiredService<KidsDbContext>().Accounts.AnyAsync(a => a.UserId == id));
        });
        return known;
    }

    [Fact]
    public async Task Deleting_forgets_everything_once_Google_confirms_who_asks()
    {
        var (keys, other) = (await SignInAsync("leaving"), await SignInAsync("staying"));
        await DeleteAsync(keys, "staying", Bad); // Someone else's Google account deletes nobody.
        Assert.Equal((true, true), await KnownAsync("leaving"));

        Assert.False((await DeleteAsync(keys, "leaving", Ok)).GetProperty("shopAccountStays").GetBoolean());
        Assert.Equal((false, false), await KnownAsync("leaving"));
        await Phone(keys).GetAsync($"{V1}/me", Out);
        await Phone(other).GetAsync($"{V1}/me", Ok);
    }

    [Fact]
    public async Task An_account_the_shop_needs_stays_there()
    {
        var keys = await SignInAsync("shopper");
        await site.RunAsync(async sp =>
        {
            var users = sp.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<ShopUser>>();
            Assert.True((await users.AddPasswordAsync((await users.FindByEmailAsync("shopper@example.com"))!, "long enough")).Succeeded);
        });
        Assert.True((await DeleteAsync(keys, "shopper", Ok)).GetProperty("shopAccountStays").GetBoolean());
        Assert.Equal((true, false), await KnownAsync("shopper"));
    }

    [Fact]
    public async Task Deleting_the_account_in_the_shop_clears_the_app_too()
    {
        await SignInAsync("both");
        var shopper = site.Browser();
        await site.GoogleAsync(shopper, "both", "both@example.com");
        string? id = null;
        await site.RunAsync(async sp => id = (await sp.GetRequiredService<ShopDbContext>().Users.FirstAsync(u => u.Email == "both@example.com")).Id);
        await shopper.PostAsync("/api/v1/account/delete", new { }, Done);
        await site.RunAsync(async sp => Assert.False(await sp.GetRequiredService<KidsDbContext>().Accounts.AnyAsync(a => a.UserId == id)));
    }

    [Fact]
    public void A_session_ends_after_60_quiet_days_and_after_a_year()
    {
        var start = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var session = new KidsSession { CreatedAt = start, LastUsedAt = start };
        Assert.True(session.IsOpenAt(start.AddDays(59)));
        Assert.False(session.IsOpenAt(start.AddDays(60)));
        session.LastUsedAt = start.AddDays(364);
        Assert.False(session.IsOpenAt(start.AddDays(365)));
    }
}
