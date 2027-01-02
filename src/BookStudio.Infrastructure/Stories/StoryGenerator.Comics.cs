using System.Globalization;
using System.Text.Json.Nodes;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Comics;
using BookStudio.Core.Money;
using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Imaging;
using BookStudio.Infrastructure.Layout;
using Microsoft.Extensions.Logging;

namespace BookStudio.Infrastructure.Stories;

/// <summary>Comic story books (Phase 22). They run through the picture-story pipeline (script at Gate 1, story
/// picture chart, one picture per page, checks, cover, layout), with these differences: the script splits every page
/// into panels with bubbles; one picture per page holds all its scenes with white gutters and the app cuts it into
/// panels; every word is lettered by the app; the book is 8.5 × 11 in.</summary>
public sealed partial class StoryGenerator
{
    /// <summary>The comic page picture: portrait, like the printed page.</summary>
    public const int ComicWidth = 1024;
    public const int ComicHeight = 1536;

    /// <summary>The check that the app could cut the page picture into its panels.</summary>
    internal const string PanelsCheck = "Panels found";

    /// <summary>The check that every bubble and box fitted when the app lettered the page.</summary>
    internal const string BubblesCheck = "Bubbles fit";

    /// <summary>The brand heroes' names (Settings), for a comic's cast check; null until read.</summary>
    private IReadOnlyList<string>? brandHeroNames;

    /// <summary>The owner's comic word limits (Settings); null uses the starting ones.</summary>
    private ComicRules.LimitTable? comicLimits;

    /// <summary>The word checks, after reading the brand heroes' names from Settings (comics need them).</summary>
    internal async Task ApplyWordChecksAsync(Book book, BookVersion version, CancellationToken cancellationToken, int? changedPage = null)
    {
        if (book.Type == BookType.Comic)
        {
            var settings = await defaults.GetAsync(cancellationToken);
            brandHeroNames = StoryRules.HeroNames(settings.Heroes);
            comicLimits = settings.ComicLimits;
        }

        ApplyWordChecks(book, version, changedPage);
    }

