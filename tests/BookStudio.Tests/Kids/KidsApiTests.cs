using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using BookStudio.Core.Kids;
using BookStudio.Infrastructure.Kids;
using BookStudio.Tests.Shop;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Kids;

/// <summary>The kids' app's API through its real addresses, as the phone uses it: no cookies, no shop header.</summary>
public sealed class KidsApiTests(ShopSite site) : IClassFixture<ShopSite>
{
    private const string Config = "/api/mobile/v1/config";

    private Task SaveAsync(KidsSettings settings) => site.RunAsync(sp => sp.GetRequiredService<KidsSettingsStore>().SaveAsync(settings, "test"));

    [Fact]
    public async Task The_phone_gets_its_settings_and_sees_a_change_at_the_next_start()
    {
        await site.RunAsync(sp => sp.GetRequiredService<KidsDbContext>().Settings.ExecuteDeleteAsync());
        var phone = site.Browser(ownHeader: false);
        var first = await phone.GetAsync(Config, HttpStatusCode.OK);
        Assert.Equal("optional", first.GetProperty("accountRule").GetString());
        Assert.Equal(PretendGoogle.ClientId, first.GetProperty("googleClientId").GetString());
        Assert.False(first.GetProperty("ads").GetProperty("on").GetBoolean());
        Assert.InRange(first.GetProperty("serverTime").GetDateTimeOffset(), DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(1));

        await SaveAsync(new KidsSettings { AccountRule = AccountRule.Off, MinAppVersion = "1.2.0", AdsOn = true, AdsIn = ["stories_list", "reader"] });
        var then = await phone.GetAsync(Config, HttpStatusCode.OK);
        Assert.Equal("off", then.GetProperty("accountRule").GetString());
        Assert.Equal(JsonValueKind.Null, then.GetProperty("googleClientId").ValueKind);
        Assert.Equal("1.2.0", then.GetProperty("minAppVersion").GetString());
        Assert.Equal("stories_list", Assert.Single(then.GetProperty("ads").GetProperty("places").EnumerateArray()).GetString()); // Never inside a story.

        // Nothing but what the app needs: no name of who changed it, no other setting.
        Assert.Equal(["accountRule", "ads", "badges", "features", "googleClientId", "minAppVersion", "phoneVoice", "serverTime"], then.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task An_unknown_address_is_a_short_json_answer_even_without_the_shops_header()
    {
        var phone = site.Browser(ownHeader: false);
        Assert.Equal("not_found", (await phone.GetAsync("/api/mobile/v1/nothing", HttpStatusCode.NotFound)).GetProperty("code").GetString());
        Assert.Equal("not_found", (await phone.PostAsync("/api/mobile/v1/nothing", new { }, HttpStatusCode.NotFound)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await phone.GetAsync("/api/mobile/v2/config")).StatusCode);

        // The shop still refuses a change without its own header.
        await phone.PostAsync("/api/v1/checkout", new { }, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Every_address_is_in_the_written_list_and_none_belongs_to_the_studio()
    {
        var page = await File.ReadAllTextAsync(Path.Combine(Root(), "docs", "kids-app", "E-API-SPECIFICATION.md"));
        var served = site.Addresses("/api/mobile/v1/").Where(a => !a.Path.Contains("**", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(served);
        Assert.All(served, a => Assert.Matches($@"\| {a.Method} \| [^|]*`{Regex.Escape(Regex.Replace(a.Path["/api/mobile/v1".Length..], ":[a-z]+}", "}"))}[`?]", page));
    }

    /// <summary>What answers without a key is written here by name, so a new address is closed until somebody thinks about it.</summary>
    [Fact]
    public async Task Everything_else_asks_for_the_key_of_an_account()
    {
        string[] open = ["/config", "/home", "/books", "/books/{id:guid}", "/files/{hash}", "/activities", "/activities/{id:guid}", "/counts", "/auth/google", "/auth/refresh"];
        var stranger = site.Browser(ownHeader: false);
        var closed = site.Addresses("/api/mobile/v1/").Where(a => !a.Path.Contains("**", StringComparison.Ordinal) && !open.Contains(a.Path["/api/mobile/v1".Length..])).ToList();
        Assert.NotEmpty(closed);
        foreach (var (method, path) in closed)
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), Regex.Replace(path, @"\{[^}]+\}", Guid.NewGuid().ToString()) + "?basedOn=1");
            if (method is "POST" or "PUT" or "DELETE") request.Content = JsonContent.Create(new { });
            request.Headers.Add("Authorization", "Bearer made-up");
            Assert.True(HttpStatusCode.Unauthorized == (await stranger.SendAsync(request)).StatusCode, $"{method} {path}");
        }
    }

    private static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "BookStudio.slnx"))) folder = folder.Parent!;
        return folder.FullName;
    }

    [Fact]
    public async Task Advertisers_read_who_may_sell_places_only_when_the_owner_gave_a_number()
    {
        var anyone = site.Browser(ownHeader: false);
        await SaveAsync(new KidsSettings { AdPublisher = "pub-12\nother.com, 1, DIRECT" });
        Assert.Equal(HttpStatusCode.NotFound, (await anyone.GetAsync("/app-ads.txt")).StatusCode);
        await SaveAsync(new KidsSettings { AdPublisher = "pub-1234567890123456" });
        var answer = await anyone.GetAsync("/app-ads.txt");
        Assert.Equal("text/plain", answer.Content.Headers.ContentType?.MediaType);
        Assert.Equal("google.com, pub-1234567890123456, DIRECT, f08c47fec0942fa0\n", await answer.Content.ReadAsStringAsync());
        await SaveAsync(new KidsSettings());
    }

    [Fact]
    public void Ads_stay_off_until_the_owner_turns_them_on()
    {
        Assert.Empty(new KidsSettings { AdsIn = ["stories_list"] }.AdPlacesNow);
        Assert.Empty(new KidsSettings { AdsOn = true }.AdPlacesNow);
    }
}

/// <summary>A phone that asks far too often waits, and is told so in its own words.</summary>
public sealed class KidsLimitTests
{
    [Fact]
    public async Task Too_many_requests_get_a_kind_no()
    {
        var site = new ShopSite { KidsReadsPerMinute = 3 };
        await site.InitializeAsync();
        try
        {
            var phone = site.Browser(ownHeader: false);
            // A new minute may start in between, so more are sent than one window holds.
            HttpResponseMessage last = null!;
            for (var i = 0; i < 8 && last?.StatusCode != HttpStatusCode.TooManyRequests; i++) last = await phone.GetAsync("/api/mobile/v1/config");
            Assert.Equal(HttpStatusCode.TooManyRequests, last.StatusCode);
            Assert.Equal("60", last.Headers.GetValues("Retry-After").Single());
            Assert.Contains("slow_down", await last.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }
        finally
        {
            await site.DisposeAsync();
        }
    }
}
