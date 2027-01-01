using System.Text.Json;
using BookStudio.Core.Books;
using BookStudio.Core.Kids;
using BookStudio.Infrastructure.Shop;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Kids;

/// <summary>A book in the app, whose pages a game may use.</summary>
public sealed record GameBook(Guid Title, string Name, string Language, IReadOnlyList<KidsPage> Pages);

/// <summary>A published game with the pages its pictures stand on. Only whole ones are made: when a book leaves the app, its games go too.</summary>
public sealed record PlayableGame(KidsGame Game, GameCopy Copy, IReadOnlyDictionary<GamePicture, KidsPage> Pages);

/// <summary>The games of the kids' app: what the owner makes, and what children may play.</summary>
public sealed class GameService(KidsDbContext db, ContentSafety safety, TimeProvider clock)
{
    public async Task<List<KidsGame>> AllAsync(CancellationToken cancellationToken = default) => await db.Games.AsNoTracking().OrderBy(g => g.Kind).ThenBy(g => g.Name).ToListAsync(cancellationToken);

    public async Task<KidsGame?> FindAsync(Guid id, CancellationToken cancellationToken = default) => await db.Games.AsNoTracking().FirstOrDefaultAsync(g => g.Id == id, cancellationToken);

    public static GameSetup SetupOf(KidsGame game) => JsonSerializer.Deserialize<GameSetup>(game.SetupJson, ShopJson.Options)!;

    /// <summary>The books in the app with their pages.</summary>
    public async Task<List<GameBook>> BooksAsync(IReadOnlyCollection<Guid>? only = null, CancellationToken cancellationToken = default) =>
        [.. (await db.Releases.AsNoTracking().Where(r => r.State == ReleaseState.Published && (only == null || only.Contains(r.TitleId))).OrderBy(r => r.Name)
            .Select(r => new { r.TitleId, r.Name, r.Language, r.ContentJson }).ToListAsync(cancellationToken))
            .Select(r => new GameBook(r.TitleId, r.Name, r.Language, JsonSerializer.Deserialize<ReleaseContent>(r.ContentJson, ShopJson.Options)!.Pages))];

