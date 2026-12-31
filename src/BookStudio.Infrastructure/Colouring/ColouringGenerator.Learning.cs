using System.Text.Json.Nodes;
using BookStudio.Core.Activities;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Money;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Imaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BookStudio.Infrastructure.Colouring;

/// <summary>Learning books (Phase 55): letters, numbers and first words to trace. The app plans and draws every page. The AI suggests the
/// words before Gate 1 and draws the small pictures after it, twelve on a sheet.</summary>
public sealed partial class ColouringGenerator
{
    private const string SheetView = "sheet-";
    private const string PictureView = "picture-";

    /// <summary>What the check of a sheet says about one of its pictures, from best to worst.</summary>
    internal enum SmallPictureState
    {
        Good,
        Unanswered,
        Wrong,
        Unsafe,
    }

    /// <summary>One small picture of a learning book: its place in the word list, and the sheet or single picture it comes from.</summary>
    internal sealed record SmallPicture(int Place, string Word, Asset Asset, GreyBitmap Picture, SmallPictureState State);

    /// <summary>The sheets and pictures already cut in this run: a book has about 100 pages, and each one needs them.</summary>
    private readonly Dictionary<Guid, IReadOnlyList<GreyBitmap>> cutPictures = [];

    /// <summary>Gate 1 for a learning book: one text call for the words, then the app makes the page list. A word that breaks a rule is replaced
    /// by one of the app's own.</summary>
    private async Task PlanLearningBookAsync(Book book, string? note, CancellationToken cancellationToken)
    {
        var parts = LearningRules.Parts(book.StoryKind);
        var brandHeroes = (await defaults.GetAsync(cancellationToken)).HeroesFor(book);
        var template = await prompts.GetAsync("learning.page-list", book, cancellationToken);
        var values = new Dictionary<string, string>
        {
            ["theme"] = book.Theme,
            ["idea"] = book.Idea + (string.IsNullOrWhiteSpace(note) ? "" : $" Owner's note for this try: {note}"),
            ["ageRange"] = book.AgeRange,
            ["Parts"] = string.Join(", ", MadeBook.Choices(book.StoryKind)),
            ["count"] = LearningRules.Pictures(parts).ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["Places"] = LearningRules.WordPlan(parts),
        };
        var result = await ai.PromptJsonAsync(book.Id, "learning book words", template, values, cancellationToken: cancellationToken);
        var node = JsonNode.Parse(result.Text) as JsonObject ?? throw new System.Text.Json.JsonException("Empty learning book plan.");
        static string? Str(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s) ? s.Trim() : null;
        // An empty word keeps its place, so the words after it stay with their letters.
        var suggested = (node["words"] as JsonArray ?? []).Select(n => Str(n) ?? "").ToList();
        var words = LearningRules.Words(parts, suggested, w => safety.Check(w).Count == 0);
        // The words that are used, in their places: the picture sheets are drawn from them.
        node["stickers"] = new JsonArray([.. words.Select(w => (JsonNode)w)]);

        if (string.IsNullOrWhiteSpace(book.Title) && Str(node["title"]) is { } title)
        {
            book.Title = Truncate(title, 200);
        }

        if (string.IsNullOrWhiteSpace(book.Subtitle) && Str(node["subtitle"]) is { } subtitle)
        {
            book.Subtitle = Truncate(subtitle, 200);
        }

        var pages = LearningRules.Plan(parts, words, Math.Abs(book.Id.GetHashCode() % 100_000) + book.Versions.Count);
        var helps = (node["helps"] as JsonArray ?? []).Select(Str).OfType<string>().Where(h => h.Length <= 80).Take(6).ToList();
        var blurb = Str(node["blurb"]);
        var bible = await VisualBibleForAsync(book, new PlannedBook(book.Title, book.Subtitle, null, blurb, [.. words.Select(w => new PlannedPage(w, null, null, null))]), brandHeroes, note, cancellationToken);
        var version = new BookVersion
        {
            BookId = book.Id,
            Number = (book.Versions.Count == 0 ? 0 : book.Versions.Max(v => v.Number)) + 1,
            VisualBibleJson = bible.ToJson(),
            Notes = string.IsNullOrWhiteSpace(note) ? "Page list for Gate 1" : $"New page list: {note}",
            ManuscriptJson = node.ToJsonString(),
            Hero = brandHeroes.Length > 0 ? Truncate(brandHeroes, BookVersion.MaxHeroLength) : null,
            HelpsKids = helps.Count == 0 ? null : Truncate(string.Join('\n', helps), BookVersion.MaxHelpsKidsLength),
            BackCoverText = blurb is null ? null : Truncate(blurb, 1000),
            Pages = pages.Select((p, i) => new Page
            {
                Number = i + 1,
                Subject = LearningRules.Subject(p, i + 1),
                Name = p.Name,
                Fact = p.Instruction,
                WithHeroes = false,
                Text = p.Spec.ToJson(),
            }).ToList(),
        };
        book.PageCount = pages.Count;
        db.BookVersions.Add(version);
        book.Versions.Add(version);
        ApplySubjectChecks(version);
        book.StatusNote = null;
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Draws the sheets of small pictures a learning book needs, and has each picture checked against its word. A sheet with a wrong
    /// picture is drawn once more, and each word then gets the better of its two pictures.</summary>
    private async Task EnsureLearningSheetsAsync(Book book, BookVersion version, CancellationToken cancellationToken)
    {
        var words = StickerNames(version);
        var sheets = words.Chunk(ActivityRules.Stickers).ToList();
        for (var s = 0; s < sheets.Count; s++)
        {
            var view = $"{SheetView}{s + 1}";
            if (await db.Assets.AnyAsync(a => a.BookId == book.Id && a.Kind == AssetKind.StickerSheet && a.View == view, cancellationToken))
            {
                continue;
            }

            book.StatusNote = $"Drawing the small pictures, sheet {s + 1} of {sheets.Count}";
            await db.SaveChangesAsync(cancellationToken);
            for (var attempt = 0; attempt < 2; attempt++)
            {
                var sheet = await DrawSmallPicturesAsync(book, version, "activity.sticker-sheet", sheets[s], view,
                    attempt == 0 ? "" : "Keep every picture simple, clearly separate and easy to recognise.", attempt == 0 ? AssetOrigins.First : AssetOrigins.Automatic, cancellationToken);
                if (Enumerable.Range(1, sheets[s].Length).All(n => StateOf(sheet, n) <= SmallPictureState.Unanswered))
                {
                    break;
                }
            }
        }

        var wrong = (await SmallPicturesAsync(book, cancellationToken)).Where(p => p.State >= SmallPictureState.Wrong).ToList();
        if (wrong.Count > 0)
        {
            db.Alerts.Add(new Alert
            {
                Level = AlertLevel.Warning,
                BookId = book.Id,
                At = clock.GetUtcNow(),
                Message = Truncate($"Some small pictures in \"{book.Title}\" may not show their word: {string.Join(", ", wrong.Select(p => p.Word))}. Their pages are flagged at Gate 2.", 500),
            });
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>One paid picture with one or twelve small pictures on it, and one paid check of them all.</summary>
    private async Task<Asset> DrawSmallPicturesAsync(Book book, BookVersion version, string promptKey, IReadOnlyList<string> words, string view, string note, string origin, CancellationToken cancellationToken)
    {
        var sheet = words.Count > 1;
        var list = string.Join(", ", words.Select((w, i) => $"{i + 1} {w}"));
        var template = await prompts.GetAsync(promptKey, book, cancellationToken);
        var prompt = template.Render(new Dictionary<string, string>
        {
            ["ageRange"] = book.AgeRange,
            ["stickers"] = list,
            ["word"] = words[0],
            ["HeroStickers"] = "",
            ["VisualBible"] = version.VisualBible?.WithoutCharacters().PromptText(forCover: false) ?? "",
            ["note"] = sheet || note.Length == 0 ? "" : $"Change from the last try: {note}",
        }).Trim() + (sheet && note.Length > 0 ? " " + note : "");
        var request = new ImageRequest(template.Key, prompt, sheet ? StickerSheetWidth : StickerSheetHeight, StickerSheetHeight, ImageQuality.Medium);
        var result = await ai.ImageAsync(book.Id, (sheet ? "learning picture sheet" : $"learning picture {words[0]}") + CostReport.RedrawMark(origin), request, cancellationToken);
        var picture = GreyBitmap.FromImageBytes(result.Png);
        picture.Threshold(170);
        var asset = await SaveSmallPicturesAsync(book, view, origin, result.Png, picture, new Asset
        {
            Prompt = request.Prompt,
            PromptKey = template.Key,
            PromptVersion = template.Version,
            Model = result.Model,
            Seed = result.Seed,
            GenerationJson = PictureRecord.From(request, result, note.Length == 0 ? null : note).ToJson(),
        }, cancellationToken);

        // Safety, originality and the right thing for each word, like every picture before Gate 2 (hard rule 5).
        var check = await prompts.GetAsync("learning.sheet-check", book, cancellationToken);
        var question = check.Render(new Dictionary<string, string> { ["ageRange"] = book.AgeRange, ["pictures"] = list }).Trim();
        var small = sheet ? picture : picture.Resize(picture.Width / 2, picture.Height / 2);
        var vision = await ai.VisionAsync(book.Id, sheet ? "learning sheet check" : "learning picture check",
            new VisionRequest(check.Key, question, small.ToPng(100), Issues: [.. words.Select((_, i) => $"{PictureView}{i + 1}"), PictureIssues.Safety]), cancellationToken);
        asset.CheckPassed = vision.Passed;
        asset.CheckNotes = Truncate(vision.Notes, 300);
        asset.CheckIssues = vision is { Passed: false, Issues.Count: > 0 } ? string.Join(',', vision.Issues) : null;
        await db.SaveChangesAsync(cancellationToken);
        return asset;
    }

    private async Task<Asset> SaveSmallPicturesAsync(Book book, string view, string origin, byte[] raw, GreyBitmap picture, Asset asset, CancellationToken cancellationToken)
    {
        asset.BookId = book.Id;
        asset.Kind = AssetKind.StickerSheet;
        asset.View = view;
        asset.Origin = origin;
        asset.Width = picture.Width;
        asset.Height = picture.Height;
        asset.Dpi = PrintSpec.Dpi;
        asset.CreatedAt = clock.GetUtcNow();
        await files.SaveAsync(BookFiles.Raw(book.Id, asset.Id), raw, cancellationToken);
        asset.FilePath = BookFiles.Page(book.Id, asset.Id);
        await files.SaveAsync(asset.FilePath, picture.ToPng(PrintSpec.Dpi), cancellationToken);
        db.Assets.Add(asset);
        await db.SaveChangesAsync(cancellationToken);
        return asset;
    }

    /// <summary>The verdict on picture <paramref name="number"/> (from 1) of a sheet, or on a single picture (number 1).</summary>
    internal static SmallPictureState StateOf(Asset asset, int number)
    {
        if (asset.CheckPassed != false)
        {
            return SmallPictureState.Good;
        }

        if (asset.CheckNotes == PageCheck.NoAnswer)
        {
            return SmallPictureState.Unanswered;
        }

        var issues = (asset.CheckIssues ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var named = issues.Where(i => i.StartsWith(PictureView, StringComparison.Ordinal)).ToList();
        // A failed check that names no picture may mean any of them.
        return named.Count > 0 && !named.Contains($"{PictureView}{number}") ? SmallPictureState.Good
            : PictureIssues.MayBeUnsafe(asset.CheckIssues) ? SmallPictureState.Unsafe
            : SmallPictureState.Wrong;
    }

    private static int NumberOn(Asset asset, int place) =>
        asset.View?.StartsWith(SheetView, StringComparison.Ordinal) == true ? place % ActivityRules.Stickers + 1 : 1;

    /// <summary>The small picture for every word: the newest one the owner asked for or uploaded, or the best one of its sheets.</summary>
    internal async Task<IReadOnlyList<SmallPicture>> SmallPicturesAsync(Book book, CancellationToken cancellationToken)
    {
        var words = book.CurrentVersion is { } version ? StickerNames(version) : [];
        var assets = (await db.Assets.Where(a => a.BookId == book.Id && a.Kind == AssetKind.StickerSheet).ToListAsync(cancellationToken))
            .Where(a => files.Exists(a.FilePath)).OrderByDescending(a => a.CreatedAt).ToList();
        var pictures = new List<SmallPicture>();
        for (var place = 0; place < words.Count; place++)
        {
            var asset = assets.FirstOrDefault(a => a.View == $"{PictureView}{place + 1}")
                ?? assets.Where(a => a.View == $"{SheetView}{place / ActivityRules.Stickers + 1}").OrderBy(a => StateOf(a, NumberOn(a, place))).FirstOrDefault();
            if (asset is null)
            {
                // The places after a missing sheet would be wrong, so their pages say that a picture is missing.
                break;
            }

            if (!cutPictures.TryGetValue(asset.Id, out var cut))
            {
                var whole = GreyBitmap.FromImageBytes(await files.ReadAsync(asset.FilePath, cancellationToken));
                cutPictures[asset.Id] = cut = asset.View!.StartsWith(SheetView, StringComparison.Ordinal) ? StickerSheet.Cut(whole) : [StickerSheet.Trim(whole)];
            }

            var number = NumberOn(asset, place);
            pictures.Add(new SmallPicture(place, words[place], asset, cut[number - 1], StateOf(asset, number)));
        }

        return pictures;
    }

    /// <summary>What a page of a learning book is built with. A page with fixed pictures notes which ones it got; the others (warm-up and counting
    /// pages) take any picture except an unsafe one.</summary>
    private async Task<(IReadOnlyList<GreyBitmap> Stickers, ActivitySpec Spec)> LearningStickersAsync(Book book, ActivitySpec spec, CancellationToken cancellationToken)
    {
        var pictures = await SmallPicturesAsync(book, cancellationToken);
        return spec.Pictures is { } places
            ? ([.. pictures.Select(p => p.Picture)], spec with { PictureAssetIds = [.. places.Where(p => p < pictures.Count).Select(p => pictures[p].Asset.Id)] })
            : ([.. pictures.Where(p => p.State != SmallPictureState.Unsafe).Select(p => p.Picture)], spec);
    }

    /// <summary>The check of the small pictures on one page, from the checks of their sheets: nothing is paid for here.</summary>
    private async Task<PageCheck?> SmallPictureCheckAsync(Book book, ActivitySpec spec, CancellationToken cancellationToken)
    {
        if (spec is not { Pictures: { Count: > 0 } places, PictureAssetIds: { } ids } || places.Count != ids.Count)
        {
            return null;
        }

        var words = StickerNames(book.CurrentVersion!);
        var assets = await db.Assets.Where(a => ids.Contains(a.Id)).ToDictionaryAsync(a => a.Id, cancellationToken);
        var pictures = places.Select((place, i) => (Word: words.ElementAtOrDefault(place) ?? "?", Asset: assets.GetValueOrDefault(ids[i]), Place: place))
            .Where(p => p.Asset is not null).Select(p => (p.Word, p.Asset!.CheckNotes, State: StateOf(p.Asset, NumberOn(p.Asset, p.Place)))).ToList();
        var worst = pictures.Count == 0 ? SmallPictureState.Good : pictures.Max(p => p.State);
        var named = pictures.Where(p => p.State == worst).ToList();
        return worst switch
        {
            SmallPictureState.Good => new PageCheck { Name = PageCheck.Vision, Passed = true, Detail = "Each small picture shows its word" },
            SmallPictureState.Unanswered => new PageCheck { Name = PageCheck.Vision, Passed = false, Detail = PageCheck.NoAnswer },
            _ => new PageCheck
            {
                Name = PageCheck.Vision,
                Passed = false,
                Detail = Truncate($"Look at the picture for {string.Join(" and ", named.Select(p => $"\"{p.Word}\""))}: {named[0].CheckNotes}", 300),
                Issues = [worst == SmallPictureState.Unsafe ? PictureIssues.Safety : PictureIssues.Scene],
            },
        };
    }

    /// <summary>The place of the small picture a redraw of this page is about: the word the owner chose, else a picture that failed its check,
    /// else the first one. Null for a page without fixed pictures.</summary>
    private async Task<int?> PictureToRedrawAsync(Book book, Page page, CancellationToken cancellationToken)
    {
        if (ActivitySpec.Parse(page.Text)?.Pictures is not { Count: > 0 } places)
        {
            return null;
        }

        var pictures = (await SmallPicturesAsync(book, cancellationToken)).Where(p => places.Contains(p.Place)).ToList();
        return (pictures.FirstOrDefault(p => p.Word == page.RedoSubject) ?? pictures.FirstOrDefault(p => p.State >= SmallPictureState.Wrong))?.Place ?? places[0];
    }

    /// <summary>Draws one small picture again (paid) and puts it on every page that shows it. Returns the locked pages, which keep the old one.</summary>
    private async Task<IReadOnlyList<int>> RedrawSmallPictureAsync(Book book, BookVersion version, int place, string? note, CancellationToken cancellationToken)
    {
        await DrawSmallPicturesAsync(book, version, "learning.picture", [StickerNames(version)[place]], $"{PictureView}{place + 1}", note?.Trim() ?? "", AssetOrigins.Owner, cancellationToken);
        return await RebuildPagesWithAsync(book, version, place, AssetOrigins.Owner, cancellationToken);
    }

    /// <summary>At Gate 2, the owner's own picture for one word, free of charge. Returns the locked pages, which keep the old one.</summary>
    internal async Task<IReadOnlyList<int>> UseOwnSmallPictureAsync(Book book, BookVersion version, int place, byte[] raw, GreyBitmap cleaned, CancellationToken cancellationToken)
    {
        await SaveSmallPicturesAsync(book, $"{PictureView}{place + 1}", AssetOrigins.Upload, raw, cleaned,
            new Asset { Prompt = $"The owner's own picture for \"{StickerNames(version)[place]}\"", Model = "owner upload" }, cancellationToken);
        return await RebuildPagesWithAsync(book, version, place, AssetOrigins.Upload, cancellationToken);
    }

    private async Task<IReadOnlyList<int>> RebuildPagesWithAsync(Book book, BookVersion version, int place, string origin, CancellationToken cancellationToken)
    {
        var pages = version.Pages.Where(p => p.ImageAssetId is not null && ActivitySpec.Parse(p.Text)?.Pictures?.Contains(place) == true).OrderBy(p => p.Number).ToList();
        foreach (var page in pages.Where(p => !p.Locked))
        {
            var before = page.Checks;
            var words = before.Where(c => SubjectChecks.Contains(c.Name)).ToList();
            await BuildActivityPageAsync(book, page, ActivitySpec.Parse(page.Text)!, null, origin, newSeed: false, cancellationToken);
            page.Checks = [.. words, .. PageCheck.KeepAccepted(before, await CheckActivityPageAsync(book, page, cancellationToken))];
        }

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Put a new small picture on {Count} pages of book {BookId}", pages.Count(p => !p.Locked), book.Id);
        return [.. pages.Where(p => p.Locked).Select(p => p.Number)];
    }

    /// <summary>Names the locked pages that kept their old picture, or null when there are none.</summary>
    internal static string? LockedNote(IReadOnlyCollection<int> pages) => pages.Count == 0 ? null
        : $"{(pages.Count == 1 ? "Page" : "Pages")} {string.Join(", ", pages.Order())} {(pages.Count == 1 ? "is locked and keeps" : "are locked and keep")} the old picture.";
}
