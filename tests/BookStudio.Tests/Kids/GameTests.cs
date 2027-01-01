using System.Net;
using BookStudio.Core.Books;
using BookStudio.Core.Kids;
using BookStudio.Infrastructure.Kids;
using BookStudio.Tests.Shop;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Kids;

/// <summary>Games from the owner's form to the phone.</summary>
public sealed class GameTests(ShopSite site) : IClassFixture<ShopSite>
{
    private const string V1 = "/api/mobile/v1";
    private static readonly Guid Book = Guid.CreateVersion7();

    private static GamePicture Page(int page) => new(Book, page);

    private static string? Why(GameKind kind, GameSetup setup, string? language = "English") => GameRules.WhyNot(kind, "A game", language, 3, 6, GameRules.Tidy(kind, setup));

    private static GameSetup Good(GameKind kind) => new()
    {
        Picture = Page(1), Places = ["Sea", "Land"], Games = [Guid.NewGuid(), Guid.NewGuid()],
        Things = [new("Whale", Page(1)), new("Cow", Page(2), 1)], Questions = [new("What is this?", kind == GameKind.Quiz ? ["Cow", "Whale", "", ""] : [])],
    };

    [Fact]
    public void Every_kind_can_be_made_and_keeps_only_its_own_part()
    {
        Assert.Equal(14, Enum.GetValues<GameKind>().Length);
        foreach (var kind in Enum.GetValues<GameKind>())
        {
            Assert.Null(Why(kind, Good(kind)));
            Assert.NotEqual("", GameRules.Label(kind));
        }

        var maze = GameRules.Tidy(GameKind.Maze, Good(GameKind.Maze));
        Assert.Empty(maze.Pictures());
        Assert.Empty(maze.Questions);
        Assert.All(GameRules.Ready(), r => Assert.Null(GameRules.WhyNot(r.Kind, r.Name, r.Language, r.From, r.To, r.Setup)));
    }

    [Fact]
    public void A_game_that_could_not_be_solved_is_refused()
    {
        Assert.NotNull(Why(GameKind.Jigsaw, new GameSetup()));
        Assert.NotNull(Why(GameKind.Jigsaw, new GameSetup(Across: 7) { Picture = Page(1) }));
        Assert.NotNull(Why(GameKind.Memory, new GameSetup { Things = [new("", Page(1))] }));
        Assert.NotNull(Why(GameKind.Memory, new GameSetup { Things = [new("", Page(1)), new("", Page(1))] }));
        Assert.NotNull(Why(GameKind.Words, new GameSetup { Things = [new("Cow", Page(1)), new("cow ", Page(2))] }));
        Assert.NotNull(Why(GameKind.Words, Good(GameKind.Words), language: null));
        Assert.NotNull(Why(GameKind.Letters, new GameSetup(), "Hindi"));
        Assert.NotNull(Why(GameKind.Maze, new GameSetup(Level: 4)));
        Assert.NotNull(Why(GameKind.Counting, new GameSetup(Rounds: 99)));
        Assert.NotNull(Why(GameKind.Sort, Good(GameKind.Sort) with { Places = ["Sea"] }));
        Assert.NotNull(Why(GameKind.Sort, Good(GameKind.Sort) with { Things = [new("Cow", null, 5), new("Whale")] }));
        Assert.NotNull(Why(GameKind.Quiz, new GameSetup { Questions = [new("What?", ["Yes"])] }));
        Assert.NotNull(Why(GameKind.Quiz, new GameSetup { Questions = [new("What?", ["Yes", "yes"])] }));
        Assert.NotNull(Why(GameKind.Challenge, new GameSetup { Games = [Book, Book] }));
    }

