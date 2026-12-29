using System.Net;
using System.Net.Http.Json;
using BookStudio.Core.Shop;
using BookStudio.Infrastructure.Shop;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Shop;

/// <summary>The New Year on the shop front: when it shows, who may change it, and that it never touches selling or the admin portal.</summary>
public sealed class ShopNewYearTests(ShopSite site) : IClassFixture<ShopSite>
{
    private const HttpStatusCode Ok = HttpStatusCode.OK, Bad = HttpStatusCode.BadRequest, Done = HttpStatusCode.NoContent;
    private const string Path = "/api/v1/admin/new-year";
    private static readonly DateTimeOffset Midnight = new(2026, 12, 31, 18, 30, 0, TimeSpan.Zero); // 1 January 2027, 0:00 in India

    [Fact]
    public void It_counts_to_midnight_in_india_and_ends_by_itself()
    {
        var n = new NewYearSettings();
        Assert.Equal(Midnight, n.TargetAt);
        Assert.Equal(NewYearPhase.Off, n.PhaseAt(n.StartsAt.AddSeconds(-1)));
        Assert.Equal(NewYearPhase.Countdown, n.PhaseAt(Midnight.AddSeconds(-1)));
        Assert.Equal(NewYearPhase.Celebration, n.PhaseAt(Midnight));
        Assert.Equal(NewYearPhase.Celebration, n.PhaseAt(Midnight.AddHours(72).AddSeconds(-1)));
        Assert.Equal(NewYearPhase.Off, n.PhaseAt(Midnight.AddHours(72)));
        Assert.Equal(NewYearPhase.Off, new NewYearSettings { Enabled = false }.PhaseAt(Midnight));
        Assert.Equal(NewYearPhase.Off, new NewYearSettings { PreviewOnly = true }.PhaseAt(Midnight));
        Assert.Equal(new DateTimeOffset(2027, 1, 1, 5, 0, 0, TimeSpan.Zero), new NewYearSettings { TimeZone = "America/New_York" }.TargetAt);
    }

    [Fact]
    public void Wrong_settings_are_refused_with_the_field_they_are_about()
    {
        static string? Wrong(Action<NewYearSettings> change)
        {
            var n = new NewYearSettings();
            change(n);
            return Assert.Throws<ShopRuleException>(n.Check).Field;
        }

        Assert.Equal("timeZone", Wrong(n => n.TimeZone = "Mars/Base"));
        Assert.Equal("start", Wrong(n => n.Start = n.Target));
        Assert.Equal("target", Wrong(n => n.Target = default));
        Assert.Equal("celebrationHours", Wrong(n => n.CelebrationHours = 0));
        Assert.Equal("heading", Wrong(n => n.Heading = " "));
        Assert.Equal("text", Wrong(n => n.Text = new string('x', 241)));
        var some = new NewYearSettings { Characters = ["boy", "a stranger", "grandpa", "boy"] };
        some.Check();
        Assert.Equal(["grandpa", "boy"], some.Characters);
    }

