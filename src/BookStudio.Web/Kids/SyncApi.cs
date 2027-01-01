using BookStudio.Core.Kids;
using BookStudio.Infrastructure.Kids;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Web.Kids;

/// <summary>What the phones of one account tell each other, and the sums that belong to nobody.</summary>
public static class SyncApi
{
    private const int MostLines = 500;

    public sealed record ReadingLine(Guid Book, int Page, int Furthest, DateTimeOffset? FinishedAt, DateTimeOffset At);

    public sealed record FavouriteLine(Guid Book, bool On, DateTimeOffset At);

    public sealed record GameLine(Guid Game, int Stars, DateTimeOffset At);

    public sealed record BadgeLine(string Badge, DateTimeOffset At);

    public sealed record SyncRequest(List<ReadingLine>? Reading, List<FavouriteLine>? Favourites, List<GameLine>? Games = null, List<BadgeLine>? Badges = null);

    public sealed record CountLine(string Measure, Guid Book, int Count);

    public sealed record CountRequest(List<CountLine>? Counts);

    public static void MapKidsSync(this IEndpointRouteBuilder api)
    {
        api.MapPost("/sync", SyncAsync).NeedsAccount();
        api.MapPost("/counts", CountsAsync).RequireRateLimiting(KidsApi.SignInLimit);
    }

    private static IResult TooMuch() => KidsApi.Problem(StatusCodes.Status400BadRequest, "invalid", "That is too much at once.");

    /// <summary>Takes in what this phone knows and answers with what is true now. Every rule gives the same end however often a
    /// line comes, so a phone whose answer got lost simply sends it again.</summary>
    private static async Task<IResult> SyncAsync(SyncRequest request, HttpContext http, KidsDbContext db, TimeProvider clock, CancellationToken cancellationToken)
    {
        var (reading, favourites, games, badges) = (request.Reading ?? [], request.Favourites ?? [], request.Games ?? [], request.Badges ?? []);
        if (reading.Count + favourites.Count + games.Count + badges.Count > MostLines)
        {
            return TooMuch();
        }

        var (userId, now) = (http.Session().UserId, clock.GetUtcNow());
        // A phone whose clock runs ahead must not win for ever.
        DateTimeOffset Past(DateTimeOffset at)
        {
            at = at > now ? now : at.ToUniversalTime();
            return at.AddTicks(-(at.Ticks % TimeSpan.TicksPerMicrosecond)); // As the database keeps it.
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        // One phone of an account after the other.
        await db.Accounts.FromSql($"SELECT * FROM kids.\"Accounts\" WHERE \"UserId\" = {userId} FOR UPDATE").AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        var named = reading.Select(r => r.Book).Concat(favourites.Select(f => f.Book)).Distinct().ToList();
        var known = (await db.Titles.Where(t => named.Contains(t.Id)).Select(t => t.Id).ToListAsync(cancellationToken)).ToHashSet();
        var read = await db.ReadingProgress.Where(p => p.UserId == userId).ToDictionaryAsync(p => p.TitleId, cancellationToken);
        var hearts = await db.Favourites.Where(f => f.UserId == userId).ToDictionaryAsync(f => f.TitleId, cancellationToken);
        foreach (var line in reading.Where(l => known.Contains(l.Book)))
        {
            if (!read.TryGetValue(line.Book, out var progress))
            {
                db.ReadingProgress.Add(read[line.Book] = progress = new ReadingProgress { UserId = userId, TitleId = line.Book });
            }

            progress.Merge(Math.Clamp(line.Page, 0, 2000), Math.Clamp(line.Furthest, 0, 2000), line.FinishedAt is { } done ? Past(done) : null, Past(line.At));
        }

        foreach (var line in favourites.Where(l => known.Contains(l.Book)))
        {
            if (!hearts.TryGetValue(line.Book, out var heart))
            {
                db.Favourites.Add(hearts[line.Book] = heart = new Favourite { UserId = userId, TitleId = line.Book });
            }

            heart.Merge(line.On, Past(line.At));
        }

        var played = games.Select(g => g.Game).Distinct().ToList();
        var playable = (await db.Games.Where(g => played.Contains(g.Id)).Select(g => g.Id).ToListAsync(cancellationToken)).ToHashSet();
        var results = await db.GameResults.Where(r => r.UserId == userId).ToDictionaryAsync(r => r.GameId, cancellationToken);
        foreach (var line in games.Where(l => playable.Contains(l.Game)))
        {
            if (!results.TryGetValue(line.Game, out var result))
            {
                db.GameResults.Add(results[line.Game] = result = new GameResult { UserId = userId, GameId = line.Game });
            }

            result.Merge(line.Stars, Past(line.At));
        }

        var earned = await db.Achievements.Where(a => a.UserId == userId).ToDictionaryAsync(a => a.Key, cancellationToken);
        foreach (var line in badges.Where(l => BadgeRules.IsKnown(l.Badge)))
        {
            if (!earned.TryGetValue(line.Badge, out var badge))
            {
                db.Achievements.Add(earned[line.Badge] = badge = new Achievement { UserId = userId, Key = line.Badge });
            }

            badge.Merge(Past(line.At));
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        // The phone may never have seen these books, so their covers come along.
        var mine = read.Keys.Union(hearts.Keys).ToList();
        var books = await LibraryApi.CardsAsync(LibraryApi.InApp(db).Where(r => mine.Contains(r.TitleId)), cancellationToken);
        return Results.Ok(new
        {
            Refused = named.Where(id => !known.Contains(id)),
            Reading = read.Values.Select(p => new { Book = p.TitleId, Page = p.LastPage, Furthest = p.FurthestPage, p.FinishedAt, At = p.ChangedAt }),
            Favourites = hearts.Values.Select(f => new { Book = f.TitleId, f.On, At = f.ChangedAt }),
            Books = books,
            Games = results.Values.Select(r => new { Game = r.GameId, r.Stars, At = r.FirstAt }),
            Badges = earned.Values.Select(b => new { Badge = b.Key, At = b.EarnedAt }),
        });
    }

    /// <summary>Adds a phone's sums to the day's. No account, no number of the phone, no time of day.</summary>
    private static async Task<IResult> CountsAsync(CountRequest request, KidsDbContext db, TimeProvider clock, CancellationToken cancellationToken)
    {
        var counts = request.Counts ?? [];
        if (counts.Count > MostLines)
        {
            return TooMuch();
        }

        var asked = counts.Select(c => c.Book).Distinct().ToList();
        var inApp = (await LibraryApi.InApp(db).Where(r => asked.Contains(r.TitleId)).Select(r => r.TitleId).ToListAsync(cancellationToken)).ToHashSet();
        var day = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        foreach (var sum in counts.Where(c => c.Count > 0 && inApp.Contains(c.Book) && DailyCount.Measures.Contains(c.Measure)).GroupBy(c => (c.Measure, c.Book)).OrderBy(g => g.Key.Book).ThenBy(g => g.Key.Measure))
        {
            var count = Math.Min(sum.Sum(c => (long)c.Count), DailyCount.MostAtOnce);
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO kids."DailyCounts" ("Day", "Measure", "TitleId", "Count") VALUES ({day}, {sum.Key.Measure}, {sum.Key.Book}, {count})
                ON CONFLICT ("Day", "Measure", "TitleId") DO UPDATE SET "Count" = kids."DailyCounts"."Count" + {count}
                """, cancellationToken);
        }

        return Results.NoContent();
    }
}
