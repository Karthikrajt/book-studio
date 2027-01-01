using System.Security.Cryptography;
using System.Text.Json;
using BookStudio.Core.Common;
using BookStudio.Core.Kids;
using BookStudio.Infrastructure.Kids;
using BookStudio.Infrastructure.Shop;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Web.Kids;

/// <summary>The books in the kids' app. Only copies the owner published are ever read here.</summary>
public static class LibraryApi
{
    private const int PageSize = 24, RowSize = 10;

    /// <summary>What a list shows of a book.</summary>
    internal sealed record Card(Guid Id, string Kind, string Name, string Language, int AgeFrom, int AgeTo, string Cover, bool Voice);

    public static void MapKidsLibrary(this IEndpointRouteBuilder api)
    {
        var library = api.MapGroup("").ForNewEnoughApps();
        library.MapGet("/home", HomeAsync);
        library.MapGet("/books", BooksAsync);
        library.MapGet("/books/{id:guid}", BookAsync);
        api.MapGet("/files/{hash}", FileAsync).DisableRateLimiting(); // One book is some forty files.
    }

    internal static IQueryable<Release> InApp(KidsDbContext db) => db.Releases.AsNoTracking().Where(r => r.State == ReleaseState.Published);

    internal static async Task<List<Card>> CardsAsync(IQueryable<Release> releases, CancellationToken cancellationToken) =>
        [.. (await releases.Select(r => new { r.TitleId, r.Kind, r.Name, r.Language, r.AgeFrom, r.AgeTo, r.Cover, r.HasVoice }).ToListAsync(cancellationToken))
            .Select(r => new Card(r.TitleId, Word(r.Kind), r.Name, r.Language, r.AgeFrom, r.AgeTo, r.Cover, r.HasVoice))];

    private static string Word(TitleKind kind) => kind.ToString().ToLowerInvariant();

    /// <summary>Newest first. "New" is when the book first came into the app, so a corrected copy doesn't jump to the front.</summary>
    private static IQueryable<Release> Newest(KidsDbContext db, IQueryable<Release> releases) =>
        releases.OrderByDescending(r => db.Releases.Where(o => o.TitleId == r.TitleId).Min(o => o.PublishedAt)).ThenBy(r => r.Id);

    /// <summary>The books opened most in the last days. The worth of one early reader says nothing, so a few opens are needed.</summary>
    private static IQueryable<Release> Popular(KidsDbContext db, IQueryable<Release> releases, DateOnly since) =>
        from release in releases
        let opened = db.DailyCounts.Where(c => c.TitleId == release.TitleId && c.Measure == "opened" && c.Day >= since).Sum(c => (long?)c.Count) ?? 0
        where opened >= 10
        orderby opened descending, release.Id
        select release;

    private static async Task<IResult> HomeAsync(HttpContext http, KidsDbContext db, TimeProvider clock, CancellationToken cancellationToken)
    {
        var all = InApp(db);
        var rows = new (string Key, IQueryable<Release> Releases)[]
        {
            ("first", Newest(db, all.Where(r => db.Titles.Any(t => t.Id == r.TitleId && t.Featured)))),
            ("popular", Popular(db, all, DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).AddDays(-30))),
            ("new", Newest(db, all)),
            ("stories", Newest(db, all.Where(r => r.Kind != TitleKind.Colouring))),
            ("colouring", Newest(db, all.Where(r => r.Kind == TitleKind.Colouring))),
        };
        var full = new List<object>();
        foreach (var (key, releases) in rows)
        {
            if (await CardsAsync(releases.Take(RowSize), cancellationToken) is { Count: > 0 } books)
            {
                full.Add(new { Key = key, Books = books });
            }
        }

