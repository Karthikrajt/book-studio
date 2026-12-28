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
        var now = new NewYearSettings { Start = today.AddDays(-2), Target = today.AddDays(2), Heading = "Hello!" };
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

        NewYearSettings On(int target) => new() { Start = today.AddDays(-9), Target = today.AddDays(target), CelebrationHours = 100 };
        Assert.Contains("a countdown", await HomeAsync(On(3)));
        Assert.Contains("a celebration", await HomeAsync(On(-2)));
        Assert.DoesNotContain("a celebration", await HomeAsync(On(-8)));
        Assert.DoesNotContain("a countdown", await HomeAsync(On(3), "/?new-year-preview"));
        var phones = On(3);
        phones.OnComputers = false;
        Assert.DoesNotContain("a countdown", await HomeAsync(phones));
    }
}
