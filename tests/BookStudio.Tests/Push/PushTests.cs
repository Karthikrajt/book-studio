using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BookStudio.Core.Common;
using BookStudio.Core.Shop;
using BookStudio.Infrastructure.Push;
using BookStudio.Infrastructure.Shop;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Push;

/// <summary>Notifications on the owner's phone and computer (specs/049-notifications). No test calls a real push company.</summary>
public sealed class PushTests : IAsyncLifetime
{
    private const string Google = "https://fcm.googleapis.com/fcm/send/";
    private readonly TestDatabase database = new();
    private readonly PushCompany company = new();
    private TestServices services = null!;

    public async Task InitializeAsync()
    {
        await database.InitializeAsync();
        services = new TestServices(database, configure: s => s.AddHttpClient(PushSender.Client).ConfigurePrimaryHttpMessageHandler(() => company));
        await RunAsync(async sp =>
        {
            var shop = sp.GetRequiredService<ShopDbContext>();
            await shop.Database.MigrateAsync();
            shop.Users.Add(new ShopUser { Id = "staff", UserName = "staff", Email = "s@shop.test", IsStaff = true });
            shop.Users.Add(new ShopUser { Id = "blocked", UserName = "blocked", Email = "b@shop.test", IsStaff = true, Blocked = true });
            await shop.SaveChangesAsync();
        });
        services.Clock.SetUtcNow(India(12)); // Noon.
    }

    public async Task DisposeAsync()
    {
        await services.DisposeAsync();
        await database.DisposeAsync();
    }

