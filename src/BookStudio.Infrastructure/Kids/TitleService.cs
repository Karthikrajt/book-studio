using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Kids;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Shop;
using Hangfire;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Kids;

/// <summary>A finished book of Book Studio, and where it stands in the kids' app.</summary>
/// <param name="Title">Null while the owner hasn't picked the book for the app.</param>
/// <param name="Releases">Its copies, newest first.</param>
public sealed record KidsShelfBook(Book Book, string? WhyNot, KidsTitle? Title, IReadOnlyList<Release> Releases)
{
    public Release? InApp => Releases.FirstOrDefault(r => r.State == ReleaseState.Published);

    /// <summary>A copy that is newer than the one in the app and waits for the owner.</summary>
    public Release? Waiting => Releases.FirstOrDefault(r => r.State == ReleaseState.InReview);

    /// <summary>The copy that was taken out last and could go back.</summary>
    public Release? TakenOut => InApp is null ? Releases.FirstOrDefault(r => r.State == ReleaseState.Withdrawn) : null;
}

/// <summary>What the owner does with books for the kids' app. Every step asks again whether the book passed all three gates.</summary>
public sealed partial class TitleService(KidsDbContext db, BookStudioDbContext studio, IBackgroundJobClient jobs, TimeProvider clock)
{
    /// <summary>Every book that may go into the app, and every book that was picked for it before.</summary>
    public async Task<List<KidsShelfBook>> ShelfAsync(CancellationToken cancellationToken = default)
    {
        var titles = await db.Titles.AsNoTracking().ToListAsync(cancellationToken);
        var picked = titles.Select(t => t.BookId).ToList();
        var books = await Books().Where(b => picked.Contains(b.Id) || (BookStatusRules.Finished.Contains(b.Status) && !b.CreatedBy.StartsWith(PictureTest.Marker)))
            .OrderByDescending(b => b.StatusChangedAt).ToListAsync(cancellationToken);
        var releases = (await db.Releases.AsNoTracking().OrderByDescending(r => r.Number).ToListAsync(cancellationToken)).ToLookup(r => r.TitleId);
        return [.. from book in books
            let title = titles.FirstOrDefault(t => t.BookId == book.Id)
            let why = ReleaseRules.WhyNot(book)
            where title is not null || why is null
            select new KidsShelfBook(book, why, title, title is null ? [] : [.. releases[title.Id]])];
    }

    public async Task<KidsShelfBook?> FindAsync(Guid bookId, CancellationToken cancellationToken = default)
    {
        var book = await Books().FirstOrDefaultAsync(b => b.Id == bookId, cancellationToken);
        var title = await db.Titles.AsNoTracking().FirstOrDefaultAsync(t => t.BookId == bookId, cancellationToken);
        return book is null ? null : new KidsShelfBook(book, ReleaseRules.WhyNot(book), title,
            title is null ? [] : await db.Releases.AsNoTracking().Where(r => r.TitleId == title.Id).OrderByDescending(r => r.Number).ToListAsync(cancellationToken));
    }

    /// <summary>Picks a book for the app. Nothing shows in the app yet. Picking it twice finds the same title.</summary>
    public async Task<KidsTitle> AddAsync(Guid bookId, string by, CancellationToken cancellationToken = default)
    {
        if (await db.Titles.FirstOrDefaultAsync(t => t.BookId == bookId, cancellationToken) is { } before)
        {
            return before;
        }

        var book = await AllowedAsync(bookId, cancellationToken);
        var title = Draft(book);
        (title.AddedAt, title.AddedBy) = (clock.GetUtcNow(), by);
        db.Titles.Add(title);
        await db.SaveChangesAsync(cancellationToken);
        return title;
    }

    /// <summary>What the app would say about this book, filled in from the book. Nothing is saved.</summary>
    public static KidsTitle Draft(Book book)
    {
        var (from, to) = ReleaseRules.Ages(book.AgeRange)!.Value;
        return new KidsTitle
        {
            BookId = book.Id, OriginalBookId = book.EditionOfId ?? book.Id, Kind = ReleaseRules.KindOf(book.Type)!.Value, Name = Short(book.Title, KidsTitle.MaxName), Blurb = BlurbOf(book), AgeFrom = from, AgeTo = to,
        };
    }

