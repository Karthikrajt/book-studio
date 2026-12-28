using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using BookStudio.Core.Shop;
using BookStudio.Infrastructure.Shop;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Shop;

/// <summary>The shop through its real addresses, as a browser uses them.</summary>
public sealed class ShopApiTests(ShopSite site) : IClassFixture<ShopSite>
{
    private const HttpStatusCode Ok = HttpStatusCode.OK, Bad = HttpStatusCode.BadRequest, Done = HttpStatusCode.NoContent;

    [Fact]
    public async Task From_product_to_paid_order_with_invoice_through_the_api()
    {
        var admin = await site.StaffAsync(Permissions.SuperAdmin);
        var (_, variant, slug) = await ProductAsync(admin);

        var guest = site.Browser();
        var seen = await guest.GetAsync($"/api/v1/products/{slug}", Ok);
        Assert.DoesNotContain("cost", seen.GetRawText(), StringComparison.OrdinalIgnoreCase);
        var email = ShopWorld.NewEmail();
        var request = new { items = new[] { new { variantId = variant, quantity = 2 } }, email, address = ShopWorld.Home(), requestKey = Guid.NewGuid().ToString("N"), total = 1 };
        var placed = await guest.PostAsync("/api/v1/checkout", request, Ok);
        var (number, token) = (placed.GetProperty("number").GetString()!, placed.GetProperty("token").GetString()!);
        var pay = placed.GetProperty("pay");
        Assert.Equal(29000, pay.GetProperty("amountInPaise").GetInt32()); // 2 × 120 + 50, whatever the browser said.

        await site.Browser().GetAsync($"/api/v1/orders/{number}", Bad);
        await site.Browser().GetAsync($"/api/v1/orders/{number}?t=wrong", Bad);
        var orderId = pay.GetProperty("providerOrderId").GetString()!;
        var payment = site.Gateway.Pay(orderId, 290);
        await guest.PostAsync($"/api/v1/orders/{number}/verify?t={Uri.EscapeDataString(token)}", new { razorpayOrderId = orderId, razorpayPaymentId = payment, razorpaySignature = ShopWorld.Sign($"{orderId}|{payment}", ShopWorld.KeySecret) }, Done);
        var order = await guest.GetAsync($"/api/v1/orders/{number}?t={Uri.EscapeDataString(token)}", Ok);
        Assert.Equal("Confirmed", order.GetProperty("status").GetString());
        Assert.Equal("application/pdf", (await guest.GetAsync($"/api/v1/orders/{number}/invoice?t={Uri.EscapeDataString(token)}")).Content.Headers.ContentType!.MediaType);

        // The team sees it, the log has it, the dashboard counts it.
        var rows = await admin.GetAsync($"/api/v1/admin/orders?q={number}", Ok);
        var id = rows.GetProperty("items")[0].GetProperty("id").GetString();
        await admin.PostAsync($"/api/v1/admin/orders/{id}/move", new { to = "Processing" }, Done);
        Assert.Contains("Processing", (await admin.GetAsync($"/api/v1/admin/orders/{id}", Ok)).GetProperty("status").GetString());
        Assert.True((await admin.GetAsync("/api/v1/admin/dashboard", Ok)).GetProperty("numbers").GetProperty("sales").GetDecimal() >= 290);
        foreach (var kind in ShopReports.Kinds.Keys) await admin.GetAsync($"/api/v1/admin/reports/{kind}", Ok);
        Assert.StartsWith("text/csv", (await admin.GetAsync("/api/v1/admin/reports/tax/csv")).Content.Headers.ContentType!.ToString());
    }