    private async Task PrepareComicAsync(Book book, string? note, CancellationToken cancellationToken)
    {
        var count = ComicRules.ClampPages(book.PageCount);
        var settings = await defaults.GetAsync(cancellationToken);
        var heroes = settings.HeroesFor(book).Trim();
        var ownCast = book.HeroPresence == HeroPresence.None || heroes.Length == 0;
        comicLimits = settings.ComicLimits;
        var limits = ComicRules.LimitsFor(book.AgeRange, comicLimits);
        var idea = book.Idea + (string.IsNullOrWhiteSpace(note) ? "" : $" Owner's note for this try: {note}");
        var team = book.KiteSquad ? await squad.MembersAsync(cancellationToken) : library.Members(book);
        var libraryRules = await library.StoryRulesAsync(book, cancellationToken);
        var castRule = book.KiteSquad
            ? await squad.StoryRulesAsync(team, cancellationToken)
            : ownCast && team.Count > 0
            ? "The comic stars the characters of old tales described below; others may join them. Dishu and Ruva are not in this comic."
            : ownCast
            ? "The comic has its own original characters (for example a child, a grandparent and an animal friend, or the animals of a fable); old folk tales and fables that are free to retell are welcome, but never characters someone owns. Dishu and Ruva are not in this comic."
            : $"The comic stars the brand's own heroes: {heroes} Both speak in the story and appear in most panels, called by their names, and they stay kind, curious and brave; other characters may join them.";
        var outline = await editor.PlanAsync(book, new StoryPlanRequest("comic story book", idea, castRule, settings.KindNamed(book.StoryKind), count, "Page", Extra: libraryRules), cancellationToken);
        var template = await prompts.GetAsync("comic.script", cancellationToken);
        var values = new Dictionary<string, string>
        {
            ["ageRange"] = book.AgeRange,
            ["idea"] = idea,
            ["theme"] = book.Theme,
            ["castRule"] = castRule,
            ["count"] = count.ToString(CultureInfo.InvariantCulture),
            ["maxPanels"] = limits.Panels.ToString(CultureInfo.InvariantCulture),
            ["maxBubbles"] = limits.BubblesPerPanel.ToString(CultureInfo.InvariantCulture),
            ["maxWords"] = limits.WordsPerBubble.ToString(CultureInfo.InvariantCulture),
            ["maxNarration"] = limits.WordsPerNarration.ToString(CultureInfo.InvariantCulture),
            ["speakers"] = ownCast ? string.Join(", ", team.Take(2).Select(c => c.Name)) : string.Join(", ", StoryRules.HeroNames(heroes)),
            ["feelings"] = AgeProfile.Feelings(book.AgeRange),
            ["Language"] = book.Language,
        };
        var result = await editor.AskAsync(book, "comic script", template, values, outline.ForWriter, answer => StoryAnswer.Comic(answer, count, limits.Panels), cancellationToken);
        var comic = ParseComic(result.Text, count, limits.Panels);

        if (string.IsNullOrWhiteSpace(book.Title) && !string.IsNullOrWhiteSpace(comic.Title))
        {
            book.Title = ColouringGenerator.Truncate(comic.Title, 200);
        }

        if (string.IsNullOrWhiteSpace(book.Subtitle) && !string.IsNullOrWhiteSpace(comic.Subtitle))
        {
            book.Subtitle = ColouringGenerator.Truncate(comic.Subtitle, 200);
        }

        // The cast line goes into every picture prompt: the brand heroes, or the comic's own characters.
        // The plan's profiles come first; a plan without them (an edited prompt) leaves the script's own cast line.
        // The team and library characters keep the owner's words for its looks, whatever the plan says about them.
        List<BibleCharacter> profiles = WithKnown(team, outline.Outline);
        var named = StoryRules.HeroNames(heroes).Concat(profiles.Select(c => c.Name)).ToList();
        if (profiles.Count > 0 && !string.IsNullOrWhiteSpace(comic.Cast) && comic.Pages.SelectMany(p => p.Panels).SelectMany(p => p.Bubbles).Any(b => !named.Any(n => PageCast.Mentions(b.Speaker, n))))
        {
            // Somebody who speaks has no profile: the script's cast line says how they look.
            profiles.Add(new BibleCharacter { Name = "Also in the comic", Look = comic.Cast.Trim() });
        }

        var others = profiles.Count > 0 ? string.Join(" ", profiles.Select(c => c.Describe())) : comic.Cast ?? "";
        var cast = ownCast ? others : heroes + (string.IsNullOrWhiteSpace(others) ? "" : $" Also: {others}");
        var plan = new ColouringGenerator.PlannedBook(book.Title, book.Subtitle, cast, comic.Blurb,
            comic.Pages.Select(p => new ColouringGenerator.PlannedPage(p.Scenes(), null, null)).ToList());
        var bible = await colouring.VisualBibleForAsync(book, plan, profiles.Count == 0 ? cast : ownCast ? "" : heroes, note, cancellationToken, cast: profiles);

        var version = new BookVersion
        {
            BookId = book.Id,
            Number = (book.Versions.Count == 0 ? 0 : book.Versions.Max(v => v.Number)) + 1,
            VisualBibleJson = bible.ToJson(),
            Notes = string.IsNullOrWhiteSpace(note) ? "Comic script for Gate 1" : $"New comic script: {note}",
            ManuscriptJson = result.Text,
            Hero = cast.Length > 0 ? ColouringGenerator.Truncate(cast, BookVersion.MaxHeroLength) : null,
            HelpsKids = comic.Helps.Count == 0 ? null : ColouringGenerator.Truncate(string.Join('\n', comic.Helps), BookVersion.MaxHelpsKidsLength),
            BackCoverText = comic.Blurb is null ? null : ColouringGenerator.Truncate(comic.Blurb, 1000),
            Pages = comic.Pages.Select((p, i) => new Page
            {
                Number = i + 1,
                Text = p.ToJson(),
                Subject = ColouringGenerator.Truncate(p.Scenes(), 500),
                TextPlacement = StoryRules.Top,
                WithHeroes = !ownCast,
            }).ToList(),
        };
        version.RecordOutline(outline.Outline);
        version.RecordPrompt(outline.Prompt);
        version.RecordPrompt(new StoryPromptUse(template.Key, template.Version, result.Model));
        db.BookVersions.Add(version);
        book.Versions.Add(version);
        await ApplyWordChecksAsync(book, version, cancellationToken);
        book.StatusNote = StoryReviewer.CheckingNote;
        await db.SaveChangesAsync(cancellationToken);
        await CheckDraftAsync(book, version, cancellationToken);
    }

