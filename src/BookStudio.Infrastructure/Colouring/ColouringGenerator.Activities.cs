using System.Text.Json.Nodes;
using BookStudio.Core.Activities;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Infrastructure.Activities;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Characters;
using BookStudio.Infrastructure.Imaging;
using BookStudio.Core.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BookStudio.Infrastructure.Colouring;

/// <summary>Activity books (Phase 21): the plan, the sticker sheet, each page built by the app (on an AI drawing
/// for picture activities) and its checks. Everything else (gates, redraws, layout, stores) is the colouring
/// book's.</summary>
public sealed partial class ColouringGenerator
{
    /// <summary>The sticker sheet's size: landscape, so its 4 × 3 cells are close to square.</summary>
    public const int StickerSheetWidth = 1536;
    public const int StickerSheetHeight = 1024;

    /// <summary>Marks a sticker sheet whose first two stickers are the brand's heroes.</summary>
    internal const string HeroStickersView = "heroes";

    /// <summary>How many paid redraws a redo of this page uses: none for an app-made activity page (a new
    /// puzzle is free), one otherwise. On a learning page the redraw is of a small picture, which is paid.</summary>
    internal static int RedoCost(Book book, Page page) =>
        book.Type == BookType.Activity && ActivitySpec.Parse(page.Text) is { } spec && !ActivityRules.NeedsPicture(spec.Kind) && spec.Pictures is null ? 0 : 1;