    [Fact]
    public async Task Children_play_what_was_approved_and_only_while_its_books_are_in_the_app()
    {
        var phone = site.Browser(ownHeader: false);
        await site.RunAsync(async sp =>
        {
            var (games, titles) = (sp.GetRequiredService<GameService>(), sp.GetRequiredService<TitleService>());
            async Task<List<string?>> ShownAsync() => [.. (await phone.GetAsync($"{V1}/activities", HttpStatusCode.OK)).GetProperty("games").EnumerateArray().Select(g => g.GetProperty("name").GetString())];
            var book = await KidsBooks.BookAsync(sp, BookType.Colouring, title: "Games " + Guid.NewGuid().ToString("N")[..6]);
            var waiting = (await KidsBooks.PrepareAsync(sp, book)).Title!.Id;
            var memory = new KidsGame { Kind = GameKind.Memory, Name = "Bear cards" };
            var setup = new GameSetup { Things = [new("", new(waiting, 1)), new("", new(waiting, 2))] };
            await Assert.ThrowsAsync<KidsRuleException>(() => games.SaveAsync(memory, setup)); // The book isn't in the app yet.
            await KidsBooks.PublishAsync(sp, book);
            await Assert.ThrowsAsync<KidsRuleException>(() => games.SaveAsync(new KidsGame { Kind = GameKind.Memory, Name = "Batman cards" }, setup));
            await games.SaveAsync(memory, setup);
            Assert.DoesNotContain("Bear cards", await ShownAsync());
            await games.PublishAsync(memory.Id, "owner");
            Assert.Contains("Bear cards", await ShownAsync());

            // A change is a draft until it is approved too.
            memory.Name = "Bear pairs";
            await games.SaveAsync(memory, setup);
            Assert.Contains("Bear cards", await ShownAsync());
            await games.PublishAsync(memory.Id, "owner");
            var whole = await phone.GetAsync($"{V1}/activities/{memory.Id}", HttpStatusCode.OK);
            Assert.Equal(("memory", "Bear pairs", 2), (whole.GetProperty("kind").GetString(), whole.GetProperty("name").GetString(), whole.GetProperty("things").GetArrayLength()));
            Assert.Equal(HttpStatusCode.OK, (await phone.GetAsync($"{V1}/files/{whole.GetProperty("things")[0].GetProperty("picture").GetProperty("large").GetString()}")).StatusCode);

            await Assert.ThrowsAsync<KidsRuleException>(() => games.SaveAsync(new KidsGame { Kind = GameKind.Hidden, Name = "Seek" }, new GameSetup { Picture = new(waiting, 1) }));
            Assert.Equal(GameRules.Ready().Count(), await games.AddReadyAsync());
            Assert.Equal(0, await games.AddReadyAsync());
            var maze = (await games.AllAsync()).First(g => g.Kind == GameKind.Maze);
            var row = new KidsGame { Kind = GameKind.Challenge, Name = "Two in a row" };
            await Assert.ThrowsAsync<KidsRuleException>(() => games.SaveAsync(row, new GameSetup { Games = [memory.Id, maze.Id] }));
            await games.PublishAsync(maze.Id, "owner");
            await games.SaveAsync(row, new GameSetup { Games = [memory.Id, maze.Id] });
            await games.PublishAsync(row.Id, "owner");
            Assert.Equal(2, (await phone.GetAsync($"{V1}/activities/{row.Id}", HttpStatusCode.OK)).GetProperty("games").GetArrayLength());

            await titles.TakeOutAsync(waiting, "a mistake", "owner");
            var left = await ShownAsync();
            Assert.Contains(maze.Name, left);
            Assert.DoesNotContain("Bear pairs", left);
            Assert.DoesNotContain("Two in a row", left);
            await phone.GetAsync($"{V1}/activities/{memory.Id}", HttpStatusCode.NotFound);
            await games.TakeOutAsync(maze.Id);
            Assert.DoesNotContain(maze.Name, await ShownAsync());
        });
    }

    [Fact]
    public async Task Hidden_things_are_the_places_marked_on_the_page()
    {
        var phone = site.Browser(ownHeader: false);
        await site.RunAsync(async sp =>
        {
            var (games, titles) = (sp.GetRequiredService<GameService>(), sp.GetRequiredService<TitleService>());
            var book = await KidsBooks.BookAsync(sp, title: "Hidden " + Guid.NewGuid().ToString("N")[..6]);
            var title = (await KidsBooks.PrepareAsync(sp, book)).Title!.Id;
            await titles.SaveExtrasAsync(title, 1, PageLayout.Normal, PageMotion.None, [new(.5, .5, .1, SpotKind.Find, "Button"), new(.2, .2, .1, SpotKind.Move, "Bear")]);
            await KidsBooks.PublishAsync(sp, book);
            var id = await games.SaveAsync(new KidsGame { Kind = GameKind.Hidden, Name = "Find the button" }, new GameSetup { Picture = new(title, 1) });
            await games.PublishAsync(id, "owner");
            var spots = (await phone.GetAsync($"{V1}/activities/{id}", HttpStatusCode.OK)).GetProperty("spots");
            Assert.Equal("Button", Assert.Single(spots.EnumerateArray()).GetProperty("label").GetString());
        });
    }

    [Fact]
    public void Stars_end_the_same_in_any_order()
    {
        var (early, late) = (DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(1));
        var (one, two) = (new GameResult(), new GameResult());
        one.Merge(1, early);
        one.Merge(3, late);
        one.Merge(3, late);
        two.Merge(3, late);
        two.Merge(1, early);
        Assert.Equal((3, early), (one.Stars, one.FirstAt));
        Assert.Equal((3, early), (two.Stars, two.FirstAt));
    }
}