    /// <summary>The comic's word checks: every page's words for safety and the age, and on page 1 the cast check.</summary>
    private void ApplyComicWordChecks(Book book, BookVersion version, IReadOnlyList<string>? brandNames, int? changedPage)
    {
        var specs = version.Pages.OrderBy(p => p.Number).Select(p => (Page: p, Spec: ComicPageSpec.Parse(p.Text))).ToList();
        var ownCast = book.HeroPresence == HeroPresence.None;
        var names = brandNames;
        PageCheck? cast = names is { Count: > 0 } ? ComicRules.CheckCast(specs.Where(s => s.Spec is not null).Select(s => s.Spec!), names, ownCast) : null;
        foreach (var (page, spec) in specs)
        {
            var others = page.Checks.Where(c => !WordChecks.Contains(c.Name));
            var bubbles = page.Checks.Where(c => c.Name == BubblesCheck);
            var checks = new List<PageCheck>
            {
                PageChecker.CheckSubject(safety, spec is null ? page.Text : $"{spec.PlainText()} {spec.Scenes()}"),
                spec is null
                    ? new PageCheck { Name = "Words fit the age", Passed = false, Detail = "The page has no comic panels" }
                    // An edition keeps the original's word counts: they differ between languages.
                    : book.EditionOfId is null ? ComicRules.CheckWords(spec, book.AgeRange, comicLimits) : new PageCheck { Name = "Words fit the age", Passed = true, Detail = "Translated from the approved comic" },
            };
            if (page.Number == 1)
            {
                // Without the names (an edit made before Settings were read) the last cast check stands.
                checks.AddRange(cast is not null ? [cast] : page.Checks.Where(c => c.Name == "Heroes in the story"));
            }

            page.Checks = [.. KeepAccepted(page, [.. checks, .. bubbles], page.Number == changedPage), .. ImprovementChecks(page, changedPage), .. others.Where(c => c.Name != BubblesCheck)];
        }
    }