        return Answer(http, new { Rows = full });
    }

    private static async Task<IResult> BooksAsync(string? kind, int? age, string? language, string? q, bool? voice, int? page, HttpContext http, KidsDbContext db, CancellationToken cancellationToken)
    {
        var books = InApp(db);
        if (!string.IsNullOrEmpty(kind))
        {
            // To a child a comic is a story too.
            books = kind switch
            {
                "story" => books.Where(r => r.Kind != TitleKind.Colouring),
                "colouring" => books.Where(r => r.Kind == TitleKind.Colouring),
                "comic" => books.Where(r => r.Kind == TitleKind.Comic),
                _ => books.Where(r => false),
            };
        }

        if (age is { } years)
        {
            books = books.Where(r => r.AgeFrom <= years && r.AgeTo >= years);
        }

        if (!string.IsNullOrEmpty(language))
        {
            books = books.Where(r => r.Language == language);
        }

        if (voice == true)
        {
            books = books.Where(r => r.HasVoice);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var words = q.Trim();
            words = (words.Length > 60 ? words[..60] : words).Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal);
            books = books.Where(r => EF.Functions.ILike(r.Name, $"%{words}%"));
        }

        var number = Math.Clamp(page ?? 1, 1, 10_000);
        var cards = await CardsAsync(Newest(db, books).Skip((number - 1) * PageSize).Take(PageSize + 1), cancellationToken);
        return Answer(http, new { Books = cards.Take(PageSize), Page = number, More = cards.Count > PageSize });
    }

    private static async Task<IResult> BookAsync(Guid id, HttpContext http, KidsDbContext db, CancellationToken cancellationToken)
    {
        if (await InApp(db).FirstOrDefaultAsync(r => r.TitleId == id, cancellationToken) is not { } release)
        {
            return KidsApi.Problem(StatusCodes.Status404NotFound, "gone", "This book isn't in the app any more.");
        }

        var original = await db.Titles.Where(t => t.Id == id).Select(t => t.OriginalBookId).FirstAsync(cancellationToken);
        var languages = await InApp(db).Where(r => r.TitleId != id && db.Titles.Any(t => t.Id == r.TitleId && t.OriginalBookId == original))
            .OrderBy(r => r.Language).Select(r => new { Id = r.TitleId, r.Language }).ToListAsync(cancellationToken);
        var content = JsonSerializer.Deserialize<ReleaseContent>(release.ContentJson, ShopJson.Options)!;
        return Answer(http, new
        {
            Id = id, Release = release.Number, Kind = Word(release.Kind), release.Name, release.Blurb, release.Language, release.AgeFrom, release.AgeTo, Languages = languages, content.Ai, content.Cover, Pages = content.Pages.Select(p => new { p.Number, p.Heading, p.Text, p.Picture, Layout = p.Layout?.ToLowerInvariant(), Motion = p.Motion?.ToLowerInvariant(), Spots = p.Spots?.Select(s => new { s.X, s.Y, s.R, Kind = s.Kind.ToString().ToLowerInvariant(), s.Label, s.Say, s.Page }), Drawing = p.Drawing is { } d ? new { d.Lines, d.Map, d.Width, d.Height, d.Areas } : null }), content.Bytes, content.Voices, content.Music,
        });
    }

    /// <summary>A picture or sound of a book that is in the app. A phone in the middle of the copy before may finish it, unless that copy was taken out.</summary>
    private static async Task<IResult> FileAsync(string hash, HttpContext http, KidsDbContext db, IFileStore files, CancellationToken cancellationToken)
    {
        var type = !ReleaseBuilder.IsHash(hash) ? null : await db.ReleaseFiles.Where(f => f.Hash == hash && db.Releases.Any(r => r.Id == f.ReleaseId && (r.State == ReleaseState.Published || (r.State == ReleaseState.Replaced && r.PublishedAt != null && r.WithdrawnAt == null))))
            .Select(f => f.Type).FirstOrDefaultAsync(cancellationToken);
        if (type is null || !files.Exists(ReleaseBuilder.PathOf(hash, type)))
        {
            return KidsApi.Problem(StatusCodes.Status404NotFound, "gone", "This file isn't in the app any more.");
        }

        http.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        return Results.File(files.FullPath(ReleaseBuilder.PathOf(hash, type)), type, enableRangeProcessing: true);
    }

    /// <summary>An answer with its fingerprint: a phone that has it already gets "nothing new" instead of all of it.</summary>
    internal static IResult Answer(HttpContext http, object answer)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(answer, ShopJson.Options);
        var tag = $"\"{Convert.ToHexStringLower(SHA256.HashData(json))[..32]}\"";
        http.Response.Headers.ETag = tag;
        http.Response.Headers.CacheControl = "no-cache";
        return http.Request.Headers.IfNoneMatch.Contains(tag) ? Results.StatusCode(StatusCodes.Status304NotModified) : Results.Bytes(json, "application/json");
    }
}