    /// <summary>Keeps the draft. What children play stays as it is.</summary>
    public async Task<Guid> SaveAsync(KidsGame draft, GameSetup setup, CancellationToken cancellationToken = default)
    {
        setup = GameRules.Tidy(draft.Kind, setup);
        var (name, language) = (draft.Name.Trim(), GameRules.HasWords(draft.Kind) ? draft.Language : null);
        await CheckAsync(draft.Kind, name, language, draft.AgeFrom, draft.AgeTo, setup, draft.Id, cancellationToken);
        var game = await db.Games.FirstOrDefaultAsync(g => g.Id == draft.Id, cancellationToken);
        if (game is null)
        {
            db.Games.Add(game = new KidsGame { Id = draft.Id, Kind = draft.Kind });
        }

        (game.Name, game.Language, game.AgeFrom, game.AgeTo, game.SetupJson, game.ChangedAt) = (name, language, draft.AgeFrom, draft.AgeTo, JsonSerializer.Serialize(setup, ShopJson.Options), clock.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return game.Id;
    }

    /// <summary>The owner approves the draft as it was saved. Children play it from now on.</summary>
    public async Task PublishAsync(Guid id, string by, CancellationToken cancellationToken = default)
    {
        var game = await db.Games.FirstOrDefaultAsync(g => g.Id == id, cancellationToken) ?? throw new KidsRuleException("This game isn't here any more.");
        var setup = SetupOf(game);
        await CheckAsync(game.Kind, game.Name, game.Language, game.AgeFrom, game.AgeTo, setup, id, cancellationToken);
        (game.PublishedJson, game.PublishedAt, game.PublishedBy) = (JsonSerializer.Serialize(new GameCopy(game.Name, game.Language, game.AgeFrom, game.AgeTo, setup), ShopJson.Options), clock.GetUtcNow(), by);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task TakeOutAsync(Guid id, CancellationToken cancellationToken = default) =>
        await db.Games.Where(g => g.Id == id).ExecuteUpdateAsync(g => g.SetProperty(x => x.PublishedJson, (string?)null).SetProperty(x => x.PublishedAt, (DateTimeOffset?)null).SetProperty(x => x.PublishedBy, (string?)null), cancellationToken);

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) => await db.Games.Where(g => g.Id == id).ExecuteDeleteAsync(cancellationToken);

    /// <summary>Adds the ready-made games that aren't here yet, as drafts. Says how many.</summary>
    public async Task<int> AddReadyAsync(CancellationToken cancellationToken = default)
    {
        var names = await db.Games.Select(g => g.Name).ToListAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var fresh = GameRules.Ready().Where(r => !names.Contains(r.Name)).Select(r => new KidsGame
        {
            Kind = r.Kind, Name = r.Name, Language = r.Language, AgeFrom = r.From, AgeTo = r.To, SetupJson = JsonSerializer.Serialize(r.Setup, ShopJson.Options), ChangedAt = now,
        }).ToList();
        db.Games.AddRange(fresh);
        await db.SaveChangesAsync(cancellationToken);
        return fresh.Count;
    }

    /// <summary>What children can play now, by kind and name. A challenge keeps only the games that are there, and needs two.</summary>
    public async Task<List<PlayableGame>> PlayableAsync(CancellationToken cancellationToken = default)
    {
        var games = (await db.Games.AsNoTracking().Where(g => g.PublishedJson != null).ToListAsync(cancellationToken))
            .Select(g => (Game: g, Copy: JsonSerializer.Deserialize<GameCopy>(g.PublishedJson!, ShopJson.Options)!)).ToList();
        var books = (await BooksAsync([.. games.SelectMany(g => g.Copy.Setup.Pictures()).Select(p => p.Title).Distinct()], cancellationToken)).ToDictionary(b => b.Title);
        var whole = new List<PlayableGame>();
        foreach (var (game, copy) in games.Where(g => g.Game.Kind != GameKind.Challenge))
        {
            var pages = copy.Setup.Pictures().Distinct().ToDictionary(p => p, p => PageOf(books, p));
            if (pages.Values.All(p => p is not null) && (game.Kind != GameKind.Hidden || HiddenIn(pages[copy.Setup.Picture!]!).Any()))
            {
                whole.Add(new PlayableGame(game, copy, pages!));
            }
        }

        var there = whole.Select(g => g.Game.Id).ToHashSet();
        foreach (var (game, copy) in games.Where(g => g.Game.Kind == GameKind.Challenge))
        {
            var rest = copy.Setup.Games.Where(there.Contains).ToList();
            if (rest.Count >= 2)
            {
                whole.Add(new PlayableGame(game, copy with { Setup = copy.Setup with { Games = rest } }, new Dictionary<GamePicture, KidsPage>()));
            }
        }

        return [.. whole.OrderBy(g => g.Game.Kind).ThenBy(g => g.Copy.Name, StringComparer.Ordinal)];
    }

    /// <summary>The things to find on a page are the spots the owner marked there as hidden.</summary>
    public static IEnumerable<KidsSpot> HiddenIn(KidsPage page) => (page.Spots ?? []).Where(s => s.Kind == SpotKind.Find);

    private static KidsPage? PageOf(Dictionary<Guid, GameBook> books, GamePicture picture) => books.GetValueOrDefault(picture.Title)?.Pages.FirstOrDefault(p => p.Number == picture.Page);

    private async Task CheckAsync(GameKind kind, string name, string? language, int ageFrom, int ageTo, GameSetup setup, Guid id, CancellationToken cancellationToken)
    {
        if (GameRules.WhyNot(kind, name, language, ageFrom, ageTo, setup) is { } why)
        {
            throw new KidsRuleException(why);
        }

        if (GameRules.WordsOf(name, setup).SelectMany(safety.Check).FirstOrDefault() is { } unsafeWord)
        {
            throw new KidsRuleException(unsafeWord + ".");
        }

        var books = (await BooksAsync([.. setup.Pictures().Select(p => p.Title).Distinct()], cancellationToken)).ToDictionary(b => b.Title);
        if (setup.Pictures().Any(p => PageOf(books, p) is null))
        {
            throw new KidsRuleException("One of the pictures is from a book that isn't in the app any more. Take it out or choose another one.");
        }

        if (kind == GameKind.Hidden && !HiddenIn(PageOf(books, setup.Picture!)!).Any())
        {
            throw new KidsRuleException("Nothing is hidden on this page yet. Open the page under Kids app, mark the places with \"A hidden thing is found\", and publish the book again.");
        }

        if (kind == GameKind.Challenge && await db.Games.CountAsync(g => setup.Games.Contains(g.Id) && g.Id != id && g.Kind != GameKind.Challenge && g.PublishedJson != null, cancellationToken) != setup.Games.Count)
        {
            throw new KidsRuleException("A challenge is made of games that are in the app, and not of other challenges.");
        }
    }
}