    /// <summary>Saves the details and has a new copy made. What is in the app stays as it is until the owner publishes the new copy.</summary>
    public async Task PrepareAsync(Guid titleId, string name, string blurb, int ageFrom, int ageTo, string by, CancellationToken cancellationToken = default)
    {
        var title = await TitleAsync(titleId, cancellationToken);
        await AllowedAsync(title.BookId, cancellationToken);
        (name, blurb) = (name.Trim(), blurb.Trim());
        if (name.Length is 0 or > KidsTitle.MaxName)
        {
            throw new KidsRuleException($"Give the book a name of at most {KidsTitle.MaxName} letters.");
        }

        if (blurb.Length > KidsTitle.MaxBlurb)
        {
            throw new KidsRuleException($"The text about the book may have at most {KidsTitle.MaxBlurb} letters.");
        }

        if (ageFrom < 0 || ageTo < ageFrom || ageTo > 18)
        {
            throw new KidsRuleException("The ages go from the younger to the older one, 18 at most.");
        }

        // The database keeps millionths of a second, and the job compares.
        var now = clock.GetUtcNow();
        now = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
        (title.Name, title.Blurb, title.AgeFrom, title.AgeTo, title.PreparingSince, title.Problem) = (name, blurb, ageFrom, ageTo, now, null);
        await db.SaveChangesAsync(cancellationToken);
        jobs.Enqueue<KidsJobs>(KidsJobs.Queue, j => j.Prepare(title.Id, now, by, CancellationToken.None));
    }

    /// <summary>What the owner added to the pages of this book, by page.</summary>
    public async Task<Dictionary<int, PageExtras>> ExtrasAsync(Guid titleId, CancellationToken cancellationToken = default) =>
        await db.PageExtras.AsNoTracking().Where(e => e.TitleId == titleId).ToDictionaryAsync(e => e.PageNumber, cancellationToken);

