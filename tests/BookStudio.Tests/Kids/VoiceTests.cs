using System.Net;
using System.Text.Json;
using BookStudio.Core.Common;
using BookStudio.Core.Kids;
using BookStudio.Infrastructure.Kids;
using BookStudio.Infrastructure.Shop;
using BookStudio.Tests.Shop;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Kids;

/// <summary>Books read aloud, from the recording to the phone.</summary>
public sealed class VoiceTests(ShopSite site) : IClassFixture<ShopSite>
{
    private const string V1 = "/api/mobile/v1";

    private static SoundFile Sound(byte mark = 1, int ms = 2000) => new([0x1A, 0x45, 0xDF, 0xA3, mark, .. Guid.NewGuid().ToByteArray()], ms);

    [Fact]
    public void Only_sounds_a_phone_plays_are_taken()
    {
        Assert.Equal("audio/webm", AudioRules.TypeOf(Sound().Content));
        Assert.Equal("audio/mpeg", AudioRules.TypeOf("ID3xxxx"u8));
        Assert.Equal("audio/mpeg", AudioRules.TypeOf([0xFF, 0xFB, 0x90]));
        Assert.Equal("audio/mp4", AudioRules.TypeOf("\0\0\0\u0018ftypM4A isom"u8));
        Assert.Null(AudioRules.TypeOf("<html>"u8));
        Assert.Null(AudioRules.WhyNot(Sound()));
        foreach (var wrong in new[] { new SoundFile([], 2000), Sound(ms: 10), Sound(ms: 700_000), new SoundFile("<script>"u8.ToArray(), 2000), new SoundFile(new byte[AudioRules.MostBytes + 1], 2000) })
        {
            Assert.NotNull(AudioRules.WhyNot(wrong));
        }
    }

    [Fact]
    public async Task A_voice_is_heard_when_every_page_is_read_and_the_words_are_still_the_same()
    {
        var phone = site.Browser(ownHeader: false);
        await site.RunAsync(async sp =>
        {
            var (voices, titles, db, files) = (sp.GetRequiredService<VoiceService>(), sp.GetRequiredService<TitleService>(), sp.GetRequiredService<KidsDbContext>(), sp.GetRequiredService<IFileStore>());
            var book = await KidsBooks.BookAsync(sp, pages: 2, title: "Aloud " + Guid.NewGuid().ToString("N")[..6]);
            var shelf = await KidsBooks.PrepareAsync(sp, book);
            var titleId = shelf.Title!.Id;
            var pages = JsonSerializer.Deserialize<ReleaseContent>(shelf.Waiting!.ContentJson, ShopJson.Options)!.Pages;
            string Words(int page) => AudioRules.Words(pages[page - 1]);

            await Assert.ThrowsAsync<KidsRuleException>(() => voices.AddVoiceAsync(titleId, "Grandpa", agrees: false, "owner"));
            var voice = await voices.AddVoiceAsync(titleId, " Grandpa ", agrees: true, "owner");
            var firstTry = Sound();
            await voices.SaveClipAsync(voice.Id, 1, Words(1), firstTry);
            await voices.SaveClipAsync(voice.Id, 1, Words(1), Sound(2)); // Read again.
            Assert.False(files.Exists(ReleaseBuilder.PathOf(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(firstTry.Content)), "audio/webm")));
            var half = Assert.Single(await voices.VoicesAsync(titleId, pages));
            Assert.Equal([2], half.Missing);
            Assert.False((await KidsBooks.PrepareAsync(sp, book)).Waiting!.HasVoice);

            await voices.SaveClipAsync(voice.Id, 2, "Other words.", Sound(3));
            Assert.Equal([2], Assert.Single(await voices.VoicesAsync(titleId, pages)).Old);
            Assert.False((await KidsBooks.PrepareAsync(sp, book)).Waiting!.HasVoice);

            await voices.SaveClipAsync(voice.Id, 2, Words(2), Sound(4));
            await Assert.ThrowsAsync<KidsRuleException>(() => voices.AddSoundAsync("Lullaby", "", "CC0", Sound(5), "owner"));
            await voices.AddSoundAsync("Lullaby", "Made by us", "Own work", Sound(5), "owner");
            var music = (await voices.SoundsAsync()).Single(s => s.Name == "Lullaby");
            await voices.SetMusicAsync(titleId, music.Id);
            var release = await KidsBooks.PublishAsync(sp, book);
            Assert.True(release.HasVoice);

            var answer = await phone.GetAsync($"{V1}/books/{titleId}", HttpStatusCode.OK);
            var read = Assert.Single(answer.GetProperty("voices").EnumerateArray());
            Assert.Equal(("Grandpa", false, 2), (read.GetProperty("name").GetString(), read.GetProperty("ai").GetBoolean(), read.GetProperty("clips").GetArrayLength()));
            Assert.DoesNotContain("owner", answer.ToString(), StringComparison.Ordinal);
            var file = await phone.GetAsync($"{V1}/files/{read.GetProperty("clips")[0].GetProperty("file").GetString()}");
            Assert.Equal((HttpStatusCode.OK, "audio/webm"), (file.StatusCode, file.Content.Headers.ContentType!.MediaType));
            Assert.Equal(music.Hash, answer.GetProperty("music").GetString());
            Assert.Contains(titleId.ToString(), (await phone.GetAsync($"{V1}/books?voice=true", HttpStatusCode.OK)).ToString(), StringComparison.Ordinal);

            // What is in the app stays whole when the voice and the music are deleted here.
            await voices.DeleteVoiceAsync(voice.Id);
            await voices.DeleteSoundAsync(music.Id);
            Assert.Null((await db.Titles.AsNoTracking().FirstAsync(t => t.Id == titleId)).MusicId);
            foreach (var kept in await db.ReleaseFiles.Where(f => f.ReleaseId == release.Id).ToListAsync()) Assert.True(files.Exists(ReleaseBuilder.PathOf(kept.Hash, kept.Type)));
        });
    }

    [Fact]
    public async Task The_phones_own_voice_can_be_switched_off()
    {
        var phone = site.Browser(ownHeader: false);
        Assert.True((await phone.GetAsync($"{V1}/config", HttpStatusCode.OK)).GetProperty("phoneVoice").GetBoolean());
        await site.RunAsync(sp => sp.GetRequiredService<KidsSettingsStore>().SaveAsync(new KidsSettings { PhoneVoice = false }, "owner"));
        Assert.False((await phone.GetAsync($"{V1}/config", HttpStatusCode.OK)).GetProperty("phoneVoice").GetBoolean());
    }
}
