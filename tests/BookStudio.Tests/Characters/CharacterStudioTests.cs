using BookStudio.Core.Books;
using BookStudio.Infrastructure.Characters;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Tests.Characters;

/// <summary>Characters are kept as versions: a draft can change, a locked version never does, a new version starts as
/// a draft copy, and archiving hides without deleting. Dishu and Ruva are added once as draft brand characters.</summary>
public sealed class CharacterStudioTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    [Fact]
    public async Task Dishu_and_Ruva_are_added_once_as_draft_brand_characters()
    {
        await using var services = new TestServices(database);
        using var scope = services.Scope();
        var studio = services.Get<CharacterStudio>(scope);

        await studio.SeedAsync();
        await studio.SeedAsync();

        var list = await studio.ListAsync();
        Assert.Equal(["Dishu", "Ruva"], list.Select(c => c.Name));
        Assert.All(list, c =>
        {
            Assert.True(c.IsBrand);
            Assert.Equal(CharacterState.Draft, c.State);
            Assert.Equal(1, c.Version);
            Assert.Equal(c.Id, c.LineageId);
        });
    }

    [Fact]
    public async Task Seeding_never_brings_back_characters_after_the_owner_archived_them()
    {
        await using var services = new TestServices(database);
        using var scope = services.Scope();
        var studio = services.Get<CharacterStudio>(scope);
        await studio.SeedAsync();
        foreach (var c in await studio.ListAsync())
        {
            await studio.ArchiveAsync(c.Id);
        }

        await studio.SeedAsync();

        Assert.Empty(await studio.ListAsync());
        Assert.Equal(2, await services.Db(scope).Characters.CountAsync());
    }

    [Fact]
    public async Task A_series_character_creates_its_series_and_needs_words()
    {
        await using var services = new TestServices(database);
        using var scope = services.Scope();
        var studio = services.Get<CharacterStudio>(scope);

        var kiki = await studio.AddAsync("Kiki", "A small red kite with a smiling face and a blue tail.", isBrand: false, "Sky Friends");

        var series = await services.Db(scope).Series.SingleAsync();
        Assert.Equal(("Sky Friends", series.Id), (series.Name, kiki.SeriesId!.Value));
        await Assert.ThrowsAsync<InvalidOperationException>(() => studio.AddAsync("Bo", "short", isBrand: true, null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => studio.AddAsync("Bo", "A round blue ball with eyes.", isBrand: false, " "));
    }

    [Fact]
    public async Task A_locked_version_never_changes_and_a_new_version_starts_as_a_draft_copy()
    {
        await using var services = new TestServices(database);
        using var scope = services.Scope();
        var studio = services.Get<CharacterStudio>(scope);
        var dishu = await studio.AddAsync("Dishu", "A boy of about 6 in a red polo shirt.", isBrand: true, null);
        await studio.UpdateDraftAsync(dishu.Id, "Dishu", "A boy of about 6 in a red polo shirt with an elephant.");

        // Locking comes with the reference pictures (Part 2); here it is set directly.
        var db = services.Db(scope);
        (await db.Characters.SingleAsync(c => c.Id == dishu.Id)).State = CharacterState.Locked;
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => studio.UpdateDraftAsync(dishu.Id, "Dishu", "Something else entirely here."));
        var next = await studio.NewVersionAsync(dishu.Id);

        Assert.Equal((2, CharacterState.Draft, dishu.LineageId), (next.Version, next.State, next.LineageId));
        Assert.Equal("A boy of about 6 in a red polo shirt with an elephant.", next.Description);
        await Assert.ThrowsAsync<InvalidOperationException>(() => studio.NewVersionAsync(next.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => studio.NewVersionAsync(dishu.Id));

        var listed = Assert.Single(await studio.ListAsync());
        Assert.Equal(2, listed.Version);
        Assert.Equal([2, 1], (await studio.VersionsAsync(dishu.LineageId)).Select(v => v.Version));
        Assert.Equal(CharacterState.Locked, (await db.Characters.AsNoTracking().SingleAsync(c => c.Id == dishu.Id)).State);
    }
}