    [Fact]
    public void The_encryption_gives_the_example_of_the_standard()
    {
        // RFC 8291, section 5 and appendix A.
        var sender = WebPush.Decode("BP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A8");
        using var once = ECDiffieHellman.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, D = WebPush.Decode("yfWPiYE-n46HLnH0KqZOF1fJJU3MYrct3AELtAQ-oRw"), Q = new() { X = sender[1..33], Y = sender[33..] } });
        var hidden = WebPush.Encrypt("When I grow up, I want to be a watermelon"u8.ToArray(), WebPush.Decode("BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4"), WebPush.Decode("BTBZMqHH6r4Tts7J_aSIgg"), once, WebPush.Decode("DGv6ra1nlYgDCS1FRnbzlw"));
        Assert.Equal(WebPush.Decode("DGv6ra1nlYgDCS1FRnbzlwAAEABBBP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A_yl95bQpu6cVPTpK4Mqgkf1CXztLVBSt2Ks3oZwbuwXPXLWyouBWLVWGNWQexSgSxsj_Qulcy4a-fN"), hidden);
    }

    [Theory]
    [InlineData("https://fcm.googleapis.com/fcm/send/abc", true)]
    [InlineData("https://updates.push.services.mozilla.com/wpush/v2/abc", true)]
    [InlineData("https://web.push.apple.com/abc", true)]
    [InlineData("https://wns2-pn1p.notify.windows.com/w/?token=abc", true)]
    [InlineData("http://fcm.googleapis.com/fcm/send/abc", false)]
    [InlineData("https://fcm.googleapis.com.evil.test/abc", false)]
    [InlineData("https://fcm.googleapis.com@evil.test/abc", false)]
    [InlineData("https://fcm.googleapis.com:8080/abc", false)]
    [InlineData("https://127.0.0.1/abc", false)]
    [InlineData("push.apple.com", false)]
    [InlineData(null, false)]
    public void Only_the_companies_behind_the_browsers_are_called(string? address, bool allowed) => Assert.Equal(allowed, WebPush.IsPushService(address));

    [Fact]
    public async Task An_alert_reaches_the_phone_once_and_only_the_phone_can_read_it()
    {
        var phone = await AddStudioDeviceAsync("a");
        var book = Guid.CreateVersion7();
        await AlertAsync("Draft ready for review: Kites", book: book);
        await SendAsync();
        await SendAsync();

        var (address, body, pass) = Assert.Single(company.Asked);
        Assert.Equal(Google + "a", address);
        var message = phone.Read(body);
        Assert.Equal(("Book Studio", "Draft ready for review: Kites", $"/studio/books/{book}"), (message.Title, message.Body, message.Url));
        Assert.DoesNotContain("Kites", Encoding.UTF8.GetString(body));

        // The pass is signed with the key the browser was given, for this company only.
        var parts = pass["vapid t=".Length..].Split(", k=");
        var token = parts[0].Split('.');
        await RunAsync(async sp => Assert.Equal(await sp.GetRequiredService<PushSender>().PublicKeyAsync(), parts[1]));
        var point = WebPush.Decode(parts[1]);
        using var key = ECDsa.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, Q = new() { X = point[1..33], Y = point[33..] } });
        Assert.True(key.VerifyData(Encoding.ASCII.GetBytes($"{token[0]}.{token[1]}"), WebPush.Decode(token[2]), HashAlgorithmName.SHA256));
        Assert.Equal("https://fcm.googleapis.com", JsonDocument.Parse(WebPush.Decode(token[1])).RootElement.GetProperty("aud").GetString());
    }

    [Theory]
    [InlineData(21, false)]
    [InlineData(22, true)]
    [InlineData(3, true)]
    [InlineData(6, true)]
    [InlineData(7, false)]
    public void The_night_is_from_ten_to_seven_in_India(int hour, bool night) => Assert.Equal(night, PushNews.IsNight(India(hour)));

    [Fact]
    public async Task News_of_the_night_comes_together_in_the_morning_but_orders_come_at_once()
    {
        var phone = await AddStudioDeviceAsync("a");
        await AddShopDeviceAsync("b", "staff");
        services.Clock.SetUtcNow(India(2, day: 29));
        for (var i = 1; i <= 5; i++) await AlertAsync($"Draft {i} ready");
        await NoticeAsync("New order", "D-1: ₹500 from Meena.", "#/orders/1");
        await SendAsync();
        Assert.Equal(Google + "b", Assert.Single(company.Asked).Address);

        services.Clock.SetUtcNow(India(7, day: 29));
        await SendAsync();
        var morning = phone.Read(company.Asked[^1].Body);
        Assert.Equal(2, company.Asked.Count);
        Assert.Equal("5 new messages", morning.Title);
        Assert.Contains("Draft 5 ready", morning.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Shop_news_opens_its_page_and_never_goes_to_someone_who_was_blocked()
    {
        var phone = await AddShopDeviceAsync("a", "staff");
        await AddShopDeviceAsync("b", "blocked");
        await NoticeAsync("Low stock", "Teddy, Brown: 2 left.", "#/inventory");
        await SendAsync();
        var (address, body, _) = Assert.Single(company.Asked);
        Assert.Equal(Google + "a", address);
        var message = phone.Read(body);
        Assert.Equal(("Low stock", "Teddy, Brown: 2 left.", "/admin/#/inventory"), (message.Title, message.Body, message.Url));
    }

    [Fact]
    public async Task What_was_seen_already_or_is_old_makes_no_noise()
    {
        await AddStudioDeviceAsync("a");
        await AlertAsync("Seen", dismissed: true);
        await AlertAsync("Old", hoursAgo: 30);
        await SendAsync();
        Assert.Empty(company.Asked);
    }

    [Fact]
    public async Task A_device_that_is_gone_is_forgotten_and_the_others_still_hear()
    {
        await AddStudioDeviceAsync("gone");
        await AddStudioDeviceAsync("here");
        company.Answers[Google + "gone"] = HttpStatusCode.Gone;
        await AlertAsync("One");
        await SendAsync();
        Assert.Equal(2, company.Asked.Count);
        await RunAsync(async sp => Assert.Equal(Google + "here", (await sp.GetRequiredService<Infrastructure.Data.BookStudioDbContext>().PushDevices.SingleAsync()).Endpoint));
    }

    [Fact]
    public async Task A_wrong_address_or_key_is_not_kept()
    {
        var phone = new Phone();
        await RunAsync(async sp =>
        {
            var (sender, db) = (sp.GetRequiredService<PushSender>(), sp.GetRequiredService<Infrastructure.Data.BookStudioDbContext>());
            Assert.False(await sender.AddAsync(db, "owner", "https://127.0.0.1/x", phone.PublicKey, phone.AuthSecret));
            Assert.False(await sender.AddAsync(db, "owner", Google + "a", "AAAA", phone.AuthSecret));
            Assert.False(await sender.AddAsync(db, "owner", Google + "a", phone.PublicKey, "not base64!"));
            Assert.False(await sender.AddAsync(db, "owner", null, null, null));
            Assert.Equal(0, await db.PushDevices.CountAsync());
        });
    }

    private static DateTimeOffset India(int hour, int day = 28) => new DateTimeOffset(2026, 12, day, hour, 0, 0, new TimeSpan(5, 30, 0)).ToUniversalTime();

    private async Task RunAsync(Func<IServiceProvider, Task> work)
    {
        using var scope = services.Scope();
        await work(scope.ServiceProvider);
    }

    private Task SendAsync() => RunAsync(sp => sp.GetRequiredService<PushNews>().SendAsync());

    private async Task<Phone> AddStudioDeviceAsync(string name)
    {
        var phone = new Phone();
        await RunAsync(async sp => Assert.True(await sp.GetRequiredService<PushSender>().AddAsync(sp.GetRequiredService<Infrastructure.Data.BookStudioDbContext>(), "owner", Google + name, phone.PublicKey, phone.AuthSecret)));
        return phone;
    }

    private async Task<Phone> AddShopDeviceAsync(string name, string user)
    {
        var phone = new Phone();
        await RunAsync(async sp => Assert.True(await sp.GetRequiredService<PushSender>().AddAsync(sp.GetRequiredService<ShopDbContext>(), user, Google + name, phone.PublicKey, phone.AuthSecret)));
        return phone;
    }

    private Task AlertAsync(string message, Guid? book = null, bool dismissed = false, int hoursAgo = 0) => RunAsync(async sp =>
    {
        var db = sp.GetRequiredService<Infrastructure.Data.BookStudioDbContext>();
        db.Alerts.Add(new Alert { Message = message, BookId = book, Dismissed = dismissed, At = services.Clock.GetUtcNow().AddHours(-hoursAgo) });
        await db.SaveChangesAsync();
    });

    private Task NoticeAsync(string kind, string message, string link) => RunAsync(async sp =>
    {
        sp.GetRequiredService<ShopLog>().Notice(kind, message, link);
        await sp.GetRequiredService<ShopDbContext>().SaveChangesAsync();
    });

    private sealed record Shown(string Title, string Body, string Url);

    /// <summary>The browser's side: its keys, and reading what arrives.</summary>
    private sealed class Phone
    {
        private readonly ECDiffieHellman key = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        private readonly byte[] auth = RandomNumberGenerator.GetBytes(16);

        public string PublicKey => System.Buffers.Text.Base64Url.EncodeToString(Point);
        public string AuthSecret => System.Buffers.Text.Base64Url.EncodeToString(auth);
        private byte[] Point => key.ExportParameters(false).Q is var q ? [4, .. q.X!, .. q.Y!] : [];

        public Shown Read(byte[] body)
        {
            var (salt, sender, rest) = (body[..16], body[21..86], body[86..]);
            using var other = ECDiffieHellman.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, Q = new() { X = sender[1..33], Y = sender[33..] } });
            var input = HKDF.DeriveKey(HashAlgorithmName.SHA256, key.DeriveRawSecretAgreement(other.PublicKey), 32, auth, [.. "WebPush: info\0"u8, .. Point, .. sender]);
            var plain = new byte[rest.Length - 16];
            using var aes = new AesGcm(HKDF.DeriveKey(HashAlgorithmName.SHA256, input, 16, salt, "Content-Encoding: aes128gcm\0"u8.ToArray()), 16);
            aes.Decrypt(HKDF.DeriveKey(HashAlgorithmName.SHA256, input, 12, salt, "Content-Encoding: nonce\0"u8.ToArray()), rest[..^16], rest[^16..], plain);
            Assert.Equal(2, plain[^1]);
            return JsonSerializer.Deserialize<Shown>(plain[..^1], JsonSerializerOptions.Web)!;
        }
    }

    private sealed class PushCompany : HttpMessageHandler
    {
        public List<(string Address, byte[] Body, string Pass)> Asked { get; } = [];
        public Dictionary<string, HttpStatusCode> Answers { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var address = request.RequestUri!.ToString();
            Asked.Add((address, await request.Content!.ReadAsByteArrayAsync(cancellationToken), request.Headers.GetValues("Authorization").Single()));
            return new(Answers.GetValueOrDefault(address, HttpStatusCode.Created));
        }
    }
}
