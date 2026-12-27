using BookStudio.Core.Books;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Characters;
using BookStudio.Infrastructure.Imaging;
using BookStudio.Infrastructure.Settings;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using StbImageSharp;

namespace BookStudio.Tests.Characters;

/// <summary>Dishu and Ruva's friends, who join a book on the owner's tick, and characters drawn from the owner's own
/// pictures instead of paid ones.</summary>
public sealed class FriendsTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    [Fact]
    public void The_friends_words_are_safe_and_their_names_can_be_read_back()
    {
        var look = Friends.Describe(Friends.Starters.Select(f => (f.Name, f.Description)));

        Assert.Equal(["Prithvik", "Prithviksha", "Chintu"], Friends.Names(look));
        Assert.Empty(new ContentSafety().Check(look!));
        Assert.Contains("Loves his brown teddy bear.", look); // nothing is cut
        Assert.Empty(StoryRules.HeroNames(Friends.LookLine(look!))); // they join in, but no story must name every one
        Assert.Null(Friends.Describe([]));
        Assert.Empty(Friends.Names(null));
    }

    [Fact]
    public void Long_descriptions_still_fit_with_the_book()
    {
        var look = Friends.Describe(Enumerable.Range(1, 4).Select(i => ($"Friend{i}", new string('x', Character.MaxDescriptionLength))));

        Assert.InRange(look!.Length, 1, Friends.MaxLookLength);
        Assert.Equal(4, Friends.Names(look).Count);
    }

    [Fact]
    public async Task The_friends_are_added_once_with_the_owners_pictures_and_no_cost()
    {
        await using var services = new TestServices(database);
        using var scope = services.Scope();
        var studio = services.Get<CharacterStudio>(scope);

        await studio.SeedFriendsAsync();
        var list = await studio.ListAsync();

        Assert.Equal(["Chintu", "Prithvik", "Prithviksha"], list.Select(c => c.Name).Order());
        foreach (var friend in list)
        {
            Assert.False(friend.IsBrand);
            var pictures = await studio.PicturesAsync(friend.Id);
            Assert.Equal(["front", "full-body"], pictures.Keys.Order());
            Assert.Equal(0, await studio.EstimateInrAsync(friend.Id));
            await studio.ApproveAsync(friend.Id, "owner");
        }

        Assert.Empty(await services.Db(scope).Costs.ToListAsync());

        // Archived friends don't come back when the app starts again.
        await studio.ArchiveAsync(list[0].Id);
        await studio.SeedFriendsAsync();
        Assert.Equal(2, (await studio.ListAsync()).Count);
    }

    [Fact]
    public async Task An_own_picture_stands_on_white_and_only_goes_on_a_draft()
    {
        await using var services = new TestServices(database);
        using var scope = services.Scope();
        var studio = services.Get<CharacterStudio>(scope);
        var kiki = await studio.AddAsync("Kiki", "A small red kite with a smiling face.", isBrand: true, null);
        var clear = PngWriter.WriteRgba(500, 800, new byte[500 * 800 * 4], 72); // see-through all over

        await studio.UseOwnPictureAsync(kiki.Id, "full-body", clear);

        var asset = (await studio.PicturesAsync(kiki.Id))["full-body"];
        var saved = ImageResult.FromMemory(await File.ReadAllBytesAsync(Path.Combine(services.FilesRoot, asset.FilePath)), ColorComponents.RedGreenBlue);
        Assert.Equal((1024, 1024), (saved.Width, saved.Height));
        Assert.All(new[] { 0, saved.Data.Length / 2, saved.Data.Length - 1 }, i => Assert.Equal(255, saved.Data[i]));
        var missing = await Assert.ThrowsAsync<InvalidOperationException>(() => studio.ApproveAsync(kiki.Id, "owner"));
        Assert.Contains("Missing: Front.", missing.Message);

        await Assert.ThrowsAsync<InvalidOperationException>(() => studio.UseOwnPictureAsync(kiki.Id, "front", [1, 2, 3]));
        var small = await Assert.ThrowsAsync<InvalidOperationException>(() => studio.UseOwnPictureAsync(kiki.Id, "front", PngWriter.WriteRgba(50, 50, new byte[10000], 72)));
        Assert.Contains("too small", small.Message);

        await studio.UseOwnPictureAsync(kiki.Id, "front", clear);
        await studio.ApproveAsync(kiki.Id, "owner");
        await Assert.ThrowsAsync<InvalidOperationException>(() => studio.UseOwnPictureAsync(kiki.Id, "front", clear));
    }

    [Fact]
    public async Task A_book_with_friends_knows_them_and_is_drawn_from_their_pictures()
    {
        await using var services = new TestServices(database);
        using var scope = services.Scope();
        var studio = services.Get<CharacterStudio>(scope);
        await studio.SeedFriendsAsync();
        var characters = services.Get<CharacterReferences>(scope);

        var book = await IdeaAsync(services, scope, BookType.PictureStory, friends: true);

        Assert.Equal(["Prithvik", "Prithviksha", "Chintu"], Friends.Names(book.FriendsLook));
        Assert.Null(book.SeriesId);
        var defaults = await services.Get<BookDefaultsStore>(scope).GetAsync();
        Assert.Contains("Prithviksha looks like this: An Indian girl", defaults.HeroesFor(book));
        Assert.True(await characters.FriendsPicturesMissingAsync(book));

        foreach (var friend in await studio.ListAsync())
        {
            await studio.ApproveAsync(friend.Id, "owner");
        }

        Assert.False(await characters.FriendsPicturesMissingAsync(book));
        var page = await characters.ForBookAsync(book, forCover: false, scene: "Prithvik and Chintu fly a paper plane.");
        Assert.Contains("Prithvik (full body)", page.Shown);
        Assert.Contains("Chintu (full body)", page.Shown);
        Assert.DoesNotContain(page.Shown, s => s.StartsWith("Prithviksha", StringComparison.Ordinal));
        Assert.Contains("leave out what the children hold", page.WhoIsWho);

        // A book without them is drawn as before.
        var plain = await IdeaAsync(services, scope, BookType.PictureStory, friends: false);
        Assert.Null(plain.FriendsLook);
        Assert.Equal(defaults.Heroes.Trim(), defaults.HeroesFor(plain));
        Assert.Empty((await characters.ForBookAsync(plain, forCover: false)).Shown);
    }

    [Theory]
    [InlineData(BookType.HowToDraw, false, false)]
    [InlineData(BookType.Comic, false, true)]
    [InlineData(BookType.PictureStory, true, false)]
    public async Task Books_the_friends_do_not_fit_leave_them_out(BookType type, bool superheroes, bool ownCast)
    {
        await using var services = new TestServices(database);
        using var scope = services.Scope();
        await services.Get<CharacterStudio>(scope).SeedFriendsAsync();

        Assert.Null((await IdeaAsync(services, scope, type, friends: true, superheroes, ownCast)).FriendsLook);
    }

    private static async Task<Book> IdeaAsync(TestServices services, Microsoft.Extensions.DependencyInjection.IServiceScope scope, BookType type, bool friends, bool superheroes = false, bool ownCast = false) =>
        await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
            new NewIdea(type, "A paper plane", "", "planes", "4-8", 12, null, null, HeroPresence: ownCast ? HeroPresence.None : null, Superheroes: superheroes, Friends: friends), "owner");
}