    /// <summary>Draws one comic page: the whole page in its layout, or (after a Gate 2 panel redraw) one panel alone.</summary>
    private async Task DrawComicPageAsync(Book book, BookVersion version, Page page, byte[]? chart, string? note, string origin, CancellationToken cancellationToken,
        PictureCorrection? correction, byte[]? lastTry)
    {
        var spec = ComicPageSpec.Parse(page.Text) ?? throw new InvalidOperationException($"Page {page.Number} has no comic panels.");
        var layout = ComicLayouts.For(spec.Layout, spec.Panels.Count);
        var onePanel = spec.RedoPanel is { } n && n >= 1 && n <= spec.Panels.Count && page.ImageAssetId is not null ? n : (int?)null;
        var template = await prompts.GetAsync(onePanel is null ? "comic.page-picture" : "comic.panel-picture", cancellationToken);
        var plan = Scene(version, page);
        var views = ScenePlan.For([.. spec.Panels.Select(p => p.Scene)]);
        string Seen(int panel, bool numbered) => $"{PanelScene(spec.Panels[panel], numbered ? panel + 1 : null)} Drawn as {views[panel].View}.";
        var values = new Dictionary<string, string>
        {
            ["ageRange"] = book.AgeRange,
            ["layoutText"] = layout.Describe(),
            ["layout"] = layout.Name,
            ["scenes"] = onePanel is { } single ? Seen(single - 1, numbered: false) : string.Join(" ", spec.Panels.Select((_, i) => Seen(i, numbered: true))),
            ["scene"] = onePanel is { } one ? Seen(one - 1, numbered: false) : "",
            ["mood"] = plan.Mood,
            ["place"] = plan.Place,
            ["time"] = plan.Time,
            ["character"] = Characters(version),
            ["note"] = string.IsNullOrWhiteSpace(note) ? "" : $"Change from the last try: {note}",
            ["VisualBible"] = version.VisualBible?.PromptText(forCover: false) ?? "",
        };
        // One panel is drawn from the characters in that panel; the whole page from everyone on it.
        var drawn = onePanel is { } chosen ? [spec.Panels[chosen - 1]] : spec.Panels;
        var references = await characters.ForBookAsync(book, forCover: false, cancellationToken,
            string.Join(" ", drawn.Select(p => PanelScene(p, null)).Append(correction is null ? note ?? "" : "")), onePanel is null ? Planned(version, page) : null);
        var (pictures, whoIsWho, shown) = WithOthers(references, chart, lastTry);
        values["References"] = whoIsWho;
        var (width, height) = (ComicWidth, ComicHeight);
        if (onePanel is { } index)
        {
            // A panel alone is drawn in its frame's shape: wide panels wide, the others square.
            var frame = ComicSvg.Frames(layout)[index - 1];
            (width, height) = frame.Width / frame.Height > 1.3 ? (1536, 1024) : (1024, 1024);
        }

        var request = new ImageRequest(template.Key, template.RenderSections(values) + await library.AllowedAsync(book, cancellationToken), width, height, ImageQuality.Medium, References: pictures.Count == 0 ? null : pictures);
        var purpose = onePanel is null ? $"comic page {page.Number}" : $"comic page {page.Number} panel {onePanel}";
        var result = await ai.ImageAsync(book.Id, purpose + CostReport.RedrawMark(origin), request, cancellationToken, mayWait: origin != AssetOrigins.Owner);

        var size = ColourPicture.Size(result.Png);
        var asset = new Asset
        {
            BookId = book.Id,
            Kind = onePanel is null ? AssetKind.Illustration : AssetKind.ComicPanel,
            Prompt = request.Prompt,
            PromptKey = template.Key,
            PromptVersion = template.Version,
            Model = result.Model,
            Seed = result.Seed,
            Width = size.Width,
            Height = size.Height,
            Dpi = size.Width <= 0 ? 0 : (int)Math.Floor(size.Width / ComicRules.PageWidthWithBleed),
            ReferenceCharacterIds = references.CharacterIds,
            Origin = origin,
            GenerationJson = PictureRecord.From(request, result, correction?.Reason ?? note, shown).ToJson(),
            CreatedAt = clock.GetUtcNow(),
        };
        asset.FilePath = BookFiles.Page(book.Id, asset.Id);
        await files.SaveAsync(asset.FilePath, result.Png, cancellationToken);
        db.Assets.Add(asset);

        if (onePanel is { } redrawn)
        {
            var panels = spec.Panels.Select((p, i) => i == redrawn - 1 ? p with { PictureAssetId = asset.Id } : p).ToList();
            page.Text = (spec with { Panels = panels, RedoPanel = null }).ToJson();
        }
        else
        {
            // A new page picture replaces any panel drawn alone before.
            page.Image = asset;
            page.ImageAssetId = asset.Id;
            page.Text = (spec with { Panels = spec.Panels.Select(p => p with { PictureAssetId = null }).ToList(), RedoPanel = null }).ToJson();
        }

        page.Checks = [.. page.Checks.Where(c => WordChecks.Contains(c.Name) && c.Name != WordImprovement.PictureCheck)];
        logger.LogInformation("Drew comic page {Page} of book {BookId}", page.Number, book.Id);
    }

    /// <summary>A panel's scene for the picture prompt, with where each speaker stands.</summary>
    internal static string PanelScene(ComicPanel panel, int? number)
    {
        var sides = panel.Bubbles
            .GroupBy(b => b.Speaker.Trim(), StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Key.Length > 0)
            .Select(g => $"{g.Key} on the {ComicRules.Side(g.First().Side)}")
            .ToList();
        var scene = panel.Scene.Trim().TrimEnd('.');
        var where = sides.Count == 0 ? "" : $" ({string.Join(", ", sides)})";
        return (number is null ? "" : $"Panel {number}: ") + scene + where + ".";
    }