    [Fact]
    public async Task The_team_changes_it_and_visitors_see_it_only_when_it_is_for_them()
    {
        var admin = await site.StaffAsync(Permissions.SuperAdmin);
        async Task<HttpResponseMessage> SaveAsync(NewYearSettings n) => await admin.PutAsJsonAsync(Path, n, ShopJson.Options);
        async Task<System.Text.Json.JsonElement> SeenAsync() => (await site.Browser().GetAsync("/api/v1/shop", Ok)).GetProperty("newYear");

        // Around the real today, so that this test works in every year.
        var today = DateTime.UtcNow.Date;
        var now = new NewYearSettings { OnlyCountdown = false, Start = today.AddDays(-2), Target = today.AddDays(2), Heading = "Hello!" };
        Assert.Equal(Done, (await SaveAsync(now)).StatusCode);
        var seen = await SeenAsync();
        Assert.Equal("Hello!", seen.GetProperty("heading").GetString());
        Assert.Equal(now.TargetAt, seen.GetProperty("targetAt").GetDateTimeOffset());
        Assert.InRange(seen.GetProperty("now").GetDateTimeOffset(), DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(1));
        Assert.Equal("Hello!", (await admin.GetAsync(Path, Ok)).GetProperty("heading").GetString());

        now.PreviewOnly = true;
        Assert.Equal(Done, (await SaveAsync(now)).StatusCode);
        Assert.Equal(System.Text.Json.JsonValueKind.Null, (await SeenAsync()).ValueKind);

        now.CelebrationHours = 9999;
        var refused = await SaveAsync(now);
        Assert.Equal(Bad, refused.StatusCode);
        Assert.Contains("celebrationHours", await refused.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.Unauthorized, (await site.Browser().GetAsync(Path)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await site.StaffAsync("Inventory Manager")).PutAsJsonAsync(Path, now, ShopJson.Options)).StatusCode);
        await site.RunAsync(async sp => Assert.True(await sp.GetRequiredService<ShopDbContext>().Audit.AnyAsync(a => a.Action == "New Year page changed")));
    }

    [Fact]
    public async Task Only_the_shops_own_admin_can_show_the_preview_in_a_frame()
    {
        static string Frames(HttpResponseMessage r) => r.Headers.GetValues("Content-Security-Policy").Single().Split("frame-ancestors ")[1] + " " + r.Headers.GetValues("X-Frame-Options").Single();
        Assert.Equal("'none' DENY", Frames(await site.Browser().GetAsync("/")));
        Assert.Equal("'self' SAMEORIGIN", Frames(await site.Browser().GetAsync("/?new-year-preview")));
        Assert.Equal("'none' DENY", Frames(await site.Browser().GetAsync("/admin/?new-year-preview")));
    }

    [Fact]
    public async Task The_page_with_the_night_sky_is_sent_only_while_it_shows()
    {
        var admin = await site.StaffAsync(Permissions.SuperAdmin);
        var today = DateTime.UtcNow.Date;
        async Task<string> HomeAsync(NewYearSettings n, string path = "/")
        {
            Assert.Equal(Done, (await admin.PutAsJsonAsync(Path, n, ShopJson.Options)).StatusCode);
            return await (await site.Browser().GetAsync(path)).Content.ReadAsStringAsync();
        }

        NewYearSettings On(int target) => new() { OnlyCountdown = false, Start = today.AddDays(-9), Target = today.AddDays(target), CelebrationHours = 100 };
        Assert.Contains("a countdown", await HomeAsync(On(3)));
        Assert.Contains("a celebration", await HomeAsync(On(-2)));
        Assert.DoesNotContain("a celebration", await HomeAsync(On(-8)));
        Assert.DoesNotContain("a countdown", await HomeAsync(On(3), "/?new-year-preview"));
        var phones = On(3);
        phones.OnComputers = false;
        Assert.DoesNotContain("a countdown", await HomeAsync(phones));
    }

    [Fact]
    public void The_closed_shop_shows_the_countdown_and_from_midnight_the_wish()
    {
        var n = new NewYearSettings();
        Assert.True(n.OnlyCountdown); // Closed until the owner opens it.
        Assert.Equal(NewYearPhase.Countdown, n.ClosedPhaseAt(n.StartsAt.AddDays(-9)));
        Assert.Equal(NewYearPhase.Countdown, n.ClosedPhaseAt(Midnight.AddSeconds(-1)));
        Assert.Equal(NewYearPhase.Celebration, n.ClosedPhaseAt(Midnight));
        Assert.Equal(NewYearPhase.Celebration, n.ClosedPhaseAt(n.EndsAt.AddDays(30)));
    }

    [Fact]
    public async Task Until_the_owner_opens_the_shop_visitors_get_only_the_new_year_page_and_the_team_the_whole_shop()
    {
        var team = await site.StaffAsync(Permissions.SuperAdmin);
        var visitor = site.Browser();
        var customer = site.Browser();
        await customer.PostAsync("/api/v1/auth/register", new { name = "Buyer", email = ShopWorld.NewEmail(), password = "long enough" }, Ok);
        var today = DateTime.UtcNow.Date;
        async Task SaveAsync(NewYearSettings n) => Assert.Equal(Done, (await team.PutAsJsonAsync(Path, n, ShopJson.Options)).StatusCode);
        static async Task<string> TextAsync(HttpClient who, string path) => await (await who.GetAsync(path)).Content.ReadAsStringAsync();
        try
        {
            // Also when the owner left out phones: whoever comes sees the countdown.
            await SaveAsync(new NewYearSettings { Start = today.AddDays(-9), Target = today.AddDays(3), OnPhones = false });
            foreach (var who in new[] { visitor, customer })
            {
                Assert.Contains("only the countdown", await TextAsync(who, "/"));
                foreach (var page in new[] { "/index.html", "/open.html", "/index-celebration.html", "/product/anything", "/?new-year-preview" })
                {
                    var answer = await who.GetAsync(page);
                    Assert.Equal((page, HttpStatusCode.Redirect, "/"), (page, answer.StatusCode, answer.Headers.Location?.ToString()));
                }

                var shop = await who.GetAsync("/api/v1/shop", Ok);
                Assert.True(shop.GetProperty("onlyCountdown").GetBoolean());
                Assert.False(shop.GetProperty("onlyTeam").GetBoolean());
                foreach (var path in new[] { "/api/v1/products", "/api/v1/products/anything" }) Assert.Equal(HttpStatusCode.Forbidden, (await who.GetAsync(path)).StatusCode);
                foreach (var path in new[] { "/api/v1/checkout", "/api/v1/checkout/quote", "/api/v1/enquiries", "/api/v1/auth/register" }) Assert.Equal(HttpStatusCode.Forbidden, (await who.PostAsJsonAsync(path, new { items = Array.Empty<object>(), wantsNews = false, address = new { } })).StatusCode);
                Assert.Contains("Disallow: /\n", await TextAsync(who, "/robots.txt"));
            }

            // The admin portal's own pages and sign-in never close.
            Assert.NotEqual(HttpStatusCode.Forbidden, (await visitor.GetAsync("/admin/")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.GetAsync(Path)).StatusCode);

            Assert.Contains("shop", await TextAsync(team, "/"));
            Assert.DoesNotContain("only the countdown", await TextAsync(team, "/"));
            var seen = await team.GetAsync("/api/v1/shop", Ok);
            Assert.False(seen.GetProperty("onlyCountdown").GetBoolean());
            Assert.True(seen.GetProperty("onlyTeam").GetBoolean());
            await team.GetAsync("/api/v1/products", Ok);

            // Neither the New Year, nor its end, nor its other switches open the shop.
            foreach (var n in new[]
            {
                new NewYearSettings { Start = today.AddDays(-9), Target = today.AddDays(-1) },
                new NewYearSettings { Start = today.AddDays(-30), Target = today.AddDays(-20) },
                new NewYearSettings { Start = today.AddDays(-9), Target = today.AddDays(-1), Enabled = false },
                new NewYearSettings { Start = today.AddDays(-9), Target = today.AddDays(-1), PreviewOnly = true },
            })
            {
                await SaveAsync(n);
                Assert.Contains("only the wish", await TextAsync(visitor, "/"));
                Assert.Equal(HttpStatusCode.Forbidden, (await visitor.GetAsync("/api/v1/products")).StatusCode);
                Assert.Equal(System.Text.Json.JsonValueKind.Object, (await visitor.GetAsync("/api/v1/shop", Ok)).GetProperty("newYear").ValueKind);
            }

            // Only the owner does.
            await SaveAsync(new NewYearSettings { OnlyCountdown = false });
            Assert.DoesNotContain("only the", await TextAsync(visitor, "/"));
            await visitor.GetAsync("/api/v1/products", Ok);
            Assert.False((await visitor.GetAsync("/api/v1/shop", Ok)).GetProperty("onlyCountdown").GetBoolean());
        }
        finally
        {
            await SaveAsync(new NewYearSettings { OnlyCountdown = false });
        }
    }
}