    [Fact]
    public async Task Two_settings_pages_saved_at_once_keep_both_changes()
    {
        var admin = await site.StaffAsync(Permissions.SuperAdmin);
        async Task<StoreSettings> NowAsync() => (await admin.GetAsync("/api/v1/admin/settings", Ok)).GetProperty("store").Deserialize<StoreSettings>(ShopJson.Options)!;
        async Task PutAsync(string path, object body) => Assert.Equal(Done, (await admin.PutAsJsonAsync("/api/v1/admin/" + path, body, ShopJson.Options)).StatusCode);
        Task TextsAsync(StoreSettings now, List<string> hidden) => PutAsync("settings/content", new { now.Policies, now.Questions, now.HomeSections, HiddenSections = hidden });

        var before = await NowAsync();
        for (var i = 1; i <= 8; i++)
        {
            var form = await NowAsync();
            form.ReturnDays = 20 + i;
            await Task.WhenAll(PutAsync("settings", form), TextsAsync(before, [$"part-{i}"]));
            var after = await NowAsync();
            Assert.Equal(20 + i, after.ReturnDays);
            Assert.Equal([$"part-{i}"], after.HiddenSections);
        }

        await PutAsync("settings", before);
        await TextsAsync(before, before.HiddenSections);
    }

    [Fact]
    public async Task Every_admin_list_answers_and_none_shows_a_secret()
    {
        var admin = await site.StaffAsync(Permissions.SuperAdmin);
        foreach (var path in new[] { "me", "dashboard", "notices", "reports", "audit?q=a", "orders?status=Confirmed&q=a", "returns", "invoices?q=D", "payments?q=a&status=Failed", "refunds", "shipments?q=a", "shipments/ways", "customers?q=a", "enquiries?q=a", "reviews", "staff", "settings", "emails?q=a", "emails/templates", "integrations", "integrations/webhooks", "integrations/health", "books?q=a", "products?q=a", "products/variants?q=a", "categories", "taxes", "stock?q=a", "stock?only=low", "stock?only=out", "stock/moves?q=a", "warehouses", "towns/names?state=33", "towns/states", "towns?state=33&q=a", "suppliers", "purchases?q=a", "coupons?automatic=true", "coupons?automatic=false" })
        {
            var text = (await admin.GetAsync("/api/v1/admin/" + path, Ok)).GetRawText();
            Assert.DoesNotContain(ShopWorld.KeySecret, text);
            Assert.DoesNotContain(ShopWorld.WebhookSecret, text);
        }

        await admin.GetAsync("/api/v1/openapi.json", Ok);
        await site.Browser().GetAsync("/api/v1/openapi.json", HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("orders")]
    [InlineData("staff")]
    [InlineData("integrations")]
    [InlineData("me")]
    public async Task Guests_and_customers_cannot_open_the_admin_side(string path)
    {
        await site.Browser().GetAsync("/api/v1/admin/" + path, HttpStatusCode.Unauthorized);
        var customer = site.Browser();
        await customer.PostAsync("/api/v1/auth/register", new { name = "Asha", email = ShopWorld.NewEmail(), password = "long enough" }, Ok);
        await customer.GetAsync("/api/v1/admin/" + path, HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("Inventory Manager", "stock", "orders")]
    [InlineData("Order Manager", "orders", "settings-put")]
    [InlineData("Content Manager", "emails", "payments")]
    [InlineData("Customer Support", "customers", "stock")]
    [InlineData("Admin", "orders", "staff")]
    [InlineData("Admin", "audit", "integrations")]
    public async Task A_role_opens_only_its_own_parts(string role, string may, string mayNot)
    {
        var http = await site.StaffAsync(role);
        await http.GetAsync("/api/v1/admin/" + may, Ok);
        var answer = mayNot == "settings-put" ? await http.PutAsJsonAsync("/api/v1/admin/settings", new { }) : await http.GetAsync("/api/v1/admin/" + mayNot);
        Assert.Equal(HttpStatusCode.Forbidden, answer.StatusCode);
    }

    [Theory]
    [InlineData("98765 43210", "919876543210")]
    [InlineData("+91 98765-43210", "919876543210")]
    [InlineData("09876543210", "919876543210")]
    [InlineData("+971 50 123 4567", "971501234567")]
    [InlineData("", "")]
    [InlineData("12345", null)]
    [InlineData("1234567890", null)]
    [InlineData("no number", null)]
    public async Task The_shop_shows_the_WhatsApp_number_the_owner_typed(string typed, string? shown)
    {
        var admin = await site.StaffAsync(Permissions.SuperAdmin);
        var form = ShopWorld.OpenStore();
        (form.Open, form.WhatsApp) = (false, typed); // Closed: opening asks for a product and connections, which is not the point here.
        try
        {
            Assert.Equal(shown is null ? Bad : Done, (await admin.PutAsJsonAsync("/api/v1/admin/settings", form, ShopJson.Options)).StatusCode);
            if (shown is not null) Assert.Equal(shown, (await site.Browser().GetAsync("/api/v1/shop", Ok)).GetProperty("whatsApp").GetString());
        }
        finally
        {
            await site.RunAsync(sp => sp.GetRequiredService<ShopSettingsStore>().SaveAsync(ShopWorld.OpenStore()));
        }
    }

    [Fact]
    public async Task The_owner_keeps_the_towns_and_their_areas()
    {
        var admin = await site.StaffAsync(Permissions.SuperAdmin);
        async Task<List<JsonElement>> NamesAsync() => [.. (await admin.GetAsync("/api/v1/admin/towns/names?state=33", Ok)).EnumerateArray()];
        Assert.Contains(await NamesAsync(), t => t.GetProperty("name").GetString() == "Chennai");
        Assert.Equal(36, (await admin.GetAsync("/api/v1/admin/towns/states", Ok)).GetArrayLength());

        async Task<HttpStatusCode> AddAsync(string state, string name, string pin = "600017") => (await admin.PostAsJsonAsync("/api/v1/admin/towns", new { StateCode = state, Name = name, Areas = new[] { new { Name = "Market", Pin = pin } } })).StatusCode;
        Assert.Equal(Bad, await AddAsync("99", "Nowhere"));
        Assert.Equal(Bad, await AddAsync("33", "chennai")); // Already there, only written differently.
        Assert.Equal(Bad, await AddAsync("33", "Testpatti", "60001"));
        Assert.Equal(Ok, await AddAsync("33", "Testpatti"));
        Assert.Equal("600017", (await NamesAsync()).Single(t => t.GetProperty("name").GetString() == "Testpatti").GetProperty("areas")[0].GetProperty("pin").GetString());

        var id = (await admin.GetAsync("/api/v1/admin/towns?state=33&q=testpatti", Ok)).GetProperty("items")[0].GetProperty("id").GetGuid();
        Assert.Equal(Done, (await admin.DeleteAsync($"/api/v1/admin/towns/{id}")).StatusCode);
        Assert.DoesNotContain(await NamesAsync(), t => t.GetProperty("name").GetString() == "Testpatti");
        await site.RunAsync(sp => sp.GetRequiredService<ShopSeed>().RunAsync()); // A restart doesn't fill the list again.
        Assert.DoesNotContain(await NamesAsync(), t => t.GetProperty("name").GetString() == "Testpatti");
    }

    [Fact]
    public async Task Every_admin_address_asks_who_you_are_and_what_you_may_do()
    {
        await site.RunAsync(async sp => Assert.True((await sp.GetRequiredService<RoleManager<ShopRole>>().CreateAsync(new ShopRole { Name = "May nothing" })).Succeeded));
        var (staff, guest) = (await site.StaffAsync("May nothing"), site.Browser());
        string[] own = ["/api/v1/admin/me", "/api/v1/admin/notices", "/api/v1/admin/notices/read",
            "/api/v1/admin/push/look", "/api/v1/admin/push/on", "/api/v1/admin/push/off", "/api/v1/admin/push/test", // Only the person's own devices.
            // Lists that fill the choices on many pages. Reading only; the settings hold nothing secret.
            "/api/v1/admin/settings", "/api/v1/admin/products/variants", "/api/v1/admin/categories", "/api/v1/admin/taxes", "/api/v1/admin/warehouses", "/api/v1/admin/towns/names"];
        var addresses = site.AdminAddresses().Where(a => !a.Path.StartsWith("/api/v1/admin/auth/", StringComparison.Ordinal)).ToList();
        Assert.True(addresses.Count > 80, $"{addresses.Count} addresses");
        var open = new List<string>();
        foreach (var (method, path) in addresses)
        {
            async Task<HttpStatusCode> AskAsync(HttpClient http) => (await http.SendAsync(new HttpRequestMessage(new HttpMethod(method), path) { Content = method == "GET" ? null : JsonContent.Create(new { }) })).StatusCode;
            if (await AskAsync(guest) != HttpStatusCode.Unauthorized) open.Add($"guest {method} {path}");
            if (!(own.Contains(path) && (method == "GET" || path.EndsWith("/read", StringComparison.Ordinal) || path.Contains("/push/", StringComparison.Ordinal))) && !path.StartsWith("/api/v1/admin/own/", StringComparison.Ordinal) && await AskAsync(staff) is var answer and not HttpStatusCode.Forbidden) open.Add($"staff {method} {path}: {answer}");
        }

        Assert.Empty(open);
    }

    [Fact]
    public async Task A_request_from_another_site_changes_nothing()
    {
        var other = site.Browser(ownHeader: false);
        await other.PostAsync("/api/v1/auth/login", new { email = "a@b.test", password = "x" }, Bad);
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.PostAsync("/api/v1/payments/webhooks/razorpay", new StringContent("{}"))).StatusCode); // Webhooks need a signature instead.
        await site.Browser().GetAsync("/api/v1/nothing", HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_even_for_the_right_one()
    {
        var (http, email) = (site.Browser(), ShopWorld.NewEmail());
        await http.PostAsync("/api/v1/auth/register", new { name = "Asha", email, password = "long enough" }, Ok);
        for (var i = 0; i < 5; i++) await http.PostAsync("/api/v1/auth/login", new { email, password = "wrong" }, Bad);
        Assert.Contains("15 minutes", (await http.PostAsync("/api/v1/auth/login", new { email, password = "long enough" }, Bad)).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task A_reset_link_works_once_and_signs_other_devices_out()
    {
        var (http, email) = (site.Browser(), ShopWorld.NewEmail());
        await http.PostAsync("/api/v1/auth/register", new { name = "Asha", email, password = "long enough" }, Ok);
        await site.Browser().PostAsync("/api/v1/auth/forgot", new { email }, Done);
        await site.Browser().PostAsync("/api/v1/auth/forgot", new { email = "nobody@b.test" }, Done); // The same answer.
        var link = "";
        await site.RunAsync(async sp => link = (await sp.GetRequiredService<ShopDbContext>().Emails.FirstAsync(e => e.To == email && e.Template == "reset")).Html);
        var parts = System.Text.RegularExpressions.Regex.Match(WebUtility.HtmlDecode(link), "reset\\?u=([^&]+)&t=([\\w-]+)");
        var body = new { user = parts.Groups[1].Value, token = parts.Groups[2].Value, password = "a new password" };
        await site.Browser().PostAsync("/api/v1/auth/reset", body, Done);
        await site.Browser().PostAsync("/api/v1/auth/reset", body, Bad);
        Assert.Equal(JsonValueKind.Null, (await http.GetAsync("/api/v1/auth/me", Ok)).ValueKind);
        await site.Browser().PostAsync("/api/v1/auth/login", new { email, password = "a new password" }, Ok);
    }

    [Fact]
    public async Task A_customer_sees_only_their_own_orders_addresses_and_wishes()
    {
        var admin = await site.StaffAsync(Permissions.SuperAdmin);
        var (product, variant, _) = await ProductAsync(admin);
        var (mine, other) = (site.Browser(), site.Browser());
        foreach (var http in new[] { mine, other }) await http.PostAsync("/api/v1/auth/register", new { name = "Asha", email = ShopWorld.NewEmail(), password = "long enough" }, Ok);
        var address = (await mine.PostAsync("/api/v1/account/addresses", new { label = "Home", isDefault = true, address = ShopWorld.Home() }, Ok)).GetProperty("id").GetString();
        Assert.Equal(Done, (await other.DeleteAsync($"/api/v1/account/addresses/{address}")).StatusCode);
        Assert.Equal(1, (await mine.GetAsync("/api/v1/account/addresses", Ok)).GetArrayLength());
        Assert.Equal(Done, (await mine.PutAsync($"/api/v1/account/wishlist/{product}", null)).StatusCode);
        Assert.Equal(1, (await mine.GetAsync("/api/v1/account/wishlist", Ok)).GetArrayLength());
        Assert.Equal(Done, (await mine.PutAsJsonAsync("/api/v1/account/cart", new[] { new { variantId = variant, quantity = 3 } })).StatusCode);
        Assert.Equal(3, (await mine.GetAsync("/api/v1/account/cart", Ok))[0].GetProperty("quantity").GetInt32());
        var number = (await mine.PostAsync("/api/v1/checkout", new { items = new[] { new { variantId = variant, quantity = 1 } }, address = ShopWorld.Home(), requestKey = Guid.NewGuid().ToString("N") }, Ok)).GetProperty("number").GetString();
        await mine.GetAsync($"/api/v1/orders/{number}", Ok);
        await other.GetAsync($"/api/v1/orders/{number}", Bad);
        Assert.Equal(1, (await mine.GetAsync("/api/v1/account/orders", Ok)).GetProperty("total").GetInt32());
        await mine.PostAsync($"/api/v1/account/reviews/{product}", new { stars = 5, text = "Nice" }, Bad); // Not delivered yet.
    }

    [Fact]
    public async Task A_blocked_customer_and_a_removed_team_member_are_out_at_once()
    {
        var boss = await site.StaffAsync(Permissions.SuperAdmin);
        var (customer, email) = (site.Browser(), ShopWorld.NewEmail());
        await customer.PostAsync("/api/v1/auth/register", new { name = "Asha", email, password = "long enough" }, Ok);
        var id = (await boss.GetAsync($"/api/v1/admin/customers?q={email}", Ok)).GetProperty("items")[0].GetProperty("id").GetString();
        await boss.PostAsync($"/api/v1/admin/customers/{id}/block", new { }, Done);
        Assert.Equal(JsonValueKind.Null, (await customer.GetAsync("/api/v1/auth/me", Ok)).ValueKind);

        var staffEmail = ShopWorld.NewEmail();
        var support = await site.StaffAsync("Customer Support", staffEmail);
        var person = (await boss.GetAsync("/api/v1/admin/staff", Ok)).GetProperty("people").EnumerateArray().First(p => p.GetProperty("email").GetString() == staffEmail).GetProperty("id").GetString();
        Assert.Equal(Done, (await boss.DeleteAsync($"/api/v1/admin/staff/{person}")).StatusCode);
        await support.GetAsync("/api/v1/admin/customers", HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task An_admin_with_an_authenticator_needs_the_code()
    {
        var email = ShopWorld.NewEmail();
        var http = await site.StaffAsync("Admin", email);
        var key = (await http.PostAsync("/api/v1/admin/own/code/start", new { }, Ok)).GetProperty("key").GetString()!;
        await http.PostAsync("/api/v1/admin/own/code/confirm", new { code = "000000" }, Bad);
        await http.PostAsync("/api/v1/admin/own/code/confirm", new { code = Totp(key) }, Done);
        await http.GetAsync("/api/v1/admin/orders", Ok);

        var fresh = site.Browser();
        Assert.True((await fresh.PostAsync("/api/v1/admin/auth/login", new { email, password = "long enough" }, Ok)).GetProperty("codeNeeded").GetBoolean());
        await fresh.GetAsync("/api/v1/admin/orders", HttpStatusCode.Forbidden);
        await fresh.PostAsync("/api/v1/admin/auth/code", new { code = Totp(key) }, Done);
        await fresh.GetAsync("/api/v1/admin/orders", Ok);
    }

    [Fact]
    public async Task Nobody_gives_away_more_than_they_may_do_and_a_super_admin_always_stays()
    {
        var boss = await site.StaffAsync(Permissions.SuperAdmin);
        await boss.PostAsync("/api/v1/admin/roles", new { name = "Team lead", permissions = new[] { Permissions.Users, Permissions.Orders } }, Ok);
        var lead = await site.StaffAsync("Team lead");
        Assert.Contains("your own", (await lead.PostAsync("/api/v1/admin/staff", new { email = ShopWorld.NewEmail(), name = "Friend", roles = new[] { Permissions.SuperAdmin } }, Bad)).GetProperty("detail").GetString());
        await lead.PostAsync("/api/v1/admin/roles", new { name = "Mine", permissions = new[] { Permissions.Integrations } }, Bad);
        await lead.PostAsync("/api/v1/admin/staff", new { email = ShopWorld.NewEmail(), name = "Friend", roles = new[] { "Team lead" } }, Ok);
    }

    [Fact]
    public async Task Google_makes_one_account_per_person_and_never_an_admin()
    {
        var (http, email, subject) = (site.Browser(), ShopWorld.NewEmail(), Guid.NewGuid().ToString("N"));
        Assert.Equal("/#/account", await site.GoogleAsync(http, subject, email));
        Assert.Equal(email, (await http.GetAsync("/api/v1/auth/me", Ok)).GetProperty("email").GetString());
        Assert.Equal("/#/account", await site.GoogleAsync(site.Browser(), subject, "changed-" + email)); // The same person with a new address.
        await site.RunAsync(async sp => Assert.Equal(1, await sp.GetRequiredService<ShopDbContext>().UserLogins.CountAsync(l => l.ProviderKey == subject)));
        Assert.Equal("/admin/#/login?google=not-allowed", await site.GoogleAsync(site.Browser(), subject, email, "admin"));
        await http.GetAsync("/api/v1/admin/me", HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Google_is_never_joined_to_a_password_account_by_the_address_alone()
    {
        var (http, email, subject) = (site.Browser(), ShopWorld.NewEmail(), Guid.NewGuid().ToString("N"));
        await http.PostAsync("/api/v1/auth/register", new { name = "Asha", email, password = "long enough" }, Ok);
        Assert.Equal("/#/login?google=link", await site.GoogleAsync(site.Browser(), subject, email));
        Assert.Equal("/#/account", await site.GoogleAsync(http, subject, email)); // Signed in with the password first: linked.
        Assert.True((await http.GetAsync("/api/v1/auth/me", Ok)).GetProperty("google").GetBoolean());
        Assert.Equal("/#/login?google=unverified", await site.GoogleAsync(site.Browser(), Guid.NewGuid().ToString("N"), ShopWorld.NewEmail(), verified: false));
    }

    [Theory]
    [InlineData("aud", "someone-else")]
    [InlineData("iss", "https://evil.test")]
    [InlineData("nonce", "old")]
    [InlineData("exp", 1000)]
    [InlineData("forged", true)]
    public async Task A_google_statement_that_is_not_right_signs_nobody_in(string claim, object value)
    {
        var http = site.Browser();
        Assert.Equal("/#/login?google=failed", await site.GoogleAsync(http, Guid.NewGuid().ToString("N"), ShopWorld.NewEmail(), spoil: c => c[claim] = value));
        Assert.Equal(JsonValueKind.Null, (await http.GetAsync("/api/v1/auth/me", Ok)).ValueKind);
    }

    [Fact]
    public async Task Google_answers_without_our_own_state_are_refused_and_invited_staff_get_in()
    {
        Assert.Equal("/#/login?google=expired", (await site.Browser().GetAsync("/api/v1/auth/google/callback?code=x&state=y")).Headers.Location!.ToString());
        var email = ShopWorld.NewEmail();
        await site.StaffAsync("Order Manager", email);
        var http = site.Browser();
        Assert.Equal("/admin/#/", await site.GoogleAsync(http, Guid.NewGuid().ToString("N"), email, "admin"));
        await http.GetAsync("/api/v1/admin/orders", Ok);
        Assert.Equal("/admin/#/login?google=not-allowed", await site.GoogleAsync(site.Browser(), Guid.NewGuid().ToString("N"), ShopWorld.NewEmail(), "admin"));
    }

    [Fact]
    public async Task The_shops_pages_are_dressed_for_search_and_files_get_safe_headers()
    {
        var admin = await site.StaffAsync(Permissions.SuperAdmin);
        var (_, _, slug) = await ProductAsync(admin, "Tom & <b>Jo</b>");
        var home = await site.Browser().GetAsync("/");
        var words = await home.Content.ReadAsStringAsync();
        Assert.DoesNotContain("noindex", words);
        Assert.Contains("data-shop=\"live\"", words); // The page without samples.
        Assert.Contains("script-src 'self'", home.Headers.GetValues("Content-Security-Policy").Single());
        var page = await (await site.Browser().GetAsync("/product/" + slug)).Content.ReadAsStringAsync();
        Assert.Contains("Tom &amp; &lt;b&gt;Jo&lt;/b&gt; | ", page);
        Assert.DoesNotContain("<b>Jo", page);
        Assert.Contains("/product/" + slug, await (await site.Browser().GetAsync("/sitemap.xml")).Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await site.Browser().GetAsync("/product/nothing")).StatusCode);
        Assert.Contains("Disallow: /admin", await (await site.Browser().GetAsync("/robots.txt")).Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Redirect, (await site.Browser().GetAsync("/studio/shop-admin")).StatusCode); // To Book Studio's sign-in.
    }

    [Fact]
    public async Task Book_studios_owner_becomes_super_admin_and_an_old_password_for_that_address_stops_working()
    {
        // Somebody made a customer account with the owner's address before the owner came.
        var email = ShopWorld.NewEmail();
        var stranger = site.Browser();
        await site.RunAsync(async sp => Assert.True((await sp.GetRequiredService<UserManager<ShopUser>>().CreateAsync(new ShopUser { UserName = email, Email = email }, "strangers password")).Succeeded));
        var owner = await site.StudioAsync(email);
        var withoutCode = await site.StudioAsync(ShopWorld.NewEmail(), withCode: false);
        var second = await site.StudioAsync(ShopWorld.NewEmail());

        var opened = await owner.GetAsync("/studio/shop-admin");
        Assert.Equal("/admin/", opened.Headers.Location?.ToString());
        owner.DefaultRequestHeaders.Remove("Cookie");
        owner.DefaultRequestHeaders.Add("Cookie", string.Join("; ", opened.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0])));
        Assert.Equal(Permissions.All.Count, (await owner.GetAsync("/api/v1/admin/me", Ok)).GetProperty("permissions").GetArrayLength());
        Assert.NotEqual(Ok, (await stranger.PostAsJsonAsync("/api/v1/admin/auth/login", new { email, password = "strangers password" })).StatusCode);
        Assert.Contains("/account/authenticator", (await withoutCode.GetAsync("/studio/shop-admin")).Headers.Location!.ToString());
        Assert.Equal(HttpStatusCode.Forbidden, (await second.GetAsync("/studio/shop-admin")).StatusCode);
    }

    [Fact]
    public async Task An_enquiry_can_be_followed_with_the_contact_it_was_sent_from()
    {
        var http = site.Browser();
        var number = (await http.PostAsync("/api/v1/enquiries", new { kind = "gift", name = "Asha", contact = "98765 43210", text = "Twenty packs", details = new { count = 20 } }, Ok)).GetProperty("number").GetString();
        await http.PostAsync("/api/v1/orders/track", new { number, contact = "9876543211" }, HttpStatusCode.NotFound);
        Assert.Equal("Twenty packs", (await http.PostAsync("/api/v1/orders/track", new { number, contact = "+91 9876543210" }, Ok)).GetProperty("enquiry").GetProperty("text").GetString());
    }

    [Fact]
    public async Task A_file_that_is_no_picture_is_refused()
    {
        var admin = await site.StaffAsync(Permissions.SuperAdmin);
        using var form = new MultipartFormDataContent { { new ByteArrayContent("<svg onload=alert(1)>"u8.ToArray()) { Headers = { ContentType = new MediaTypeHeaderValue("image/png") } }, "file", "x.png" } };
        Assert.Equal(Bad, (await admin.PostAsync("/api/v1/admin/products/images", form)).StatusCode);
    }

    private static async Task<(string Product, string Variant, string Slug)> ProductAsync(HttpClient admin, string? name = null)
    {
        var category = (await admin.GetAsync("/api/v1/admin/categories", Ok)).EnumerateArray().First(c => c.GetProperty("slug").GetString() == "books").GetProperty("id").GetString();
        var tax = (await admin.PostAsync("/api/v1/admin/taxes", new { name = "Books " + Guid.NewGuid().ToString("N")[..6], hsnCode = "4903", ratePercent = 0, active = true }, Ok)).GetProperty("id").GetString();
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAADwAAAA8CAIAAAC1nk4lAAAASUlEQVR42u3OAQkAAAgDsEczohGNYgtBGCzAUj3vRFpaWlpaWlpaWlpaWlpaWlpaWlpaWlpaWlpaWlpaWlpaWlpaWlpaWlr6wgJRz7xal1otugAAAABJRU5ErkJggg==");
        using var form = new MultipartFormDataContent { { new ByteArrayContent(png), "file", "x.png" } };
        var uploaded = await admin.PostAsync("/api/v1/admin/products/images", form);
        Assert.True(uploaded.IsSuccessStatusCode, await uploaded.Content.ReadAsStringAsync());
        var picture = (await uploaded.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("url").GetString();
        var product = (await admin.PostAsync("/api/v1/admin/products", new
        {
            type = "PhysicalBook", name = name ?? "Book " + Guid.NewGuid().ToString("N")[..8], shortDescription = "A book", description = "Long words", categoryId = category, taxCategoryId = tax,
            variants = new[] { new { name = "A4", sku = "S" + Guid.NewGuid().ToString("N")[..8], price = 120, costPrice = 40, weightGrams = 200, lengthCm = 30, widthCm = 21, heightCm = 1, isDigital = false, active = true, lowStockAt = 2 } }, images = new[] { new { url = picture, alt = "Cover" } },
        }, Ok)).GetProperty("id").GetString()!;
        Assert.Equal(0, (await admin.PostAsync("/api/v1/admin/products/status", new { status = "Active", ids = new[] { product } }, Ok)).GetProperty("problems").GetArrayLength());
        var full = await admin.GetAsync($"/api/v1/admin/products/{product}", Ok);
        var variant = full.GetProperty("variants")[0].GetProperty("id").GetString()!;
        var warehouse = (await admin.GetAsync("/api/v1/admin/warehouses", Ok))[0].GetProperty("id").GetString();
        await admin.PostAsync("/api/v1/admin/stock/opening", new { variantId = variant, warehouseId = warehouse, quantity = 20 }, Done);
        return (product, variant, full.GetProperty("slug").GetString()!);
    }

    private static string Totp(string key)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bits = string.Concat(key.Select(c => Convert.ToString(alphabet.IndexOf(c), 2).PadLeft(5, '0')));
        var secret = Enumerable.Range(0, bits.Length / 8).Select(i => Convert.ToByte(bits.Substring(i * 8, 8), 2)).ToArray();
        var step = BitConverter.GetBytes(DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30);
        Array.Reverse(step);
#pragma warning disable CA5350 // The authenticator standard uses SHA-1.
        var hash = System.Security.Cryptography.HMACSHA1.HashData(secret, step);
#pragma warning restore CA5350
        var at = hash[^1] & 15;
        var number = ((hash[at] & 127) << 24) | (hash[at + 1] << 16) | (hash[at + 2] << 8) | hash[at + 3];
        return (number % 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    }
}