    /// <summary>The page picture check, plus the app's own check that the panels can be cut.</summary>
    private async Task CheckComicPageAsync(Book book, BookVersion version, Page page, byte[] picture, List<PageCheck> file, CancellationToken cancellationToken)
    {
        var spec = ComicPageSpec.Parse(page.Text);
        var words = page.Checks.Where(c => WordChecks.Contains(c.Name)).ToList();
        if (spec is null)
        {
            page.Checks = [.. words, new PageCheck { Name = PanelsCheck, Passed = false, Detail = "The page has no comic panels" }];
            return;
        }

        var layout = ComicLayouts.For(spec.Layout, spec.Panels.Count);
        var cut = PanelCutter.Panels(picture, layout);
        var doubled = Enumerable.Range(1, cut.Panels.Count).Where(i => cut.Panels[i - 1].Doubled && spec.Panels[i - 1].PictureAssetId is null).ToList();
        var template = await prompts.GetAsync("comic.vision-check", cancellationToken);
        var approved = await ApprovedAsync(book, version, string.Join(" ", spec.Panels.Select(p => PanelScene(p, null))), Planned(version, page), template, cancellationToken);
        var values = new Dictionary<string, string>
        {
            ["References"] = approved.Words,
            ["ageRange"] = book.AgeRange,
            ["layoutText"] = layout.Describe(),
            ["scenes"] = string.Join(" ", spec.Panels.Select((p, i) => PanelScene(p, i + 1))),
            ["heroes"] = Characters(version) is { Length: > 0 } cast ? cast : "no fixed description",
            ["panels"] = layout.PanelCount.ToString(CultureInfo.InvariantCulture),
        };
        var vision = await ai.VisionAsync(book.Id, $"comic page check page {page.Number}", new VisionRequest(template.Key, template.RenderSections(values) + Superheroes.CheckLine(book) + KiteSquad.CheckLine(book) + AnimeStyle.CheckLine(book) + await library.AllowedAsync(book, cancellationToken), picture, approved.Pictures, PictureIssues.All), cancellationToken);
        page.Checks =
        [
            .. words,
            .. file,
            ColouringGenerator.Verdict(vision),
            new PageCheck
            {
                Name = PanelsCheck,
                Passed = cut.Found && doubled.Count == 0,
                Detail = doubled.Count > 0 ? Doubled(doubled, "").Detail : cut.Found ? $"Cut into {cut.Panels.Count} panels" : $"The white gutters between the {layout.PanelCount} scenes could not be found; the page is cut where the layout puts them",
            },
        ];
    }

    /// <summary>The panel pictures of a comic page, each cut to its frame: from the page picture, or a panel drawn
    /// alone.</summary>
    internal async Task<IReadOnlyList<byte[]>> ComicPanelsAsync(Page page, ComicPageSpec spec, CancellationToken cancellationToken) =>
        (await CutPanelsAsync(page, spec, cancellationToken)).Panels;

    private const string DoubledPanel = "Two pictures were drawn in ";

    private static PageCheck Doubled(IReadOnlyList<int> panels, string fine) => new()
    {
        Name = PanelsCheck,
        Passed = panels.Count == 0,
        Detail = panels.Count == 0 ? fine : $"{DoubledPanel}panel {string.Join(" and ", panels)}; only the bigger one is shown. Redraw that panel to get the whole scene",
    };

    /// <summary>The panel pictures, and the numbers of the panels in which the drawing service had put two pictures.</summary>
    private async Task<(IReadOnlyList<byte[]> Panels, IReadOnlyList<int> Doubled)> CutPanelsAsync(Page page, ComicPageSpec spec, CancellationToken cancellationToken)
    {
        var doubled = new List<int>();
        var layout = ComicLayouts.For(spec.Layout, spec.Panels.Count);
        var frames = ComicSvg.Frames(layout);
        var asset = page.Image ?? (page.ImageAssetId is { } id ? await db.Assets.FindAsync([id], cancellationToken) : null);
        IReadOnlyList<PanelCutter.Panel> cut = asset is not null && files.Exists(asset.FilePath)
            ? PanelCutter.Panels(await files.ReadAsync(asset.FilePath, cancellationToken), layout).Panels
            : [];
        var panels = new List<byte[]>();
        for (var i = 0; i < frames.Count; i++)
        {
            byte[]? picture = null;
            if (i < spec.Panels.Count && spec.Panels[i].PictureAssetId is { } own && await db.Assets.FindAsync([own], cancellationToken) is { } alone && files.Exists(alone.FilePath))
            {
                picture = await files.ReadAsync(alone.FilePath, cancellationToken);
            }
            else if (i < cut.Count)
            {
                picture = cut[i].Png;
                if (cut[i].Doubled)
                {
                    doubled.Add(i + 1);
                }
            }

            panels.Add(picture is null ? PngWriter.WriteRgb(1, 1, [255, 255, 255], 72) : ComicSvg.FitPanel(picture, frames[i].Width, frames[i].Height));
        }

        return (panels, doubled);
    }