    /// <summary>Saves what the owner adds to one page. Children see it after the next copy is published.</summary>
    public async Task SaveExtrasAsync(Guid titleId, int page, PageLayout layout, PageMotion motion, IReadOnlyList<KidsSpot> spots, CancellationToken cancellationToken = default)
    {
        var title = await TitleAsync(titleId, cancellationToken);
        var pages = (await AllowedAsync(title.BookId, cancellationToken)).CurrentVersion!.Pages.Count;
        if (page < 1 || page > pages)
        {
            throw new KidsRuleException("This book doesn't have such a page any more.");
        }

        if (SpotRules.WhyNot(spots, page, pages) is { } why)
        {
            throw new KidsRuleException(why);
        }

        var extras = await db.PageExtras.FirstOrDefaultAsync(e => e.TitleId == titleId && e.PageNumber == page, cancellationToken);
        if (extras is null)
        {
            db.PageExtras.Add(extras = new PageExtras { TitleId = titleId, PageNumber = page });
        }

        (extras.Layout, extras.Motion, extras.SpotsJson) = (layout, motion, JsonSerializer.Serialize(spots.Select(SpotRules.Tidy), ShopJson.Options));
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>The owner looked at this copy and wants it in the app. It takes the place of the one that is there.</summary>
    public async Task PublishAsync(Guid releaseId, bool notInKdpSelect, string by, CancellationToken cancellationToken = default)
    {
        if (!notInKdpSelect)
        {
            throw new KidsRuleException("Please confirm first that this book isn't in KDP Select.");
        }

        var titleId = await db.Releases.Where(r => r.Id == releaseId).Select(r => (Guid?)r.TitleId).FirstOrDefaultAsync(cancellationToken) ?? throw new KidsRuleException("This copy is gone. A newer one was made.");
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var title = await LockAsync(titleId, cancellationToken);
        await AllowedAsync(title.BookId, cancellationToken);
        var release = await db.Releases.AsNoTracking().FirstOrDefaultAsync(r => r.Id == releaseId, cancellationToken) ?? throw new KidsRuleException("This copy is gone. A newer one was made.");
        if (release.State == ReleaseState.Published)
        {
            return;
        }

        if (!ReleaseRules.CanMove(release.State, ReleaseState.Published))
        {
            throw new KidsRuleException("A newer copy took the place of this one.");
        }

        var now = clock.GetUtcNow();
        await db.Releases.Where(r => r.TitleId == titleId && r.Id != releaseId && (r.State == ReleaseState.Published || r.State == ReleaseState.Withdrawn)).ExecuteUpdateAsync(r => r.SetProperty(x => x.State, ReleaseState.Replaced), cancellationToken);
        await db.Releases.Where(r => r.Id == releaseId).ExecuteUpdateAsync(r => r.SetProperty(x => x.State, ReleaseState.Published).SetProperty(x => x.PublishedAt, now).SetProperty(x => x.PublishedBy, by)
            .SetProperty(x => x.WithdrawnAt, (DateTimeOffset?)null).SetProperty(x => x.WithdrawnBy, (string?)null).SetProperty(x => x.WithdrawnWhy, (string?)null), cancellationToken);
        (title.NotInKdpSelectAt, title.NotInKdpSelectBy) = (now, by);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>Takes the book out of the app at once. Says whether it was in.</summary>
    public async Task<bool> TakeOutAsync(Guid titleId, string why, string by, CancellationToken cancellationToken = default) =>
        await db.Releases.Where(r => r.TitleId == titleId && r.State == ReleaseState.Published).ExecuteUpdateAsync(r => r.SetProperty(x => x.State, ReleaseState.Withdrawn)
            .SetProperty(x => x.WithdrawnAt, clock.GetUtcNow()).SetProperty(x => x.WithdrawnBy, by).SetProperty(x => x.WithdrawnWhy, Short(why, 300)), cancellationToken) > 0;

    public async Task FeatureAsync(Guid titleId, bool featured, CancellationToken cancellationToken = default) =>
        await db.Titles.Where(t => t.Id == titleId).ExecuteUpdateAsync(t => t.SetProperty(x => x.Featured, featured), cancellationToken);

    /// <summary>Takes books out of the app that left Gate 3: turned down by a store, retired or gone. The owner gets an alert.</summary>
    public async Task WatchAsync(CancellationToken cancellationToken = default)
    {
        foreach (var title in await db.Titles.AsNoTracking().Where(t => db.Releases.Any(r => r.TitleId == t.Id && r.State == ReleaseState.Published)).ToListAsync(cancellationToken))
        {
            var book = await Books().FirstOrDefaultAsync(b => b.Id == title.BookId, cancellationToken);
            if (book is { ArchivedAt: null, UpdatesFinishedBook: true })
            {
                continue; // Open for an update: the app keeps its fixed copy of the version that passed all three gates.
            }

            if (ReleaseRules.WhyNot(book) is { } why && await TakeOutAsync(title.Id, why, "Book Studio", cancellationToken))
            {
                studio.Alerts.Add(new Alert { Level = AlertLevel.Warning, BookId = book?.Id, At = clock.GetUtcNow(), Message = $"“{title.Name}” was taken out of the kids' app. {why}" });
                await studio.SaveChangesAsync(cancellationToken);
            }
        }
    }

    private IQueryable<Book> Books() => studio.Books.AsNoTracking().Include(b => b.Approvals).Include(b => b.Listings).Include(b => b.Versions).ThenInclude(v => v.Pages).ThenInclude(p => p.Image).AsSplitQuery();

    private async Task<Book> AllowedAsync(Guid bookId, CancellationToken cancellationToken)
    {
        var book = await Books().FirstOrDefaultAsync(b => b.Id == bookId, cancellationToken);
        return ReleaseRules.WhyNot(book) is { } why ? throw new KidsRuleException(why) : book!;
    }

    private async Task<KidsTitle> TitleAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Titles.FirstOrDefaultAsync(t => t.Id == id, cancellationToken) ?? throw new KidsRuleException("This book isn't picked for the app.");

    private async Task<KidsTitle> LockAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Titles.FromSql($"SELECT * FROM kids.\"Titles\" WHERE \"Id\" = {id} FOR UPDATE").FirstOrDefaultAsync(cancellationToken) ?? throw new KidsRuleException("This book isn't picked for the app.");

    /// <summary>A first text about the book, for the owner to change: the first paragraph of what the stores say.</summary>
    private static string BlurbOf(Book book)
    {
        var text = book.Listings.Select(l => l.Description).FirstOrDefault(d => !string.IsNullOrWhiteSpace(d)) ?? book.Subtitle ?? "";
        text = WebUtility.HtmlDecode(Tags().Replace(text.Replace("</p>", "\n", StringComparison.OrdinalIgnoreCase).Replace("<br>", "\n", StringComparison.OrdinalIgnoreCase), ""));
        return Short(text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "", KidsTitle.MaxBlurb);
    }

    private static string Short(string text, int length) => text.Length <= length ? text : text[..(length - 1)] + "…";

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tags();
}
