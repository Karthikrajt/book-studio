using BookStudio.Core.Ai;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Ai.OpenAi;
using BookStudio.Infrastructure.Identity;
using BookStudio.Infrastructure.Settings;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Tests.Ai;

/// <summary>The AI provider, models and key chosen in Settings: admin only, the key encrypted and never shown.</summary>
public sealed class AiServiceStoreTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    [Fact]
    public async Task Admin_saves_a_key_that_is_stored_encrypted_and_switches_the_models()
    {
        await using var services = new TestServices(database);
        var (admin, other) = await UsersAsync(services);
        const string key = "sk-test-1234567890abcd";

        using (var scope = services.Scope())
        {
            var store = services.Get<AiServiceStore>(scope);
            Assert.True((await store.GetAsync()).Settings.UsesFake);
            Assert.IsType<BookStudio.Infrastructure.Ai.Fake.FakeTextModel>(services.Get<ITextModel>(scope));

            var form = OpenAi();
            Assert.Contains("Only the owner", await store.SaveAsync(form, key, false, other, "Spouse"));
            Assert.Contains("API key", (await store.SaveAsync(form, null, false, admin, "Owner"))!);
            Assert.Null(await store.SaveAsync(form, key, false, admin, "Owner"));
        }

        using (var scope = services.Scope())
        {
            // The database holds only the encrypted key.
            var row = await services.Db(scope).Settings.SingleAsync(s => s.Key == AiServiceStore.Key);
            Assert.DoesNotContain(key, row.Value);
            Assert.DoesNotContain("1234567890", row.Value);

            var view = await services.Get<AiServiceStore>(scope).GetAsync();
            Assert.True(view.HasKey);
            Assert.Equal("abcd", view.Settings.KeyHint);
            Assert.Null(view.Settings.ProtectedApiKey);

            // New scopes get the real client, with the decrypted key and the chosen models.
            Assert.IsType<OpenAiClient>(services.Get<ITextModel>(scope));
            var current = services.Get<AiServiceCache>(scope).Current;
            Assert.Equal(key, current.OpenAi.ApiKey);
            Assert.Equal("text-model-x", current.OpenAi.TextModel);
            Assert.Equal("https://example.test/v1/", current.OpenAi.BaseUrl);
        }

        using (var scope = services.Scope())
        {
            // Another process (the worker) loads the same choice from the database.
            var fresh = new AiServiceCache(Microsoft.Extensions.Options.Options.Create(new AiOptions()));
            Assert.True(fresh.Current.UsesFake);
            var store = new AiServiceStore(services.Get<AppSettings>(scope), services.Get<Microsoft.AspNetCore.DataProtection.IDataProtectionProvider>(scope),
                fresh, services.Get<Admins>(scope), TimeProvider.System, Microsoft.Extensions.Logging.Abstractions.NullLogger<AiServiceStore>.Instance);
            await store.RefreshAsync();
            Assert.Equal(key, fresh.Current.OpenAi.ApiKey);

            // Saving without a new key keeps the old one; going back to the stand-in needs no key.
            Assert.Null(await services.Get<AiServiceStore>(scope).SaveAsync(OpenAi() with { TextModel = "text-model-y" }, "", false, admin, "Owner"));
            Assert.Equal(key, services.Get<AiServiceCache>(scope).Current.OpenAi.ApiKey);
            Assert.Null(await services.Get<AiServiceStore>(scope).SaveAsync(new AiServiceSettings { Provider = "Fake" }, null, true, admin, "Owner"));
            Assert.True(services.Get<AiServiceCache>(scope).Current.UsesFake);
            Assert.False((await services.Get<AiServiceStore>(scope).GetAsync()).HasKey);
        }
    }

    [Fact]
    public async Task Bad_values_are_refused()
    {
        await using var services = new TestServices(database);
        var (admin, _) = await UsersAsync(services);
        using var scope = services.Scope();
        var store = services.Get<AiServiceStore>(scope);
        Assert.Contains("https", await store.SaveAsync(OpenAi() with { BaseUrl = "http://example.test/v1/" }, "sk-test-123456789", false, admin, "Owner"));
        Assert.Contains("model", await store.SaveAsync(OpenAi() with { ImageModel = " " }, "sk-test-123456789", false, admin, "Owner"));
        Assert.Contains("API key", await store.SaveAsync(OpenAi(), "sk test with spaces", false, admin, "Owner"));
        Assert.Contains("Only the owner", await store.ResetAsync("nobody"));
    }

    [Fact]
    public async Task The_google_key_is_kept_encrypted_beside_the_other_one()
    {
        await using var services = new TestServices(database);
        var (admin, other) = await UsersAsync(services);
        const string google = "AIza-test-0987654321wxyz";
        using var scope = services.Scope();
        var store = services.Get<AiServiceStore>(scope);
        var cache = services.Get<AiServiceCache>(scope);

        Assert.Null(await store.SaveAsync(OpenAi(), "sk-test-123456789", false, admin, "Owner"));
        Assert.False(cache.Current.OffersGoogle);
        Assert.Contains("Only the owner", await store.SaveAsync(OpenAi(), null, false, other, "Spouse", google));
        Assert.Contains("Google API key", await store.SaveAsync(OpenAi(), null, false, admin, "Owner", "with a space"));
        Assert.Contains("Google's drawing model", await store.SaveAsync(OpenAi() with { GoogleImageModel = " " }, null, false, admin, "Owner", google));
        Assert.Null(await store.SaveAsync(OpenAi() with { GoogleForNewBooks = true, GoogleImageOutputUsdPerMillion = 31 }, null, false, admin, "Owner", google));

        Assert.True(cache.Current.OffersGoogle);
        Assert.Equal(google, cache.Current.Google.ApiKey);
        Assert.Equal("sk-test-123456789", cache.Current.OpenAi.ApiKey);
        Assert.Equal(31, cache.Current.Google.ImageOutputUsdPerMillion);
        Assert.True(cache.Current.Google.ForNewBooks);
        var row = await services.Db(scope).Settings.AsNoTracking().SingleAsync(s => s.Key == AiServiceStore.Key);
        Assert.DoesNotContain("0987654321", row.Value);
        var view = await store.GetAsync();
        Assert.True(view.HasGoogleKey);
        Assert.Equal("wxyz", view.Settings.GoogleKeyHint);
        Assert.Null(view.Settings.GoogleProtectedApiKey);

        // Saving something else keeps it; the stand-in AI never uses it; deleting it leaves the other key alone.
        Assert.Null(await store.SaveAsync(view.Settings with { Provider = "Fake" }, null, false, admin, "Owner"));
        Assert.False(cache.Current.OffersGoogle);
        Assert.Null(await store.SaveAsync(view.Settings, null, false, admin, "Owner"));
        Assert.True(cache.Current.OffersGoogle);
        Assert.Null(await store.SaveAsync(view.Settings, null, false, admin, "Owner", null, removeGoogleKey: true));
        Assert.False(cache.Current.OffersGoogle);
        Assert.Equal("sk-test-123456789", cache.Current.OpenAi.ApiKey);
    }

    [Fact]
    public async Task Settings_saved_before_google_still_work()
    {
        await using var services = new TestServices(database);
        using var scope = services.Scope();
        var settings = services.Get<AppSettings>(scope);
        await settings.SetAsync(AiServiceStore.Key, """{"provider":"OpenAi","baseUrl":"https://example.test/v1/","textModel":"t","visionModel":"v","imageModel":"i"}""");
        await settings.SaveAsync();
        await services.Get<AiServiceStore>(scope).RefreshAsync();
        var current = services.Get<AiServiceCache>(scope).Current;
        Assert.Equal("gemini-nano-banana-2.1", current.Google.ImageModel);
        Assert.Equal(30, current.Google.ImageOutputUsdPerMillion);
        Assert.False(current.OffersGoogle);
    }

    private static AiServiceSettings OpenAi() => new()
    {
        Provider = "OpenAi",
        BaseUrl = "https://example.test/v1",
        TextModel = "text-model-x",
        VisionModel = "vision-model-x",
        ImageModel = "image-model-x",
        TextInputUsdPerMillion = 1,
        TextOutputUsdPerMillion = 5,
        ImageLowUsd = 0.01m,
        ImageMediumUsd = 0.02m,
        ImageHighUsd = 0.06m,
    };

    private static async Task<(string Admin, string Other)> UsersAsync(TestServices services)
    {
        using var scope = services.Scope();
        var db = services.Db(scope);
        var first = new AppUser { UserName = "owner@example.com", DisplayName = "Owner", CreatedAt = DateTimeOffset.UtcNow.AddDays(-2) };
        var second = new AppUser { UserName = "spouse@example.com", DisplayName = "Spouse", CreatedAt = DateTimeOffset.UtcNow };
        db.Users.AddRange(first, second);
        await db.SaveChangesAsync();
        return (first.Id, second.Id);
    }
}