    /// <summary>Lays out a comic: every page lettered by the app (and a small preview for Gate 2), the 8.5 × 11 in
    /// interior, the full cover, the front cover picture and the Letter and A4 printables.</summary>
    private async Task LayoutComicAsync(Book book, BookVersion version, CancellationToken cancellationToken)
    {
        var options = await defaults.GetAsync(cancellationToken);
        var pages = new List<ComicSheet>();
        var pictures = new List<byte[]>();
        var coverIndex = 0;
        foreach (var page in version.Pages.OrderBy(p => p.Number))
        {
            var spec = ComicPageSpec.Parse(page.Text);
            if (spec is null || page.ImageAssetId is null)
            {
                continue;
            }

            var (panels, doubled) = await CutPanelsAsync(page, spec, cancellationToken);
            var (sheet, problems) = ComicSvg.Page(new ComicLayoutPage(spec, panels));
            pages.Add(sheet);
            await files.SaveAsync(BookFiles.ComicPage(book.Id, version.Number, page.Number), ComicSvg.Preview(sheet), cancellationToken);
            page.Checks =
            [
                .. page.Checks.Where(c => c.Name != BubblesCheck),
                .. KeepAccepted(page, [new PageCheck
                {
                    Name = BubblesCheck,
                    Passed = problems.Count == 0,
                    Detail = problems.Count == 0 ? "Every bubble and box fits" : ColouringGenerator.Truncate(string.Join("; ", problems), 300),
                }], changed: false),
            ];
            if (doubled.Count > 0 || page.Checks.Any(c => c.Name == PanelsCheck && c.Detail?.StartsWith(DoubledPanel, StringComparison.Ordinal) == true))
            {
                // A panel redrawn alone since puts this right.
                page.Checks = [.. page.Checks.Where(c => c.Name != PanelsCheck), .. KeepAccepted(page, [Doubled(doubled, $"Cut into {panels.Count} panels")], changed: false)];
            }

            if (page.Number == (version.CoverPageNumber ?? 1))
            {
                coverIndex = pictures.Count;
            }

            pictures.Add(panels.OrderByDescending(p => p.Length).First());
        }

        if (pages.Count == 0)
        {
            return;
        }

        byte[]? coverArt = null;
        var wordsInPicture = false;
        if (version.UsesCoverArt && await db.Assets.FindAsync([version.CoverArtAssetId!.Value], cancellationToken) is { } art && files.Exists(art.FilePath))
        {
            wordsInPicture = options.FullPictureCover && CoverLayoutPrompt.HasPaintedWords(art.Prompt);
            coverArt = await files.ReadAsync(art.FilePath, cancellationToken);
        }

        var listing = book.Listings.FirstOrDefault();
        var logo = await branding.GetLogoAsync(cancellationToken);
        var penName = string.IsNullOrWhiteSpace(book.PenName) ? options.PenName : book.PenName;
        var disclosure = listing?.AiDisclosure ?? options.Disclosure;
        var helps = string.IsNullOrWhiteSpace(version.HelpsKids)
            ? options.BackBulletsFor(pages.Count, book.Theme, book.AgeRange)
            : [.. version.HelpsKids.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)];
        var texts = (options.Story ?? new()).For(book.Language);
        var comic = new StoryLayoutBook(book.Title, book.Subtitle, penName, book.AgeRange, clock.GetUtcNow().Year, disclosure, [])
        {
            Author = options.AuthorName.Length > 0 ? options.AuthorName : null,
            Logo = logo,
            Chart = await ChartAsync(version, cancellationToken),
            Talk = TalkQuestions(version.ManuscriptJson),
            Helps = helps.ToList(),
            Texts = texts,
            CopyrightNote = "No part of this book may be copied or sold without permission.",
            ComicPages = pages,
        };
        var interior = StoryBookLayout.Interior(comic);
        var interiorPages = ComicRules.InteriorPages(pages.Count);