    /// <summary>Gate 1 for an activity book: the app picks the activity of every page (from Settings, the ages and
    /// the book's language, or the one activity the owner chose), then one text call writes the titles,
    /// instructions, words, stickers and blurb. No picture is drawn before Gate 1.</summary>
    private async Task PlanActivityBookAsync(Book book, string? note, CancellationToken cancellationToken)
    {
        switch (MadeBook.Of(book))
        {
            case MadeBookKind.Learning:
                await PlanLearningBookAsync(book, note, cancellationToken);
                return;
            case MadeBookKind.Puzzles:
                await PlanPuzzleBookAsync(book, note, cancellationToken);
                return;
            case { } kind:
                throw NotReady(kind);
        }

        var settings = await defaults.GetAsync(cancellationToken);
        var brandHeroes = settings.HeroesFor(book);
        var seed = Math.Abs(book.Id.GetHashCode()) + book.Versions.Count;
        var kinds = ActivityRules.Plan(book.PageCount, book.AgeRange, book.Language, settings.ActivitiesOn(), ActivityRules.Parse(book.StoryKind), seed);
        var age = ActivityRules.Age(book.AgeRange);
        var lines = kinds.Select((k, i) => $"{i + 1}: {ActivityRules.Label(k)}{Numbers(k, age)}");

        var template = await prompts.GetAsync("activity.page-list", book, cancellationToken);
        var values = new Dictionary<string, string>
        {
            ["heroes"] = brandHeroes.Length > 0 ? brandHeroes : "none",
            ["theme"] = book.Theme,
            ["idea"] = book.Idea + (string.IsNullOrWhiteSpace(note) ? "" : $" Owner's note for this try: {note}"),
            ["ageRange"] = book.AgeRange,
            ["Language"] = book.Language,
            ["HeroPlan"] = HeroPresenceRules.PlanText(book.HeroPresence, book.PageCount),
            ["Pages"] = string.Join("\n", lines),
        };
        var result = await ai.PromptJsonAsync(book.Id, "activity page list", template, values, cancellationToken: cancellationToken);
        var plan = ParseActivityPlan(result.Text, kinds, seed);
        var withHeroes = brandHeroes.Length > 0
            ? HeroPresenceRules.Assign(book.HeroPresence, plan.Pages.Count, plan.Pages.Select(p => p.WithHeroes).ToList())
            : Enumerable.Repeat(true, plan.Pages.Count).ToList();
        if (string.IsNullOrWhiteSpace(book.Title) && !string.IsNullOrWhiteSpace(plan.Title))
        {
            book.Title = Truncate(plan.Title, 200);
        }

        if (string.IsNullOrWhiteSpace(book.Subtitle) && !string.IsNullOrWhiteSpace(plan.Subtitle))
        {
            book.Subtitle = Truncate(plan.Subtitle, 200);
        }

        var planned = new PlannedBook(plan.Title, plan.Subtitle, plan.Hero, plan.Blurb,
            plan.Pages.Select(p => new PlannedPage(p.Subject, p.Name, p.Instruction, p.WithHeroes)).ToList());
        var bible = await VisualBibleForAsync(book, planned, brandHeroes, note, cancellationToken);
        var version = new BookVersion
        {
            BookId = book.Id,
            Number = (book.Versions.Count == 0 ? 0 : book.Versions.Max(v => v.Number)) + 1,
            VisualBibleJson = bible.ToJson(),
            Notes = string.IsNullOrWhiteSpace(note) ? "Page list for Gate 1" : $"New page list: {note}",
            ManuscriptJson = result.Text,
            Hero = brandHeroes.Length > 0 ? Truncate(brandHeroes, BookVersion.MaxHeroLength) : plan.Hero is null ? null : Truncate(plan.Hero, BookVersion.MaxHeroLength),
            HelpsKids = plan.Helps.Count == 0 ? null : Truncate(string.Join('\n', plan.Helps), BookVersion.MaxHelpsKidsLength),
            BackCoverText = plan.Blurb is null ? null : Truncate(plan.Blurb, 1000),
            Pages = plan.Pages.Select((p, i) => new Page
            {
                Number = i + 1,
                Subject = Truncate(p.Subject, 500),
                Name = p.Name is null ? null : Truncate(p.Name, Page.MaxNameLength),
                Fact = p.Instruction is null ? null : Truncate(p.Instruction, Page.MaxFactLength),
                // App-made pages never draw people; picture pages follow the hero plan.
                WithHeroes = ActivityRules.NeedsPicture(p.Spec.Kind) && withHeroes[i],
                Text = p.Spec.ToJson(),
            }).ToList(),
        };
        db.BookVersions.Add(version);
        book.Versions.Add(version);
        ApplySubjectChecks(version);
        book.StatusNote = null;
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Stops a made book whose phase isn't finished. New book doesn't offer it yet.</summary>
    private static InvalidOperationException NotReady(MadeBookKind kind) => new($"The app can't make this kind of book yet ({kind}).");

    /// <summary>The numbers a page's instruction should use, after its activity's name.</summary>
    private static string Numbers(ActivityKind kind, int age) => kind switch
    {
        ActivityKind.SpotTheDifference => $" ({ActivityRules.Differences(age)} differences)",
        ActivityKind.DotToDot => $" ({ActivityRules.Dots(age)} dots)",
        ActivityKind.WordSearch => $" ({ActivityRules.WordSearchSize(age).Words} words)",
        ActivityKind.HiddenThings => " (6 things)",
        ActivityKind.ColourByNumber => $" ({ActivityRules.Colours(age)} colours)",
        ActivityKind.MatchPairs => $" ({(age <= 4 ? 4 : 5)} pairs)",
        ActivityKind.PictureSudoku => $" ({ActivityRules.SudokuSize(age)} × {ActivityRules.SudokuSize(age)}, each picture once in every row, column and box)",
        _ => "",
    };

    internal sealed record PlannedActivity(string Subject, string? Name, string? Instruction, bool? WithHeroes, ActivitySpec Spec);

    internal sealed record PlannedActivityBook(string? Title, string? Subtitle, string? Hero, string? Blurb, List<string> Helps, List<string> Stickers, List<PlannedActivity> Pages);

    /// <summary>Reads the AI's activity plan. The activities are the app's own (<paramref name="kinds"/>), page by
    /// page; a word search with too few words of its own borrows the book's theme words.</summary>
    internal static PlannedActivityBook ParseActivityPlan(string json, IReadOnlyList<ActivityKind> kinds, int seed)
    {
        var node = JsonNode.Parse(json) ?? throw new System.Text.Json.JsonException("Empty activity plan.");
        static string? Str(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s) ? s.Trim() : null;
        static List<string> List(JsonNode? n) => (n as JsonArray ?? []).Select(Str).OfType<string>().ToList();
        var themeWords = List(node["words"]);
        var raw = (node["pages"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        if (raw.Count == 0)
        {
            throw new System.Text.Json.JsonException("The activity plan has no pages.");
        }

        var pages = new List<PlannedActivity>();
        for (var i = 0; i < kinds.Count; i++)
        {
            var o = raw[Math.Min(i, raw.Count - 1)];
            var kind = kinds[i];
            var words = List(o["words"]);
            if (kind is ActivityKind.WordSearch && words.Count < 6)
            {
                words = words.Concat(themeWords).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            }

            var subject = Str(o["subject"]) ?? ActivityRules.Label(kind);
            pages.Add(new PlannedActivity(
                subject,
                Str(o["name"]) ?? ActivityRules.Label(kind),
                Str(o["instruction"]),
                o["withHeroes"] is JsonValue h && h.TryGetValue<bool>(out var b) ? b : null,
                new ActivitySpec { Kind = kind, Seed = Math.Abs(seed * 31 + i * 7919) & 0x7FFFFFFF, Words = words.Select(w => Truncate(w, 40)).Take(12).ToList() }));
        }

        var helps = List(node["helps"]).Where(h => h.Length <= 80).Take(6).ToList();
        var stickers = List(node["stickers"]).Take(ActivityRules.Stickers).ToList();
        return new PlannedActivityBook(Str(node["title"]), Str(node["subtitle"]), Str(node["hero"]), Str(node["blurb"]), helps, stickers, pages);
    }

    /// <summary>The sticker names from the version's plan.</summary>
    internal static List<string> StickerNames(BookVersion version)
    {
        try
        {
            var node = JsonNode.Parse(version.ManuscriptJson ?? "{}");
            return (node?["stickers"] as JsonArray ?? []).Select(n => n is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : null).OfType<string>().Where(s => s.Length > 0).ToList();
        }
        catch (System.Text.Json.JsonException)
        {
            return [];
        }
    }

    /// <summary>The book's sticker sheet (one paid picture, checked once), drawn the first time a book needs it.
    /// With the brand's heroes in the book, the first two stickers are their heads (drawn from their reference
    /// pictures), so they can lead the way in mazes.</summary>
    internal async Task<Asset> EnsureStickerSheetAsync(Book book, BookVersion version, CancellationToken cancellationToken)
    {
        if (await LatestStickerSheetAsync(book.Id, cancellationToken) is { } existing)
        {
            return existing;
        }

        var settings = await defaults.GetAsync(cancellationToken);
        var heroes = !string.IsNullOrWhiteSpace(version.Hero) && settings.HeroesFor(book).Length > 0 && book.HeroPresence != HeroPresence.CoverOnly;
        var names = StickerNames(version);
        if (names.Count == 0)
        {
            names = version.Pages.OrderBy(p => p.Number).Select(p => p.Subject).Distinct().ToList();
        }

        var theme = names.Take(heroes ? ActivityRules.Stickers - 2 : ActivityRules.Stickers).ToList();
        var first = heroes ? 3 : 1;
        var template = await prompts.GetAsync("activity.sticker-sheet", book, cancellationToken);
        var values = new Dictionary<string, string>
        {
            ["ageRange"] = book.AgeRange,
            ["stickers"] = string.Join(", ", theme.Select((n, i) => $"{first + i} {n}")),
            ["HeroStickers"] = heroes
                ? $"Pictures 1 and 2 are the smiling heads of the two main characters, drawn exactly as described: {version.Hero!.Trim().TrimEnd('.')}. Picture 1 is the older one, picture 2 the younger one."
                : "",
            ["VisualBible"] = version.VisualBible?.WithoutCharacters().PromptText(forCover: false) ?? "",
        };
        var references = heroes ? await characters.ForBookAsync(book, forCover: false, cancellationToken) : BookReferences.None;
        Asset? sheet = null;
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var request = new ImageRequest(template.Key, (template.Render(values) + (attempt == 0 ? "" : " Keep every picture simple and clearly separate.")).Trim(),
                StickerSheetWidth, StickerSheetHeight, ImageQuality.Medium, References: references.ForRequest);
            var result = await ai.ImageAsync(book.Id, "activity sticker sheet", request, cancellationToken);
            var picture = GreyBitmap.FromImageBytes(result.Png);
            picture.Threshold(170);
            sheet = new Asset
            {
                BookId = book.Id,
                Kind = AssetKind.StickerSheet,
                Prompt = request.Prompt,
                PromptKey = template.Key,
                PromptVersion = template.Version,
                Model = result.Model,
                Seed = result.Seed,
                Width = picture.Width,
                Height = picture.Height,
                Dpi = PrintSpec.Dpi,
                View = heroes ? HeroStickersView : null,
                ReferenceCharacterIds = references.CharacterIds,
                Origin = attempt == 0 ? AssetOrigins.First : AssetOrigins.Automatic,
                GenerationJson = PictureRecord.From(request, result).ToJson(),
                CreatedAt = clock.GetUtcNow(),
            };
            await files.SaveAsync(BookFiles.Raw(book.Id, sheet.Id), result.Png, cancellationToken);
            sheet.FilePath = BookFiles.Page(book.Id, sheet.Id);
            await files.SaveAsync(sheet.FilePath, picture.ToPng(PrintSpec.Dpi), cancellationToken);
            db.Assets.Add(sheet);

            // Safety and originality, like every picture before Gate 2 (hard rule 5).
            var check = await prompts.GetAsync("activity.vision-check", book, cancellationToken);
            var checkValues = new Dictionary<string, string>
            {
                ["ageRange"] = book.AgeRange,
                ["subject"] = "a sheet of 12 small separate pictures: " + string.Join(", ", theme),
                ["Activity"] = "Sticker sheet",
                ["things"] = "",
                ["PeopleRule"] = "",
                ["CostumeRule"] = CostumeRule(book),
            };
            var small = picture.Resize(picture.Width / 2, picture.Height / 2).ToPng(100);
            var vision = await ai.VisionAsync(book.Id, "sticker sheet check", new VisionRequest(check.Key, check.Render(checkValues), small), cancellationToken);
            sheet.CheckPassed = vision.Passed;
            sheet.CheckNotes = Truncate(vision.Notes, 300);
            await db.SaveChangesAsync(cancellationToken);
            if (vision.Passed || !vision.Answered)
            {
                break;
            }
        }

        if (sheet!.CheckPassed == false)
        {
            db.Alerts.Add(new Alert
            {
                Level = AlertLevel.Warning,
                BookId = book.Id,
                At = clock.GetUtcNow(),
                Message = $"The sticker sheet for \"{book.Title}\" failed its check twice ({sheet.CheckNotes}). Look closely at the puzzle pages at Gate 2.",
            });
            await db.SaveChangesAsync(cancellationToken);
        }

        return sheet;
    }

    private Task<Asset?> LatestStickerSheetAsync(Guid bookId, CancellationToken cancellationToken) =>
        db.Assets.Where(a => a.BookId == bookId && a.Kind == AssetKind.StickerSheet).OrderByDescending(a => a.CreatedAt).FirstOrDefaultAsync(cancellationToken);

    /// <summary>The book's stickers, cut from its sticker sheet, and whether the first two are the heroes.</summary>
    internal async Task<(IReadOnlyList<GreyBitmap> Stickers, bool Heroes)> StickersAsync(Guid bookId, CancellationToken cancellationToken)
    {
        if (await LatestStickerSheetAsync(bookId, cancellationToken) is not { } sheet || !files.Exists(sheet.FilePath))
        {
            return ([], false);
        }

        var picture = GreyBitmap.FromImageBytes(await files.ReadAsync(sheet.FilePath, cancellationToken));
        return (StickerSheet.Cut(picture), sheet.View == HeroStickersView);
    }

    /// <summary>Builds an activity page (no AI call): the puzzle and its answer from the seed, the stickers and,
    /// for a picture activity, its AI drawing. Saves both pictures and the app's proof on the page.</summary>
    /// <param name="drawn">A new AI drawing for a picture activity, or null to use the page's current one.</param>
    internal async Task BuildActivityPageAsync(Book book, Page page, ActivitySpec spec, (Asset Asset, GreyBitmap Picture)? drawn, string origin, bool newSeed, CancellationToken cancellationToken)
    {
        if (newSeed)
        {
            spec = spec with { Seed = ActivitySpec.NextSeed(spec.Seed) };
        }

        GreyBitmap? source = drawn?.Picture;
        var sourceId = drawn?.Asset.Id ?? spec.SourceAssetId;
        if (source is null && ActivityRules.NeedsPicture(spec.Kind) && sourceId is { } id && await db.Assets.FindAsync([id], cancellationToken) is { } old && files.Exists(old.FilePath))
        {
            source = GreyBitmap.FromImageBytes(await files.ReadAsync(old.FilePath, cancellationToken));
        }

        var settings = await defaults.GetAsync(cancellationToken);
        IReadOnlyList<GreyBitmap> stickers;
        var heroes = false;
        if (MadeBook.Of(book) == MadeBookKind.Learning)
        {
            (stickers, spec) = await LearningStickersAsync(book, spec, cancellationToken);
        }
        else
        {
            (stickers, heroes) = await StickersAsync(book.Id, cancellationToken);
        }

        var built = ActivityMaker.Build(new ActivityInput(spec, book.AgeRange, book.Language, stickers, heroes, source, settings.Texts.ColourList()));

        var puzzle = new Asset
        {
            BookId = book.Id,
            Kind = AssetKind.LineArt,
            Prompt = $"{ActivityRules.Label(spec.Kind)} made by the app (seed {built.Seed})" + (sourceId is null ? "" : $" from drawing {sourceId}"),
            PromptKey = drawn?.Asset.PromptKey,
            PromptVersion = drawn?.Asset.PromptVersion,
            Model = ActivityAppModel,
            Seed = built.Seed,
            Width = ActivitySvg.Width,
            Height = ActivitySvg.Height,
            Dpi = PrintSpec.Dpi,
            ReferenceCharacterIds = drawn?.Asset.ReferenceCharacterIds,
            GenerationJson = drawn?.Asset.GenerationJson,
            Origin = origin,
            CreatedAt = clock.GetUtcNow(),
        };
        puzzle.FilePath = BookFiles.Page(book.Id, puzzle.Id);
        await files.SaveAsync(puzzle.FilePath, built.Puzzle, cancellationToken);
        db.Assets.Add(puzzle);

        Guid? answerId = null;
        if (built.Answer is not null)
        {
            var answer = new Asset
            {
                BookId = book.Id,
                Kind = AssetKind.LineArt,
                Prompt = $"Answer to page {page.Number} ({ActivityRules.Label(spec.Kind)})",
                Model = ActivityAppModel,
                Seed = built.Seed,
                Width = ActivitySvg.Width,
                Height = ActivitySvg.Height,
                Dpi = PrintSpec.Dpi,
                Origin = origin,
                CreatedAt = clock.GetUtcNow(),
            };
            answer.FilePath = BookFiles.Page(book.Id, answer.Id);
            await files.SaveAsync(answer.FilePath, built.Answer, cancellationToken);
            db.Assets.Add(answer);
            answerId = answer.Id;
        }

        page.Text = (spec with { Seed = built.Seed, SourceAssetId = sourceId, AnswerAssetId = answerId, Works = built.Works, Proof = built.Proof }).ToJson();
        page.Image = puzzle;
        page.ImageAssetId = puzzle.Id;
        page.Checks = [];
        logger.LogInformation("Made activity page {Page} ({Kind}) of book {BookId}", page.Number, spec.Kind, book.Id);
    }

    /// <summary>At Gate 2, makes an activity page again with no AI call: a new puzzle from the next seed
    /// (<paramref name="newSeed"/>), or the same puzzle on the owner's own drawing (<paramref name="drawn"/>).
    /// <paramref name="keep"/> are the checks that still hold; the proof is checked again.</summary>
    public async Task RebuildActivityPageAsync(Book book, Page page, (Asset Asset, GreyBitmap Picture)? drawn, bool newSeed, IEnumerable<PageCheck> keep, string origin, CancellationToken cancellationToken = default)
    {
        var spec = ActivitySpec.Parse(page.Text) ?? throw new InvalidOperationException("This page is not an activity page.");
        var kept = keep.Where(c => c.Name != "Puzzle works").Select(c => c with { }).ToList();
        await BuildActivityPageAsync(book, page, spec, drawn, origin, newSeed, cancellationToken);
        var made = ActivitySpec.Parse(page.Text)!;
        page.Checks = [.. kept, new PageCheck { Name = "Puzzle works", Passed = made.Works, Detail = made.Proof }];
    }

    /// <summary>The model name on pictures the app makes itself.</summary>
    public const string ActivityAppModel = "app";

    /// <summary>An activity page's checks: the app's proof that the puzzle works and, for a picture activity, the
    /// usual picture checks on its AI drawing (one small vision call). App-made pages cost nothing to check.</summary>
    private async Task<List<PageCheck>> CheckActivityPageAsync(Book book, Page page, CancellationToken cancellationToken)
    {
        var spec = ActivitySpec.Parse(page.Text);
        if (spec is null)
        {
            return [new PageCheck { Name = "Puzzle works", Passed = false, Detail = "This page has no activity." }];
        }

        var checks = new List<PageCheck> { new() { Name = "Puzzle works", Passed = spec.Works, Detail = spec.Proof } };
        if (!ActivityRules.NeedsPicture(spec.Kind))
        {
            if (await SmallPictureCheckAsync(book, spec, cancellationToken) is { } pictures)
            {
                checks.Add(pictures);
            }

            return checks;
        }

        if (spec.SourceAssetId is not { } sourceId || await db.Assets.FindAsync([sourceId], cancellationToken) is not { } source || !files.Exists(source.FilePath))
        {
            checks.Add(new PageCheck { Name = "Drawing", Passed = false, Detail = "The drawing for this puzzle is missing" });
            return checks;
        }

        var bytes = await files.ReadAsync(source.FilePath, cancellationToken);
        var picture = GreyBitmap.FromImageBytes(bytes);
        checks.AddRange(PageChecker.CheckImage(picture, book.AgeRange, panels: spec.Kind == ActivityKind.HiddenThings ? 3 : 1));
        var template = await prompts.GetAsync("activity.vision-check", book, cancellationToken);
        var values = new Dictionary<string, string>
        {
            ["ageRange"] = book.AgeRange,
            ["subject"] = page.Subject,
            ["Activity"] = ActivityRules.Label(spec.Kind),
            ["things"] = spec.Kind == ActivityKind.HiddenThings && spec.Words.Count > 0 ? $"It must contain: {string.Join(", ", spec.Words)}." : "",
            ["PeopleRule"] = page.WithHeroes ? "" : ", " + HeroPresenceRules.NoPeopleRule,
            ["CostumeRule"] = CostumeRule(book),
        };
        var small = picture.Resize(picture.Width / 3, picture.Height / 3).ToPng(100);
        var approved = await ApprovedAsync(book, page, template, cancellationToken);
        values["References"] = approved.Words;
        var vision = await ai.VisionAsync(book.Id, $"vision check page {page.Number}", new VisionRequest(template.Key, template.Render(values).Trim(), small, approved.Pictures, PictureIssues.ForLineArt), cancellationToken);
        checks.Add(Verdict(vision));
        return checks;
    }
}
