using BookStudio.Core.Prompts;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Tests.Colouring;

/// <summary>New built-in prompt wording reaches prompts the owner never edited, and never replaces the owner's own.</summary>
public sealed class PromptSeedTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    [Fact]
    public async Task Unedited_old_wording_is_upgraded_and_edited_wording_is_kept()
    {
        var defaults = PromptLibrary.LoadDefaults();
        var pageList = defaults.Single(d => d.Key == "colouring.page-list");
        var lineArt = defaults.Single(d => d.Key == "colouring.line-art");
        Assert.NotEmpty(pageList.Replaces!);
        Assert.NotEmpty(lineArt.Replaces!);

        await using var services = new TestServices(database);
        using (var scope = services.Scope())
        {
            var db = services.Db(scope);
            // An older install: the old built-in page list, and a line-art prompt the owner rewrote.
            db.PromptTemplates.Add(new PromptTemplate { Key = pageList.Key, Version = 1, Text = pageList.Replaces![0], Active = true });
            db.PromptTemplates.Add(new PromptTemplate { Key = lineArt.Key, Version = 1, Text = lineArt.Replaces![0], Active = false });
            db.PromptTemplates.Add(new PromptTemplate { Key = lineArt.Key, Version = 2, Text = "My own line-art wording for {subject}", Active = true });
            await db.SaveChangesAsync();
            await services.Get<PromptLibrary>(scope).SeedAsync();
        }

        using (var scope = services.Scope())
        {
            var library = services.Get<PromptLibrary>(scope);
            var page = await library.GetAsync(pageList.Key);
            Assert.Equal(2, page.Version);
            Assert.Equal(pageList.Text, page.Text);
            Assert.Equal("My own line-art wording for {subject}", (await library.GetAsync(lineArt.Key)).Text);
            Assert.Equal(1, (await library.GetAsync("colouring.cover-art")).Version);
            Assert.Equal(1, await services.Db(scope).PromptTemplates.CountAsync(p => p.Key == pageList.Key && p.Active));

            // Running it again changes nothing.
            await library.SeedAsync();
            Assert.Equal(2, await services.Db(scope).PromptTemplates.CountAsync(p => p.Key == pageList.Key));
        }
    }

    [Fact]
    public void Built_in_prompts_ask_for_original_characters_only()
    {
        foreach (var key in new[] { "colouring.page-list", "colouring.line-art", "colouring.cover-art" })
        {
            Assert.Contains("known characters", PromptLibrary.LoadDefaults().Single(d => d.Key == key).Text);
        }
    }
}