        var cover = new LayoutBook(
            book.Title,
            book.Subtitle,
            penName,
            book.AgeRange,
            clock.GetUtcNow().Year,
            disclosure,
            pictures,
            string.IsNullOrWhiteSpace(version.BackCoverText) ? options.BackCoverText(pages.Count, book.Theme, book.AgeRange) : version.BackCoverText,
            CoverColours.For(version.CoverColour, book.Title),
            logo,
            coverIndex,
            (options.Story ?? new()).On(options.Texts, texts.ComicLabel, "{count} comic pages"))
        {
            Printable = version.PrintableWords,
            WithHeroes = !book.KiteSquad && options.HeroesFor(book).Length > 0,
            CoverArt = coverArt,
            BackBullets = helps.ToList(),
            FullPicture = options.FullPictureCover,
            WordsInPicture = wordsInPicture,
            Series = book.Series?.Name is { Length: > 0 } series ? series : null,
            Author = options.AuthorName.Length > 0 ? options.AuthorName : null,
            FollowHandle = options.FollowHandle.Length > 0 ? options.FollowHandle : null,
            FollowQr = options.FollowLink.Length > 0 ? QrCode.Png(options.FollowLink) : null,
            TrimWidth = ComicRules.TrimWidth,
            TrimHeight = ComicRules.TrimHeight,
            InteriorPageCount = interiorPages,
            SpinePerPage = StoryRules.SpinePerPagePremiumColour,
        };

        version.LookRevision = BookLook.Current;
        version.InteriorPdfPath = BookFiles.Interior(book.Id, version.Number);
        version.CoverPdfPath = BookFiles.Cover(book.Id, version.Number);
        version.PrintablePdfPath = BookFiles.Printable(book.Id, version.Number);
        var front = ColouringBookLayout.FrontCoverImage(cover);
        await files.SaveAsync(version.InteriorPdfPath, interior, cancellationToken);
        await files.SaveAsync(version.CoverPdfPath, ColouringBookLayout.Cover(cover), cancellationToken);
        await files.SaveAsync(BookFiles.FrontCover(book.Id, version.Number), front, cancellationToken);
        foreach (var size in PrintableSize.All)
        {
            await files.SaveAsync(BookFiles.Printable(book.Id, version.Number, size), StoryBookLayout.Interior(comic with { Paper = size, Cover = cover, FrontCover = front }), cancellationToken);
        }

        await files.SavePreviewsAsync(book.Id, version.Number, StoryBookLayout.PrintablePreviews(comic, null, BookFiles.PreviewCount), cancellationToken);
        await files.SaveAsync(BookFiles.CoverPreview(book.Id, version.Number), ColouringBookLayout.FullCoverImage(cover), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    internal static WrittenComic ParseComic(string json, int count, int maxPanels)
    {
        var node = JsonNode.Parse(json) ?? throw new AiServiceException("The comic script came back empty.", badAnswer: true);
        var pages = new List<ComicPageSpec>();
        foreach (var o in (node["pages"] as JsonArray ?? []).OfType<JsonObject>().Take(count))
        {
            var panels = (o["panels"] as JsonArray ?? []).OfType<JsonObject>()
                .Select(p => new ComicPanel
                {
                    Scene = Text(p["scene"]) ?? "",
                    Narration = Text(p["narration"]),
                    Sound = Text(p["sound"]),
                    Bubbles = (p["bubbles"] as JsonArray ?? []).OfType<JsonObject>()
                        .Select(b => new ComicBubble
                        {
                            Speaker = Text(b["speaker"]) ?? "",
                            Words = Text(b["words"]) ?? "",
                            Kind = Enum.TryParse<BubbleKind>(Text(b["kind"]), ignoreCase: true, out var kind) ? kind : BubbleKind.Talk,
                            Side = ComicRules.Side(Text(b["side"])),
                        })
                        .Where(b => b.Words.Length > 0)
                        .Take(3)
                        .ToList(),
                })
                .Where(p => p.Scene.Length > 0)
                .Take(Math.Max(1, maxPanels))
                .ToList();
            if (panels.Count > 0)
            {
                pages.Add(new ComicPageSpec { Layout = ComicLayouts.For(Text(o["layout"]), panels.Count).Name, Panels = panels });
            }
        }

        if (pages.Count == 0)
        {
            throw new AiServiceException("The comic script has no pages.", badAnswer: true);
        }

        var helps = (node["helps"] as JsonArray ?? []).Select(Text).OfType<string>().Where(h => h.Length <= 80).Take(6).ToList();
        return new WrittenComic(Text(node["title"]), Text(node["subtitle"]), Text(node["blurb"]), Text(node["cast"]), helps, ComicRules.WithoutLabels(pages));
    }

    internal sealed record WrittenComic(string? Title, string? Subtitle, string? Blurb, string? Cast, List<string> Helps, List<ComicPageSpec> Pages);
}
