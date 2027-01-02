using System.Security.Cryptography;
using System.Text.Json;
using BookStudio.Core.Books;
using BookStudio.Core.Comics;
using BookStudio.Core.Common;
using BookStudio.Core.Kids;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Imaging;
using BookStudio.Infrastructure.Layout;
using BookStudio.Infrastructure.Shop;
using BookStudio.Infrastructure.Stories;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Kids;

/// <summary>Makes the fixed copy of a book for the kids' app: its words, and its pictures in sizes for phones. It runs in
/// the worker, one book at a time. Book Studio's own tables and files are only read.</summary>
public sealed class ReleaseBuilder(KidsDbContext db, BookStudioDbContext studio, IFileStore files, StoryGenerator stories, VoiceService voices, TimeProvider clock)
{
    private const string Picture = "image/webp", Drawing = "image/png";
    private const int SmallPage = 1080, LargePage = 1600, SmallCover = 400, LargeCover = 1080, ComicDpi = 150;

    public static string PathOf(string hash, string type = Picture) => $"kids/files/{hash[..2]}/{hash}.{AudioRules.Extension(type)}";

    public static bool IsHash(string text) => text.Length == 64 && text.All(c => char.IsAsciiDigit(c) || c is >= 'a' and <= 'f');

    /// <summary>Makes the next copy. <paramref name="asked"/> is when the owner asked; a job that runs again after it
    /// finished, or after the owner asked once more, does nothing.</summary>
    public async Task BuildAsync(Guid titleId, DateTimeOffset asked, string by, CancellationToken cancellationToken = default)
    {
        var title = await db.Titles.AsNoTracking().FirstOrDefaultAsync(t => t.Id == titleId, cancellationToken);
        if (title?.PreparingSince != asked)
        {
            return;
        }

        var book = await studio.Books.AsNoTracking().Include(b => b.Approvals).Include(b => b.Listings)
            .Include(b => b.Versions).ThenInclude(v => v.Pages).ThenInclude(p => p.Image)
            .Include(b => b.Versions).ThenInclude(v => v.StoryParts)
            .AsSplitQuery().FirstOrDefaultAsync(b => b.Id == title.BookId, cancellationToken);
        if (ReleaseRules.WhyNot(book) is { } why)
        {
            throw new KidsRuleException(why);
        }

        var version = book!.CurrentVersion!;
        var made = new Dictionary<string, (int Bytes, string Type)>();
        var pages = new List<KidsPage>();
        int? story = null;
        var extras = await db.PageExtras.AsNoTracking().Where(e => e.TitleId == titleId).ToDictionaryAsync(e => e.PageNumber, cancellationToken);
        foreach (var page in version.Pages.OrderBy(p => p.Number))
        {
            var (words, picture) = await PageAsync(book, page, cancellationToken);
            string? heading = null;
            if (title.Kind == TitleKind.Colouring)
            {
                heading = Clean(page.Name);
            }
            else if (page.StoryNumber != story)
            {
                story = page.StoryNumber;
                heading = Clean(version.StoryParts.FirstOrDefault(p => p.Number == story)?.Title);
            }

            pages.Add(WithExtras(new KidsPage(pages.Count + 1, heading, words, await PictureAsync(picture, SmallPage, LargePage, made, cancellationToken)), extras.GetValueOrDefault(pages.Count + 1), version.Pages.Count) with { Drawing = title.Kind == TitleKind.Colouring ? await DrawingAsync(picture, made, cancellationToken) : null });
        }

        if (pages.Count == 0)
        {
            throw new KidsRuleException("This book has no pages yet.");
        }

        var front = BookFiles.FrontCover(book.Id, version.Number);
        if (!files.Exists(front))
        {
            throw new KidsRuleException("The front cover picture of this book is missing.");
        }

        var cover = await PictureAsync(await files.ReadAsync(front, cancellationToken), SmallCover, LargeCover, made, cancellationToken);
        var ai = Clean(book.Listings.Select(l => l.AiDisclosure.Statement).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s))) ?? "Made with the help of AI and checked by a person.";
        var (read, music) = await SoundAsync(title, pages, made, cancellationToken);
        var json = JsonSerializer.Serialize(new ReleaseContent(ai, cover, pages, made.Values.Sum(f => (long)f.Bytes), read.Count == 0 ? null : read, music), ShopJson.Options);
        var release = new Release
        {
            TitleId = title.Id, BookVersionNumber = version.Number, Kind = title.Kind, Name = title.Name, Blurb = title.Blurb, Language = book.Language, AgeFrom = title.AgeFrom, AgeTo = title.AgeTo,
            HasVoice = read.Count > 0, Cover = cover.Small, ContentJson = json, PreparedAt = clock.GetUtcNow(), PreparedBy = by,
        };
        release.ContentHash = Hash(System.Text.Encoding.UTF8.GetBytes($"{release.Name}\n{release.Blurb}\n{release.Language}\n{release.AgeFrom}-{release.AgeTo}\n{json}"));
        await SaveAsync(release, asked, made, cancellationToken);
    }

    private static KidsPage WithExtras(KidsPage page, PageExtras? extras, int pages)
    {
        if (extras is null)
        {
            return page;
        }

        var spots = JsonSerializer.Deserialize<List<KidsSpot>>(extras.SpotsJson, ShopJson.Options)!;
        return SpotRules.WhyNot(spots, page.Number, pages) is { } why ? throw new KidsRuleException($"Page {page.Number}: {why}")
            : page with
            {
                Layout = extras.Layout == PageLayout.Normal ? null : extras.Layout.ToString(),
                Motion = extras.Motion == PageMotion.None ? null : extras.Motion.ToString(),
                Spots = spots.Count == 0 ? null : spots,
            };
    }

    /// <summary>The voices that read every page as it is now, and the music.</summary>
    private async Task<(List<KidsNarration> Voices, string? Music)> SoundAsync(KidsTitle title, List<KidsPage> pages, Dictionary<string, (int Bytes, string Type)> made, CancellationToken cancellationToken)
    {
        var read = new List<KidsNarration>();
        foreach (var state in (await voices.VoicesAsync(title.Id, pages, cancellationToken)).Where(v => v.IsWhole && v.Clips.Count > 0))
        {
            var clips = state.Clips.Values.Where(c => c.PageNumber <= pages.Count && AudioRules.Words(pages[c.PageNumber - 1]).Length > 0).OrderBy(c => c.PageNumber).ToList();
            foreach (var clip in clips)
            {
                made[clip.Hash] = (clip.Bytes, clip.Type);
            }

            read.Add(new KidsNarration(state.Voice.Id, state.Voice.Name, state.Voice.Ai, [.. clips.Select(c => new KidsClip(c.PageNumber, c.Hash, c.Ms))]));
        }

        if (read.Count == 0 || await db.Sounds.AsNoTracking().FirstOrDefaultAsync(s => s.Id == title.MusicId, cancellationToken) is not { } sound)
        {
            return (read, null);
        }

        made[sound.Hash] = (sound.Bytes, sound.Type);
        return (read, sound.Hash);
    }

    private async Task SaveAsync(Release release, DateTimeOffset asked, Dictionary<string, (int Bytes, string Type)> made, CancellationToken cancellationToken)
    {
        Dictionary<string, string> unused = [];
        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            // Whoever sets the mark back to "not preparing" may save: the owner can't have asked again in between.
            if (await db.Titles.Where(t => t.Id == release.TitleId && t.PreparingSince == asked).ExecuteUpdateAsync(t => t.SetProperty(x => x.PreparingSince, (DateTimeOffset?)null).SetProperty(x => x.Problem, (string?)null), cancellationToken) == 0)
            {
                return;
            }

            // A copy nobody published makes room for the new one.
            var old = db.Releases.Where(r => r.TitleId == release.TitleId && r.State == ReleaseState.InReview);
            unused = (await db.ReleaseFiles.Where(f => (f.Type == Picture || f.Type == Drawing) && old.Any(r => r.Id == f.ReleaseId)).Select(f => new { f.Hash, f.Type }).ToListAsync(cancellationToken)).ToDictionary(f => f.Hash, f => f.Type);
            await old.ExecuteDeleteAsync(cancellationToken);
            release.Number = (await db.Releases.Where(r => r.TitleId == release.TitleId).MaxAsync(r => (int?)r.Number, cancellationToken) ?? 0) + 1;
            db.Releases.Add(release);
            await db.SaveChangesAsync(cancellationToken);
            db.ReleaseFiles.AddRange(made.Select(m => new ReleaseFile { ReleaseId = release.Id, Hash = m.Key, Bytes = m.Value.Bytes, Type = m.Value.Type }));
            await db.SaveChangesAsync(cancellationToken);
            var gone = unused.Keys.ToList();
            (await db.ReleaseFiles.Where(f => gone.Contains(f.Hash)).Select(f => f.Hash).ToListAsync(cancellationToken)).ForEach(hash => unused.Remove(hash));
            await transaction.CommitAsync(cancellationToken);
        }

        foreach (var (hash, type) in unused)
        {
            files.Delete(PathOf(hash, type));
        }
    }

    private async Task<(string Words, byte[] Picture)> PageAsync(Book book, Page page, CancellationToken cancellationToken)
    {
        if (page.Image is not { } image || !files.Exists(image.FilePath))
        {
            throw new KidsRuleException($"The picture of page {page.Number} is missing.");
        }

        if (book.Type == BookType.Comic)
        {
            // The app letters the bubbles into the picture, as in the printed comic. The words go along for reading aloud.
            var spec = ComicPageSpec.Parse(page.Text) ?? throw new KidsRuleException($"The comic page {page.Number} can't be read.");
            var (sheet, _) = ComicSvg.Page(new ComicLayoutPage(spec, await stories.ComicPanelsAsync(page, spec, cancellationToken)));
            return (spec.PlainText(), ComicSvg.Preview(sheet, ComicDpi));
        }

        return ((BookTypes.IsStory(book.Type) ? page.Text : page.Fact ?? "").Trim(), await files.ReadAsync(image.FilePath, cancellationToken));
    }

    private async Task<KidsPicture> PictureAsync(byte[] picture, int small, int large, Dictionary<string, (int Bytes, string Type)> made, CancellationToken cancellationToken)
    {
        var (width, height) = ColourPicture.Size(picture);
        var scale = Math.Min(1, large / (float)Math.Max(width, height));
        return new KidsPicture(await KeepAsync(WebPicture.From(picture, small), Picture, made, cancellationToken), await KeepAsync(WebPicture.From(picture, large), Picture, made, cancellationToken), (int)MathF.Round(width * scale), (int)MathF.Round(height * scale));
    }

    /// <summary>A page to colour, without losing anything: each dot of the map counts.</summary>
    private async Task<KidsDrawing> DrawingAsync(byte[] picture, Dictionary<string, (int Bytes, string Type)> made, CancellationToken cancellationToken)
    {
        var map = AreaMap.Of(picture);
        return new KidsDrawing(await KeepAsync(map.LinesPng(), Drawing, made, cancellationToken), await KeepAsync(map.MapPng(), Drawing, made, cancellationToken), map.Lines.Width, map.Lines.Height, map.Areas, (int)Math.Round(map.Largest * 100));
    }

    private async Task<string> KeepAsync(byte[] file, string type, Dictionary<string, (int Bytes, string Type)> made, CancellationToken cancellationToken)
    {
        var hash = Hash(file);
        if (made.TryAdd(hash, (file.Length, type)) && !files.Exists(PathOf(hash, type)))
        {
            await files.SaveAsync(PathOf(hash, type), file, cancellationToken);
        }

        return hash;
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static string Hash(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content));
}
