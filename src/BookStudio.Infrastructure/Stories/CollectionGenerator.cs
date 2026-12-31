using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Money;
using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Settings;
using Microsoft.Extensions.Logging;

namespace BookStudio.Infrastructure.Stories;

/// <summary>
/// Makes story collection books (Phase 15), one story at a time. Gate 1 gets the plan: the owner's concepts (empty
/// ones filled with suggestions), the title and the look of the book, with no story written yet. After Gate 1 the
/// story picture chart is drawn and waits for the owner. Then, for each story in order: the words are written and
/// checked and wait for the owner; once approved, the pictures are drawn with the chart and wait for the owner; once
/// approved, the story is locked and the next one starts. After the last story the cover is painted and the book is
/// laid out for Gate 2. Nothing is spent while a story waits. Reuses <see cref="StoryGenerator"/> for the chart, the
/// pictures, the checks and the layout.
/// </summary>
public sealed class CollectionGenerator(
    BookStudioDbContext db,
    AiGateway ai,
    PromptLibrary prompts,
    BookDefaultsStore defaults,
    AppSettings settings,
    StoryGenerator stories,
    ColouringGenerator colouring,
    StoryEditor editor,
    StoryReviewer reviewer,
    HistoryGuide history,
    HistoryResearcher researcher,
    TimeProvider clock,
    ILogger<CollectionGenerator> logger)
{
    /// <summary>Gate 1 preparation: the concepts (the owner's, plus suggestions for empty lines), the title, the blurb
    /// and the look of the book. No story is written and no picture is drawn. The book stays an idea.</summary>
    public async Task PrepareIdeaAsync(Guid bookId, string? note, CancellationToken cancellationToken = default)
    {
        var book = await stories.LoadAsync(bookId, cancellationToken);
        if (book.Status != BookStatus.Idea)
        {
            return;
        }

        try
        {
            var options = await defaults.GetAsync(cancellationToken);
            var kind = options.KindFor(book.StoryKind);
            var heroes = options.HeroesFor(book);
            var owner = StoryPartRules.SplitConcepts(book.StoryConcepts, book.PageCount);
            var template = await prompts.GetAsync("collection.plan", cancellationToken);
            var values = new Dictionary<string, string>
            {
                ["count"] = owner.Count.ToString(CultureInfo.InvariantCulture),
                ["ageRange"] = book.AgeRange,
                ["kind"] = kind.Name,
                ["tone"] = kind.Tone,
                ["theme"] = book.Theme,
                ["idea"] = book.Idea + (string.IsNullOrWhiteSpace(note) ? "" : $" Owner's note for this try: {note}"),
                ["heroes"] = heroes.Length > 0 ? heroes : "none",
                ["concepts"] = string.Join("\n", owner.Select((c, i) => $"{i + 1}. {(c.Length > 0 ? c : "EMPTY")}")),
                ["Language"] = book.Language,
            };
            var result = await ai.PromptJsonAsync(book.Id, "story collection plan", template, values, options.SuperheroTextFor(book) + await history.PlanTextAsync(book, cancellationToken), cancellationToken);
            var plan = ParsePlan(result.Text);
            var concepts = owner.Select((c, i) => c.Length > 0 ? c : i < plan.Concepts.Count ? plan.Concepts[i] : "").ToList();
            if (concepts.Any(c => c.Length == 0))
            {
                throw new AiServiceException("The plan left some stories without a concept.", badAnswer: true);
            }

            if (string.IsNullOrWhiteSpace(book.Title) && !string.IsNullOrWhiteSpace(plan.Title))
            {
                book.Title = ColouringGenerator.Truncate(plan.Title, 200);
            }

            if (string.IsNullOrWhiteSpace(book.Subtitle) && !string.IsNullOrWhiteSpace(plan.Subtitle))
            {
                book.Subtitle = ColouringGenerator.Truncate(plan.Subtitle, 200);
            }

            var planned = new ColouringGenerator.PlannedBook(book.Title, book.Subtitle, heroes, plan.Blurb,
                (HistoryRules.IsHistory(book) ? [HistoryRules.CoverScene] : concepts).Select(c => new ColouringGenerator.PlannedPage(c, null, null)).ToList());
            var bible = await colouring.VisualBibleForAsync(book, planned, heroes, note, cancellationToken);

            // A story whose idea stayed keeps its facts and the owner's ticks: they are paid for.
            var known = HistoryRules.IsHistory(book) ? book.CurrentVersion?.StoryParts.Where(p => p.HistoryJson is not null).DistinctBy(p => p.Concept).ToDictionary(p => p.Concept, p => p.HistoryJson) : null;
            var version = new BookVersion
            {
                BookId = book.Id,
                Number = (book.Versions.Count == 0 ? 0 : book.Versions.Max(v => v.Number)) + 1,
                VisualBibleJson = bible.ToJson(),
                Notes = string.IsNullOrWhiteSpace(note) ? "Stories planned for Gate 1" : $"New plan: {note}",
                ManuscriptJson = result.Text,
                Hero = heroes.Length > 0 ? ColouringGenerator.Truncate(heroes, BookVersion.MaxHeroLength) : null,
                HelpsKids = plan.Helps.Count == 0 ? null : ColouringGenerator.Truncate(string.Join('\n', plan.Helps), BookVersion.MaxHelpsKidsLength),
                BackCoverText = plan.Blurb is null ? null : ColouringGenerator.Truncate(plan.Blurb, 1000),
                StoryParts = concepts.Select((c, i) => new StoryPart
                {
                    Number = i + 1,
                    Concept = ColouringGenerator.Truncate(c, StoryPart.MaxConceptLength),
                    HistoryJson = known?.GetValueOrDefault(ColouringGenerator.Truncate(c, StoryPart.MaxConceptLength)),
                }).ToList(),
            };
            version.RecordPrompt(new StoryPromptUse(template.Key, template.Version, result.Model));
            db.BookVersions.Add(version);
            book.Versions.Add(version);
            book.StatusNote = null;
            await db.SaveChangesAsync(cancellationToken);
            if (HistoryRules.IsHistory(book))
            {
                await researcher.LookUpMissingAsync(book, version, cancellationToken);
            }
        }
        catch (SpendLimitException ex)
        {
            await colouring.NoteAsync(book, ex.Message, cancellationToken);
        }
        catch (AiServiceException ex)
        {
            await colouring.StopAsync(book, ex, cancellationToken);
        }
    }

    /// <summary>One step of the story-by-story loop, queued after Gate 1 and after each of the owner's approvals. It
    /// does the next thing that needs no owner (draw the chart, write the current story's words, draw its pictures,
    /// or finish the book) and stops wherever the owner's OK is needed.</summary>
    public async Task GenerateAsync(Guid bookId, CancellationToken cancellationToken = default)
    {
        var book = await stories.LoadAsync(bookId, cancellationToken);
        if (book.Status is BookStatus.IdeaApproved or BookStatus.ChecksFailed)
        {
            book.MoveTo(BookStatus.Generating, "Drawing the story picture chart");
            await db.SaveChangesAsync(cancellationToken);
        }

        if (book.Status != BookStatus.Generating)
        {
            return;
        }

        var version = book.CurrentVersion ?? throw new InvalidOperationException("The book has no stories.");
        try
        {
            if (version.StoryChartAssetId is null)
            {
                await stories.DrawChartAsync(book, version, note: null, cancellationToken);
                return;
            }

            if (version.StoryChartApprovedAt is null)
            {
                book.StatusNote = StoryGenerator.ChartWaitingNote;
                await db.SaveChangesAsync(cancellationToken);
                return;
            }

            var part = StoryPartRules.Current(version.StoryParts);
            switch (part?.State)
            {
                case null:
                    await FinishAsync(book, version, cancellationToken);
                    return;
                case StoryPartState.Waiting when HistoryRules.IsHistory(book) && researcher.NotReady(part) is not null:
                    await WaitForFactsAsync(book, version, part, cancellationToken);
                    return;
                case StoryPartState.Waiting or StoryPartState.WritingWords:
                    await WriteStoryAsync(book, version, part, note: null, cancellationToken);
                    return;
                case StoryPartState.DrawingPictures:
                    await DrawPicturesAsync(book, version, part, cancellationToken);
                    return;
                default:
                    book.StatusNote = StoryPartRules.WaitingNote(part);
                    await db.SaveChangesAsync(cancellationToken);
                    return;
            }
        }
        catch (SpendLimitException ex)
        {
            await colouring.NoteAsync(book, ex.Message, cancellationToken);
        }
        catch (AiServiceException ex)
        {
            await colouring.StopAsync(book, ex, cancellationToken);
        }
    }

    /// <summary>A history story whose idea was changed after Gate 1: its new facts are looked up, and wait for the owner.</summary>
    private async Task WaitForFactsAsync(Book book, BookVersion version, StoryPart part, CancellationToken cancellationToken)
    {
        if (part.HistoryJson is null)
        {
            await researcher.LookUpMissingAsync(book, version, cancellationToken);
            if (part.HistoryJson is null)
            {
                // Stopped by a limit or the AI service; the note says why.
                return;
            }
        }

        book.StatusNote = HistoryRules.FactsWaitingNote(part.Number);
        db.Alerts.Add(new Alert
        {
            Level = AlertLevel.Info,
            BookId = book.Id,
            At = clock.GetUtcNow(),
            Message = $"The facts for story {part.Number} of \"{book.Title}\" are ready. Tick them before the story is written.",
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>The owner asked for one history story's facts again, or for those still missing.</summary>
    public async Task LookUpHistoryAsync(Guid bookId, int? number, string? note, CancellationToken cancellationToken = default)
    {
        var book = await stories.LoadAsync(bookId, cancellationToken);
        if (!HistoryRules.IsLookingUp(book) || book.CurrentVersion is not { } version)
        {
            return;
        }

        var resting = book.Status == BookStatus.Generating && StoryPartRules.Current(version.StoryParts) is { } current ? HistoryRules.FactsWaitingNote(current.Number) : null;
        if (version.StoryParts.FirstOrDefault(p => p.Number == number && p.State == StoryPartState.Waiting) is not { } part)
        {
            await researcher.LookUpMissingAsync(book, version, cancellationToken);
            book.StatusNote ??= resting;
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        try
        {
            await researcher.LookUpAsync(book, part, note, cancellationToken);
            book.StatusNote = resting;
        }
        catch (Exception ex) when (ex is AiServiceException or SpendLimitException)
        {
            // The facts the story had stay, with the owner's ticks.
            logger.LogWarning("The facts of story {Story} of book {BookId} were not looked up: {Reason}", number, bookId, ex.Message);
            book.StatusNote = resting;
            db.Alerts.Add(new Alert { Level = AlertLevel.Warning, BookId = book.Id, At = clock.GetUtcNow(), Message = $"Story {number}'s facts were not looked up: {ex.Message}" });
        }
        finally
        {
            if (HistoryRules.IsLookingUp(book))
            {
                book.StatusNote = resting;
            }

            await db.SaveChangesAsync(CancellationToken.None);
        }
    }

    /// <summary>The owner asked for the current story's words again with a note: a new version holds them.</summary>
    public async Task RewriteStoryAsync(Guid bookId, int number, string? note, CancellationToken cancellationToken = default)
    {
        var book = await stories.LoadAsync(bookId, cancellationToken);
        if (book.Status != BookStatus.Generating || book.CurrentVersion is not { } current
            || StoryPartRules.Current(current.StoryParts) is not { State: StoryPartState.WritingWords } part || part.Number != number)
        {
            return;
        }

        var next = current.CopyAsNext($"Story {number} written again" + (string.IsNullOrWhiteSpace(note) ? "" : $": {ColouringGenerator.Truncate(note.Trim(), 300)}"));
        db.BookVersions.Add(next);
        book.Versions.Add(next);
        await db.SaveChangesAsync(cancellationToken);
        try
        {
            await WriteStoryAsync(book, next, next.StoryParts.First(p => p.Number == number), note, cancellationToken);
        }
        catch (SpendLimitException ex)
        {
            await colouring.NoteAsync(book, ex.Message, cancellationToken);
        }
        catch (AiServiceException ex)
        {
            await colouring.StopAsync(book, ex, cancellationToken);
        }
    }

    /// <summary>The owner asked for one of the current story's pictures again with a note: a new version holds it,
    /// checked, and the story waits for the owner again.</summary>
    public async Task RedrawPictureAsync(Guid bookId, int pageNumber, string? note, CancellationToken cancellationToken = default)
    {
        var book = await stories.LoadAsync(bookId, cancellationToken);
        if (book.Status != BookStatus.Generating || book.CurrentVersion is not { } current
            || StoryPartRules.Current(current.StoryParts) is not { State: StoryPartState.DrawingPictures } part
            || current.Pages.FirstOrDefault(p => p.Number == pageNumber) is not { } old || old.StoryNumber != part.Number)
        {
            return;
        }

        var next = current.CopyAsNext($"Story {part.Number} picture on page {pageNumber} redrawn" + (string.IsNullOrWhiteSpace(note) ? "" : $": {ColouringGenerator.Truncate(note.Trim(), 300)}"));
        db.BookVersions.Add(next);
        book.Versions.Add(next);
        var page = next.Pages.First(p => p.Number == pageNumber);
        page.RedoCount++;
        await db.SaveChangesAsync(cancellationToken);
        try
        {
            var chart = await stories.ChartAsync(next, cancellationToken);
            try
            {
                await stories.DrawPageAsync(book, next, page, chart, note, AssetOrigins.Owner, cancellationToken);
            }
            catch (AiServiceException ex) when (ex.SafetyRefused)
            {
                // The earlier picture stays, and the try isn't counted.
                page.RedoCount--;
                await colouring.KeptPictureAsync(book, page, ex, cancellationToken);
            }

            await stories.CheckAllAsync(book, next, cancellationToken, part.Number);
            var nextPart = next.StoryParts.First(p => p.Number == part.Number);
            StoryPartRules.MoveTo(nextPart, StoryPartState.PicturesReady);
            book.StatusNote = StoryPartRules.WaitingNote(nextPart);
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (SpendLimitException ex)
        {
            await colouring.NoteAsync(book, ex.Message, cancellationToken);
        }
        catch (AiServiceException ex)
        {
            await colouring.StopAsync(book, ex, cancellationToken);
        }
    }

    /// <summary>Writes one story's words into <paramref name="version"/>, replacing any pages it had, checks them
    /// (safety, length, heroes and the kind's check, rewriting once if the kind's check fails), then waits for the
    /// owner.</summary>
    private async Task WriteStoryAsync(Book book, BookVersion version, StoryPart part, string? note, CancellationToken cancellationToken)
    {
        if (part.State != StoryPartState.WritingWords)
        {
            StoryPartRules.MoveTo(part, StoryPartState.WritingWords);
        }

        book.StatusNote = $"Writing story {part.Number} of {version.StoryParts.Count}";
        await db.SaveChangesAsync(cancellationToken);

        var options = await defaults.GetAsync(cancellationToken);
        var kind = options.KindFor(book.StoryKind);
        var outline = await editor.PlanAsync(book, new StoryPlanRequest(
            "short story in a collection",
            part.Concept + (string.IsNullOrWhiteSpace(note) ? "" : $" The owner asks for: {note.Trim()}"),
            string.IsNullOrWhiteSpace(version.Hero) ? "none" : version.Hero,
            kind, StoryPartRules.ClampPictures(options.CollectionPicturesPerStory), "Part", part.Number, Earlier(version, part),
            await history.WriterTextAsync(book, version, part.Number, cancellationToken)), cancellationToken);
        var written = await WriteAsync(book, version, part, kind, options.CollectionPicturesPerStory, note, outline.ForWriter, cancellationToken);
        var check = await KindCheckAsync(book, version, part, kind, written, cancellationToken);
        if (check is { Passed: false })
        {
            logger.LogInformation("Story {Story} of book {BookId} failed its kind check; writing it once more", part.Number, book.Id);
            written = await WriteAsync(book, version, part, kind, options.CollectionPicturesPerStory, $"The last try did not fit the book: {check.Detail}. Fix that.", outline.ForWriter, cancellationToken);
            check = await KindCheckAsync(book, version, part, kind, written, cancellationToken);
        }

        foreach (var old in version.Pages.Where(p => p.StoryNumber >= part.Number).ToList())
        {
            version.Pages.Remove(old);
            db.Pages.Remove(old);
        }

        var first = version.Pages.Count == 0 ? 1 : version.Pages.Max(p => p.Number) + 1;
        var pages = written.Parts.Select((p, i) => new Page
        {
            Number = first + i,
            StoryNumber = part.Number,
            Text = string.Join("\n\n", p.Paragraphs),
            Subject = ColouringGenerator.Truncate(p.Scene, 500),
        }).ToList();
        // Added on purpose: the pages carry their own ids, so EF would otherwise take them for existing rows.
        db.Pages.AddRange(pages);
        version.Pages.AddRange(pages);
        version.RecordOutline(outline.Outline);
        version.RecordPrompt(outline.Prompt);
        if (written.Prompt is { } prompt)
        {
            version.RecordPrompt(prompt);
        }

        if (written.Title is { Length: > 0 } title)
        {
            part.Title = ColouringGenerator.Truncate(title, StoryPart.MaxTitleLength);
        }

        stories.ApplyWordChecks(book, version);
        if (check is not null)
        {
            pages[0].Checks.Add(check);
        }

        // Saved before the check, which can take a while or be stopped by a spending limit.
        book.StatusNote = StoryReviewer.CheckingNote;
        await db.SaveChangesAsync(cancellationToken);
        version = await reviewer.CheckAsync(book, version, part.Number, next => stories.ApplyWordChecksAsync(book, next, cancellationToken), cancellationToken);
        part = version.StoryParts.First(p => p.Number == part.Number);

        StoryPartRules.MoveTo(part, StoryPartState.WordsReady);
        book.StatusNote = StoryPartRules.WaitingNote(part);
        db.Alerts.Add(new Alert
        {
            Level = AlertLevel.Info,
            BookId = book.Id,
            At = clock.GetUtcNow(),
            Message = $"Story {part.Number} of \"{book.Title}\" is written. Read it and approve it (or ask for changes) before its pictures are drawn.",
        });
        await db.SaveChangesAsync(cancellationToken);
        editor.Finish(book.Id);
    }

    /// <summary>The approved stories before this one and what happened in them, so nothing repeats.</summary>
    private static string Earlier(BookVersion version, StoryPart part)
    {
        var plan = version.StoryPlan;
        var earlier = version.StoryParts.Where(p => p.Number < part.Number && p.State == StoryPartState.Approved).OrderBy(p => p.Number)
            .Select(p => $"{p.Number}. {(p.Title.Length > 0 ? p.Title + ": " : "")}{p.Concept}"
                + (plan?.OutlineFor(p.Number) is { } o ? $" (what happened: {o.Challenge} {o.Ending})" : ""))
            .ToList();
        return earlier.Count == 0 ? "none yet" : string.Join("; ", earlier);
    }

    private async Task<WrittenCollectionStory> WriteAsync(Book book, BookVersion version, StoryPart part, StoryKind kind, int pictures, string? note, string outline, CancellationToken cancellationToken)
    {
        var template = await prompts.GetAsync("collection.write-story", cancellationToken);
        var (min, max) = StoryPartRules.WordRange(book.AgeRange);
        var values = new Dictionary<string, string>
        {
            ["number"] = part.Number.ToString(CultureInfo.InvariantCulture),
            ["total"] = version.StoryParts.Count.ToString(CultureInfo.InvariantCulture),
            ["kind"] = kind.Name,
            ["ageRange"] = book.AgeRange,
            ["tone"] = kind.Tone,
            ["concept"] = part.Concept,
            ["heroes"] = string.IsNullOrWhiteSpace(version.Hero) ? "none" : version.Hero,
            ["chart"] = string.Join(" ", version.StoryParts.OrderBy(p => p.Number).Select(p => p.Concept.TrimEnd('.') + ".")),
            ["earlier"] = Earlier(version, part),
            ["minWords"] = min.ToString(CultureInfo.InvariantCulture),
            ["maxWords"] = max.ToString(CultureInfo.InvariantCulture),
            ["pictures"] = StoryPartRules.ClampPictures(pictures).ToString(CultureInfo.InvariantCulture),
            ["note"] = string.IsNullOrWhiteSpace(note) ? "" : $"The owner asks for: {note.Trim()}",
            ["feelings"] = AgeProfile.Feelings(book.AgeRange),
            ["Language"] = book.Language,
        };
        var result = await editor.AskAsync(book, $"story {part.Number} words", template, values, outline,
            answer => StoryAnswer.CollectionStory(answer, StoryPartRules.ClampPictures(pictures)), cancellationToken);
        return ParseStory(result.Text, StoryPartRules.ClampPictures(pictures)) with { Prompt = new StoryPromptUse(template.Key, template.Version, result.Model, part.Number) };
    }

    /// <summary>The kind's extra check on a story's words. Null when the kind has no extra check.</summary>
    private async Task<PageCheck?> KindCheckAsync(Book book, BookVersion version, StoryPart part, StoryKind kind, WrittenCollectionStory story, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(kind.Check))
        {
            return null;
        }

        var template = await prompts.GetAsync("collection.story-check", cancellationToken);
        var values = new Dictionary<string, string>
        {
            ["ageRange"] = book.AgeRange,
            ["kind"] = kind.Name,
            ["check"] = kind.Check,
            ["story"] = ColouringGenerator.Truncate(string.Join("\n\n", story.Parts.SelectMany(p => p.Paragraphs)), 8000),
        };
        var result = await ai.PromptJsonAsync(book.Id, $"story {part.Number} kind check", template, values, await history.PeopleTextAsync(book, version, part.Number, cancellationToken), cancellationToken);
        var node = JsonNode.Parse(result.Text);
        var passed = node?["passed"] is JsonValue v && v.TryGetValue<bool>(out var p) && p;
        var notes = node?["notes"] is JsonValue n && n.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s) ? s.Trim() : passed ? "Fits the kind" : "Does not fit the kind";
        return new PageCheck { Name = StoryGenerator.KindCheck, Passed = passed, Detail = ColouringGenerator.Truncate(notes, 300) };
    }

    /// <summary>Draws every picture of the current story that has none yet, with the chart; checks them; redraws a
    /// failed picture once; then waits for the owner.</summary>
    private async Task DrawPicturesAsync(Book book, BookVersion version, StoryPart part, CancellationToken cancellationToken)
    {
        var chart = await stories.ChartAsync(version, cancellationToken);
        var pages = version.Pages.Where(p => p.StoryNumber == part.Number).OrderBy(p => p.Number).ToList();
        foreach (var page in ColouringGenerator.PagesToDraw(version, part.Number))
        {
            book.StatusNote = $"Drawing story {part.Number}: picture {pages.IndexOf(page) + 1} of {pages.Count}";
            await db.SaveChangesAsync(cancellationToken);
            try
            {
                await stories.DrawPageAsync(book, version, page, chart, note: null, AssetOrigins.First, cancellationToken);
            }
            catch (AiServiceException ex) when (ex.SafetyRefused)
            {
                await colouring.RefusedAsync(book, page, ex, cancellationToken);
                continue;
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        if (await colouring.StoppedByRefusalsAsync(book, version, cancellationToken))
        {
            return;
        }

        await stories.CheckAllAsync(book, version, cancellationToken, part.Number);
        var maxRedos = (await settings.GetSpendLimitsAsync(cancellationToken)).RedosPerPage;
        var failed = pages.Where(p => p.Flagged && p.CanAutoRedo(maxRedos) && StoryGenerator.PictureCheckFailed(p)).ToList();
        if (failed.Count > 0)
        {
            foreach (var page in failed)
            {
                // Doesn't use up the owner's redraws.
                page.AutoRedoCount++;
                var before = ReplacedPicture.Of(page);
                try
                {
                    await stories.CorrectPageAsync(book, version, page, chart, cancellationToken);
                }
                catch (AiServiceException ex) when (ex.SafetyRefused)
                {
                    // The first picture stays, with its failed check, and the owner decides.
                    await colouring.KeptPictureAsync(book, page, ex, cancellationToken);
                    continue;
                }

                ReplacedPicture.Remember(page, before);
                await db.SaveChangesAsync(cancellationToken);
            }

            await stories.CheckAllAsync(book, version, cancellationToken, part.Number);
        }

        StoryPartRules.MoveTo(part, StoryPartState.PicturesReady);
        book.StatusNote = StoryPartRules.WaitingNote(part);
        db.Alerts.Add(new Alert
        {
            Level = AlertLevel.Info,
            BookId = book.Id,
            At = clock.GetUtcNow(),
            Message = $"The pictures for story {part.Number} of \"{book.Title}\" are ready. Approve them (or redraw one) to go on to the next story.",
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Every story is approved: the cover picture, the print files, then Gate 2.</summary>
    private async Task FinishAsync(Book book, BookVersion version, CancellationToken cancellationToken)
    {
        if (version.CoverArtAssetId is null && (await defaults.GetAsync(cancellationToken)).ColourCover)
        {
            book.StatusNote = "Painting the cover picture";
            await db.SaveChangesAsync(cancellationToken);
            var chart = await stories.ChartAsync(version, cancellationToken);
            var art = await colouring.FirstCoverAsync(book, version, () => colouring.PaintCoverAsync(book, version, null, cancellationToken, "story.cover-art", chart is null ? null : [chart]));
            version.CoverArtAssetId = art?.Id;
            if (art?.CheckPassed == false)
            {
                version.CoverPageNumber ??= 1;
                db.Alerts.Add(new Alert
                {
                    Level = AlertLevel.Warning,
                    BookId = book.Id,
                    At = clock.GetUtcNow(),
                    Message = $"The cover picture for \"{book.Title}\" failed its check ({art.CheckNotes}). Story 1's first picture is on the cover for now; make another cover option in the cover editor.",
                });
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        book.StatusNote = "Laying out the print files";
        await db.SaveChangesAsync(cancellationToken);
        await stories.LayoutAsync(book, version, cancellationToken);
        var flagged = version.Pages.Count(p => p.Flagged);
        book.MoveTo(BookStatus.DraftReady, flagged == 0 ? null : $"{flagged} page(s) flagged by the checks");
        db.Alerts.Add(new Alert { Level = AlertLevel.Info, BookId = book.Id, At = clock.GetUtcNow(), Message = $"Every story is approved and the book is laid out: {book.Title}" });
        await db.SaveChangesAsync(cancellationToken);
    }

    internal static CollectionPlan ParsePlan(string json)
    {
        var node = JsonNode.Parse(json) ?? throw new AiServiceException("The plan came back empty.", badAnswer: true);
        var concepts = (node["concepts"] as JsonArray ?? []).Select(Text).Select(c => c ?? "").ToList();
        var helps = (node["helps"] as JsonArray ?? []).Select(Text).OfType<string>().Where(h => h.Length <= 80).Take(6).ToList();
        return new CollectionPlan(Text(node["title"]), Text(node["subtitle"]), Text(node["blurb"]), helps, concepts);
    }

    internal static WrittenCollectionStory ParseStory(string json, int pictures)
    {
        var node = JsonNode.Parse(json) ?? throw new AiServiceException("The story came back empty.", badAnswer: true);
        var parts = (node["parts"] as JsonArray ?? [])
            .OfType<JsonObject>()
            .Select(o => new WrittenPart(
                (o["paragraphs"] as JsonArray ?? []).Select(Text).OfType<string>().ToList(),
                Text(o["scene"]) ?? ""))
            .Where(p => p.Paragraphs.Count > 0 && p.Scene.Length > 0)
            .ToList();
        if (parts.Count == 0)
        {
            throw new AiServiceException("The story has no parts.", badAnswer: true);
        }

        // More parts than pictures: the extra paragraphs join the last picture's part.
        if (parts.Count > pictures)
        {
            var last = parts[pictures - 1];
            parts = [.. parts.Take(pictures - 1), last with { Paragraphs = [.. last.Paragraphs, .. parts.Skip(pictures).SelectMany(p => p.Paragraphs)] }];
        }

        return new WrittenCollectionStory(Text(node["title"]), parts);
    }

    private static string? Text(JsonNode? node) =>
        node is JsonValue v && v.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s) ? s.Trim() : null;

    internal sealed record CollectionPlan(string? Title, string? Subtitle, string? Blurb, List<string> Helps, List<string> Concepts);

    internal sealed record WrittenPart(List<string> Paragraphs, string Scene);

    internal sealed record WrittenCollectionStory(string? Title, List<WrittenPart> Parts)
    {
        /// <summary>The stored prompt and model that wrote it.</summary>
        public StoryPromptUse? Prompt { get; init; }
    }
}
