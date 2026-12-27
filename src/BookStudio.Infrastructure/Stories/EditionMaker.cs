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
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Stories;

/// <summary>
/// Makes an edition of a finished story book in another language (Phase 14 US5): the new book reuses every approved
/// picture and the approved story picture chart, so no page is drawn again. Only the words are translated, with the
/// <c>story.translate</c> prompt: one text call for a picture story, or one for the titles plus one per story for a
/// story collection. When the source's cover picture has its words painted in, the cover is painted again with the
/// translated words (one picture); otherwise the cover picture is reused too. The edition then lands at Gate 2 like
/// any other draft, and still passes Gates 2 and 3.
/// </summary>
public sealed class EditionMaker(
    BookStudioDbContext db,
    AiGateway ai,
    PromptLibrary prompts,
    StoryGenerator stories,
    ColouringGenerator colouring,
    HistoryGuide history,
    TimeProvider clock)
{
    /// <summary>The prompt and model of the last translation call, kept with the edition's version.</summary>
    private StoryPromptUse? translator;

    /// <summary>Translates the words and lays the edition out. Runs as the edition's Generating step, after the owner's
    /// "Make an edition" was recorded as its Gate 1 approval. Does nothing once the edition has a version.</summary>
    public async Task MakeAsync(Guid bookId, CancellationToken cancellationToken = default)
    {
        var book = await stories.LoadAsync(bookId, cancellationToken);
        if (book.EditionOfId is not { } sourceId || book.CurrentVersion is not null)
        {
            return;
        }

        if (book.Status is BookStatus.IdeaApproved or BookStatus.ChecksFailed)
        {
            book.MoveTo(BookStatus.Generating, $"Translating the words into {book.Language}");
            await db.SaveChangesAsync(cancellationToken);
        }

        if (book.Status != BookStatus.Generating)
        {
            return;
        }

        var source = await stories.LoadAsync(sourceId, cancellationToken);
        var original = source.CurrentVersion ?? throw new InvalidOperationException("The book the edition is made from has no pages.");
        try
        {
            var version = original.CopyAsNext($"{book.Language} edition of \"{source.Title}\" (version {original.Number}); the pictures are reused");
            version.BookId = book.Id;
            version.Number = 1;
            version.InteriorPdfPath = null;
            version.StoryPlanJson = version.StoryPlan is { } plan ? (plan with { Rewrites = [] }).ToJson() : null;
            version.CoverPdfPath = null;
            version.PrintablePdfPath = null;
            foreach (var page in version.Pages)
            {
                page.RedoCount = 0;
                page.AutoRedoCount = 0;
                page.RedoNote = null;
                page.RedoRequested = false;
                page.RedoSubject = null;
                page.Locked = false;
            }

            if (book.Type == BookType.StoryCollection)
            {
                await TranslateCollectionAsync(book, source, version, cancellationToken);
            }
            else
            {
                await TranslateStoryAsync(book, source, version, cancellationToken);

                // Every page's words are new, so nothing the owner accepted in the source's words carries over.
                foreach (var page in version.Pages)
                {
                    page.Checks = page.Checks.Select(c => StoryGenerator.WordChecks.Contains(c.Name) ? c with { Overridden = false, OverrideNote = null } : c).ToList();
                }
            }

            version.RecordPrompt(translator ?? throw new InvalidOperationException("Nothing was translated."));

            db.BookVersions.Add(version);
            book.Versions.Add(version);
            stories.ApplyWordChecks(book, version);
            await db.SaveChangesAsync(cancellationToken);

            if (version.UsesCoverArt && await PaintedCoverAsync(version, cancellationToken))
            {
                // The source's cover has its words painted in, in the source's language: paint it again with the
                // translated words. The cover check reads them back.
                book.StatusNote = "Painting the cover picture with the new words";
                await db.SaveChangesAsync(cancellationToken);
                var chart = await stories.ChartAsync(version, cancellationToken);
                var art = await colouring.PaintCoverAsync(book, version, null, cancellationToken, book.Type == BookType.Comic ? "comic.cover-art" : "story.cover-art", chart is null ? null : [chart]);
                version.CoverArtAssetId = art.Id;
                if (art.CheckPassed == false)
                {
                    version.CoverPageNumber = 1;
                    db.Alerts.Add(new Alert
                    {
                        Level = AlertLevel.Warning,
                        BookId = book.Id,
                        At = clock.GetUtcNow(),
                        Message = $"The cover picture for \"{book.Title}\" failed its check ({art.CheckNotes}). The first picture is on the cover for now; make another cover option in the cover editor.",
                    });
                }

                await db.SaveChangesAsync(cancellationToken);
            }

            book.StatusNote = "Laying out the print files";
            await db.SaveChangesAsync(cancellationToken);
            await stories.LayoutAsync(book, version, cancellationToken);
            var flagged = version.Pages.Count(p => p.Flagged);
            book.MoveTo(BookStatus.DraftReady, flagged == 0 ? null : $"{flagged} page(s) flagged by the checks");
            db.Alerts.Add(new Alert { Level = AlertLevel.Info, BookId = book.Id, At = clock.GetUtcNow(), Message = $"{book.Language} edition ready for review: {book.Title}" });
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

    /// <summary>A picture story: one call for the title, blurb, helps, talk questions and every page.</summary>
    private async Task TranslateStoryAsync(Book book, Book source, BookVersion version, CancellationToken cancellationToken)
    {
        var pages = version.Pages.OrderBy(p => p.Number).ToList();

        // A comic's words are inside each page's panels: every narration, bubble and sound word is one text, and the
        // app letters the translations on the same panels.
        var comics = pages.Select(p => book.Type == BookType.Comic ? BookStudio.Core.Comics.ComicPageSpec.Parse(p.Text) : null).ToList();
        var texts = pages.Select((p, i) => comics[i] is { } c ? c.Texts() : [p.Text]).ToList();
        var translated = await TranslateAsync(book, new Words(
            source.Title,
            source.Subtitle,
            version.BackCoverText,
            Lines(version.HelpsKids),
            [.. StoryGenerator.TalkQuestions(version.ManuscriptJson)],
            [.. texts.SelectMany(t => t)]), cancellationToken);
        var at = 0;
        for (var i = 0; i < pages.Count; i++)
        {
            var mine = translated.Texts.Skip(at).Take(texts[i].Count).ToList();
            at += texts[i].Count;
            pages[i].Text = comics[i] is { } comic ? comic.WithTexts(mine).ToJson() : mine[0];
        }

        ApplyBookWords(book, version, translated);
        version.ManuscriptJson = JsonSerializer.Serialize(new { title = translated.Title, subtitle = translated.Subtitle, blurb = translated.Blurb, helps = translated.Helps, talk = translated.Talk }, JsonOptions);
    }

    /// <summary>A story collection: one call for the book's words and the story titles, then one per story.</summary>
    private async Task TranslateCollectionAsync(Book book, Book source, BookVersion version, CancellationToken cancellationToken)
    {
        var parts = version.StoryParts.OrderBy(s => s.Number).ToList();
        var titles = await TranslateAsync(book, new Words(
            source.Title,
            source.Subtitle,
            version.BackCoverText,
            Lines(version.HelpsKids),
            [],
            [.. parts.Select(s => s.Title.Length > 0 ? s.Title : s.Concept)]), cancellationToken, await history.PeopleTextAsync(book, version, null, cancellationToken));
        for (var i = 0; i < parts.Count; i++)
        {
            parts[i].Title = ColouringGenerator.Truncate(titles.Texts[i], 120);
        }

        ApplyBookWords(book, version, titles);
        foreach (var part in parts)
        {
            var pages = version.Pages.Where(p => p.StoryNumber == part.Number).OrderBy(p => p.Number).ToList();
            if (pages.Count == 0)
            {
                continue;
            }

            book.StatusNote = $"Translating story {part.Number} of {parts.Count}";
            await db.SaveChangesAsync(cancellationToken);
            // A history story's "What is true" page is part of the book.
            var facts = part.History?.Ticked ?? [];
            var story = await TranslateAsync(book, new Words(null, null, null, [], [], [.. pages.Select(p => p.Text), .. facts.Select(f => f.Text)]), cancellationToken, await history.PeopleTextAsync(book, version, part.Number, cancellationToken));
            for (var i = 0; i < pages.Count; i++)
            {
                pages[i].Text = story.Texts[i];
            }

            if (part.History is { } sheet)
            {
                part.HistoryJson = (sheet with { Facts = [.. facts.Select((f, i) => f with { Text = story.Texts[pages.Count + i] })] }).ToJson();
            }
        }

        version.ManuscriptJson = JsonSerializer.Serialize(new { title = titles.Title, subtitle = titles.Subtitle, blurb = titles.Blurb, helps = titles.Helps, concepts = parts.Select(p => p.Title) }, JsonOptions);
    }

    private static void ApplyBookWords(Book book, BookVersion version, Words translated)
    {
        if (!string.IsNullOrWhiteSpace(translated.Title))
        {
            book.Title = ColouringGenerator.Truncate(translated.Title, 200);
        }

        book.Subtitle = string.IsNullOrWhiteSpace(translated.Subtitle) ? book.Subtitle : ColouringGenerator.Truncate(translated.Subtitle, 200);
        if (!string.IsNullOrWhiteSpace(translated.Blurb))
        {
            version.BackCoverText = ColouringGenerator.Truncate(translated.Blurb, 1000);
        }

        if (translated.Helps.Count > 0)
        {
            version.HelpsKids = ColouringGenerator.Truncate(string.Join('\n', translated.Helps), BookVersion.MaxHelpsKidsLength);
        }
    }

    /// <summary>One <c>story.translate</c> call. Every text must come back, in order; anything else stops the book with
    /// the reason, so a page is never left in the wrong language.</summary>
    private async Task<Words> TranslateAsync(Book book, Words source, CancellationToken cancellationToken, string extra = "")
    {
        var template = await prompts.GetAsync("story.translate", cancellationToken);
        var values = new Dictionary<string, string>
        {
            ["ageRange"] = book.AgeRange,
            ["language"] = book.Language,
            ["count"] = source.Texts.Count.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["source"] = JsonSerializer.Serialize(new { title = source.Title, subtitle = source.Subtitle, blurb = source.Blurb, helps = source.Helps, talk = source.Talk, texts = source.Texts }, JsonOptions),
        };
        var result = await ai.PromptJsonAsync(book.Id, "translation", template, values, extra, cancellationToken);
        var answer = Parse(result.Text);
        if (answer.Texts.Count != source.Texts.Count || answer.Texts.Any(t => t.Length == 0))
        {
            throw new AiServiceException($"The translation came back with {answer.Texts.Count} of {source.Texts.Count} texts. Try again.", badAnswer: true);
        }

        translator = new StoryPromptUse(template.Key, template.Version, result.Model);
        return answer;
    }

    internal static Words Parse(string json)
    {
        var root = JsonNode.Parse(json) as JsonObject ?? throw new AiServiceException("The translation wasn't a JSON object.", badAnswer: true);
        return new Words(
            Text(root["title"]),
            Text(root["subtitle"]),
            Text(root["blurb"]),
            List(root["helps"]),
            List(root["talk"]),
            List(root["texts"]));
    }

    private async Task<bool> PaintedCoverAsync(BookVersion version, CancellationToken cancellationToken) =>
        version.CoverArtAssetId is { } id
        && await db.Assets.FindAsync([id], cancellationToken) is { } art
        && CoverLayoutPrompt.HasPaintedWords(art.Prompt);

    private static List<string> Lines(string? text) =>
        [.. (text ?? "").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)];

    private static List<string> List(JsonNode? node) =>
        node is JsonArray array ? [.. array.Select(x => x?.GetValueKind() == JsonValueKind.String ? x.GetValue<string>().Trim() : "")] : [];

    private static string? Text(JsonNode? node) =>
        node?.GetValueKind() == JsonValueKind.String && node.GetValue<string>().Trim() is { Length: > 0 } text ? text : null;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>The words of a book (or one story) to translate, and the translation.</summary>
    internal sealed record Words(string? Title, string? Subtitle, string? Blurb, List<string> Helps, List<string> Talk, List<string> Texts);
}
