using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Money;
using BookStudio.Core.Prompts;
using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BookStudio.Infrastructure.Stories;

/// <summary>Checks a written story before the owner reads it (Phase 23): the AI safety check, the AI review in eight
/// parts and, for a new draft, at most one rewrite of its weak pages. The story is saved before this starts, and a check
/// that fails or is stopped by a spending limit never loses it: the report then asks for the owner's own review.</summary>
public sealed class StoryReviewer(
    BookStudioDbContext db,
    StoryEditor editor,
    PromptLibrary prompts,
    BookDefaultsStore defaults,
    HistoryGuide history,
    IOptions<HistoryOptions> historyOptions,
    TimeProvider clock,
    ILogger<StoryReviewer> logger)
{
    public const string CheckingNote = StoryReview.CheckingNote;

    public static bool IsChecking(Book book) => book.StatusNote == CheckingNote;

    /// <summary>The story is being checked, a page's words improved, or a history book's facts looked up: nothing about it can be decided or changed.</summary>
    public static bool IsBusy(Book book) => IsChecking(book) || WordImprovement.IsWorking(book) || HistoryRules.IsLookingUp(book) || BookLook.IsUpdating(book);

    /// <summary>Stops a change while <see cref="IsBusy"/>.</summary>
    public static void EnsureNotBusy(Book book)
    {
        if (IsBusy(book))
        {
            throw new InvalidOperationException(IsChecking(book)
                ? "The story is still being checked. Wait a moment, then try again."
                : BookLook.IsUpdating(book) ? "The book is still being updated. Wait a moment, then try again."
                : HistoryRules.IsLookingUp(book) ? "The facts are still being looked up. Wait a moment, then try again."
                : "A page's words are still being improved. Wait a moment, then try again.");
        }
    }

    /// <summary>Checks one story and saves the review with <paramref name="version"/>. Returns the version to go on
    /// with: the same one, or a new one when weak pages were improved.</summary>
    /// <param name="wordChecks">Works out the word checks of a rewritten version. Null: the story is only checked,
    /// never changed.</param>
    public async Task<BookVersion> CheckAsync(Book book, BookVersion version, int? storyNumber, Func<BookVersion, Task>? wordChecks, CancellationToken cancellationToken)
    {
        var options = await defaults.GetAsync(cancellationToken);
        var known = version.StoryReviews.For(storyNumber);
        var review = await ReviewAsync(book, version, storyNumber, options, cancellationToken);
        if (review.Safe is null && known?.Safe == false)
        {
            // The new safety check did not run, so what the last one found still holds the story.
            review = review with { Safe = false, SafetyIssues = known.SafetyIssues, UnsafePages = known.UnsafePages };
        }

        version.StoryReviewJson = version.StoryReviews.With(review).ToJson();
        await db.SaveChangesAsync(cancellationToken);

        if (wordChecks is null || !review.Complete)
        {
            return version;
        }

        var weak = WeakPages(book, version, review, options);
        if (weak.Count == 0)
        {
            return version;
        }

        BookVersion next;
        StoryReview again;
        try
        {
            next = await ImproveAsync(book, version, storyNumber, weak, options, cancellationToken);
            await wordChecks(next);
            again = await ReviewAsync(book, next, storyNumber, options, cancellationToken);
        }
        catch (Exception ex) when (ex is AiServiceException or SpendLimitException)
        {
            logger.LogWarning("The weak pages of book {BookId} were not improved: {Reason}", book.Id, ex.Message);
            return version;
        }

        if (!IsBetter(options.StoryScoring, version, review, next, again, storyNumber))
        {
            logger.LogInformation("The improved pages of book {BookId} were not better, so the first words stay", book.Id);
            return version;
        }

        next.Number = book.Versions.Max(v => v.Number) + 1;
        next.StoryReviewJson = next.StoryReviews.With(again with { ImprovedPages = [.. weak.Keys.Order()] }).ToJson();
        db.BookVersions.Add(next);
        book.Versions.Add(next);
        await db.SaveChangesAsync(cancellationToken);
        return next;
    }

    /// <summary>The safety check, then the review. Each is recorded on its own, so a safety answer is kept even when the
    /// review fails.</summary>
    private async Task<StoryReview> ReviewAsync(Book book, BookVersion version, int? storyNumber, BookDefaults options, CancellationToken cancellationToken)
    {
        var pages = version.StoryPages(storyNumber);
        var numbers = pages.Select(p => p.Number).ToList();
        var review = new StoryReview
        {
            StoryNumber = storyNumber,
            Words = StoryReview.Fingerprint(pages.Select(PageText.Of)),
            At = clock.GetUtcNow(),
        };
        var story = string.Join("\n", pages.Select(StoryWords.Describe));
        var purpose = storyNumber is { } n ? $"story {n}" : "story";
        try
        {
            var safety = await prompts.GetAsync("check.text-safety", cancellationToken);
            var title = version.StoryParts.FirstOrDefault(p => p.Number == storyNumber)?.Title ?? $"{book.Title}. {book.Subtitle}. {version.BackCoverText}";
            var answer = await editor.AskAsync(book, $"{purpose} safety check", safety, new Dictionary<string, string>
            {
                ["ageRange"] = book.AgeRange,
                ["text"] = $"{title}\n{story}\nPictures: {string.Join(" ", pages.Select(p => $"Page {p.Number}: {StoryWords.Scene(p)}"))}",
            }, await history.PeopleTextAsync(book, version, storyNumber, cancellationToken), _ => [], cancellationToken);
            review = review.WithSafety(answer.Text, numbers);
            review = await CheckFactsAsync(book, version, storyNumber, review, cancellationToken);

            var template = await prompts.GetAsync("story.review", cancellationToken);
            var scores = await editor.AskAsync(book, $"{purpose} review", template, new Dictionary<string, string>
            {
                ["ageRange"] = book.AgeRange,
                ["style"] = AgeProfile.For(book.AgeRange, options.AgeProfiles).ForWriter(),
                ["feelings"] = AgeProfile.Feelings(book.AgeRange),
                ["kind"] = (HistoryRules.IsHistory(book) ? options.KindFor(book.StoryKind) : options.KindNamed(book.StoryKind)) is { } kind ? $"{kind.Name}: {kind.Tone}" : "any",
                ["outline"] = version.StoryPlan?.OutlineFor(storyNumber)?.ForWriter("Page") ?? "none",
                ["story"] = story,
                ["Language"] = book.Language,
            }, extra: null, StoryReview.ScoreProblems, cancellationToken);
            return review with { Scores = StoryReview.ReadScores(scores.Text, numbers) };
        }
        catch (Exception ex) when (ex is AiServiceException or SpendLimitException)
        {
            logger.LogWarning("The story check of book {BookId} did not finish: {Reason}", book.Id, ex.Message);
            return review with { NotDone = ex.Message };
        }
    }

    /// <summary>In a history story, compares the words with the facts the owner ticked (one paid call). Other stories come
    /// back as they were.</summary>
    internal async Task<StoryReview> CheckFactsAsync(Book book, BookVersion version, int? storyNumber, StoryReview review, CancellationToken cancellationToken)
    {
        if (!HistoryRules.IsHistory(book))
        {
            return review;
        }

        var pages = version.StoryPages(storyNumber);
        var template = await prompts.GetAsync("history.fact-check", cancellationToken);
        var answer = await editor.AskAsync(book, $"story {storyNumber} fact check", template, new Dictionary<string, string>
        {
            ["people"] = HistoryGuide.People(version, storyNumber),
            ["facts"] = HistoryGuide.Facts(version, storyNumber),
            ["story"] = string.Join("\n", pages.Select(StoryWords.Describe)),
        }, extra: null, _ => [], cancellationToken);
        var found = pages.Select(p => (p.Number, Name: HistoryRules.NeverUsed(StoryWords.Plain(p), historyOptions.Value))).Where(f => f.Name is not null)
            .Select(f => new FactProblem(f.Number, $"\"{f.Name}\" is a name the law keeps out of commercial books."));
        return review.WithFacts(answer.Text, [.. pages.Select(PageText.Of)], found);
    }

    /// <summary>The pages worth one rewrite, with what is wrong on each: unsafe pages and pages that say more than the facts first, then pages that failed a
    /// word check, then those named by a part of the review below the pass limit. At most half of the story, plus every
    /// unsafe or untrue page.</summary>
    internal static Dictionary<int, string> WeakPages(Book book, BookVersion version, StoryReview review, BookDefaults options)
    {
        var pages = version.StoryPages(review.StoryNumber);
        var weak = new Dictionary<int, List<string>>();
        void Add(int page, string problem)
        {
            if (problem.Length > 0)
            {
                (weak.TryGetValue(page, out var list) ? list : weak[page] = []).Add(problem);
            }
        }

        if (review.Safe == false)
        {
            foreach (var page in review.UnsafePages)
            {
                Add(page, "not safe for children: " + string.Join("; ", review.SafetyIssues));
            }
        }

        foreach (var page in pages.Where(p => p.SafetyFailed))
        {
            Add(page.Number, "not safe for children: " + page.Checks.First(c => c is { Name: "Safe subject", Failed: true }).Detail);
        }

        foreach (var problem in review.FactProblems)
        {
            Add(problem.Page ?? pages[0].Number, "not in the facts: " + problem.Text);
        }

        var most = weak.Count + (pages.Count + 1) / 2;
        foreach (var page in pages.Where(p => p.Checks.Any(c => c is { Name: "Words fit the age", Failed: true })))
        {
            Add(page.Number, page.Checks.First(c => c is { Name: "Words fit the age", Failed: true }).Detail ?? "");
        }

        var numbers = pages.Select(p => p.Number).ToHashSet();
        foreach (var finding in StoryChecks.For(book, version, options.AgeProfiles)
            .Where(f => f.Page is { } p && numbers.Contains(p) && f.Name == StoryChecks.RepeatedParagraph))
        {
            Add(finding.Page!.Value, $"{finding.Name}: {finding.Detail}");
        }

        foreach (var score in review.Scores.Where(s => s.Score < options.StoryScoring.PassFrom && s.Issue.Length > 0).OrderBy(s => s.Score))
        {
            foreach (var page in score.Pages ?? [])
            {
                Add(page, $"{score.Part}: {score.Issue} {score.Suggestion}".Trim());
            }
        }

        return weak.Take(most).ToDictionary(w => w.Key, w => string.Join("; ", w.Value));
    }

    /// <summary>A copy of the version with new words on the weak pages only. It is not saved yet.</summary>
    private async Task<BookVersion> ImproveAsync(Book book, BookVersion version, int? storyNumber, Dictionary<int, string> weak, BookDefaults options, CancellationToken cancellationToken)
    {
        var pages = version.StoryPages(storyNumber);
        var asked = pages.Where(p => weak.ContainsKey(p.Number)).ToList();
        var (template, answer) = await AskForWordsAsync(book, version, storyNumber, storyNumber is { } n ? $"story {n} weak pages" : "story weak pages",
            string.Join("\n", asked.Select(p => $"Page {p.Number}: {weak[p.Number]}")), options, json => Problems(json, asked), cancellationToken);

        var lines = Lines(answer.Text);
        var next = version.CopyAsNext("Weak pages improved automatically: " + string.Join(", ", asked.Select(p => p.Number.ToString(CultureInfo.InvariantCulture))));
        foreach (var page in next.Pages.Where(p => weak.ContainsKey(p.Number)))
        {
            page.Text = StoryWords.Replace(page, lines[page.Number]);
        }

        next.RecordPrompt(new StoryPromptUse(template.Key, template.Version, answer.Model, storyNumber));
        return next;
    }

    /// <summary>New lines for one page, as the owner asked. An answer that changes nothing or doesn't fit the page is
    /// asked for once more.</summary>
    internal async Task<(PromptTemplate Template, string Model, List<string> Lines)> RewriteAsync(Book book, BookVersion version, Page page, ImproveRequest request, CancellationToken cancellationToken)
    {
        var options = await defaults.GetAsync(cancellationToken);
        var (template, answer) = await AskForWordsAsync(book, version, page.StoryNumber, $"page {page.Number} words", WordImprovement.Instruction(request), options,
            json => Problems(json, [page]) is { Count: > 0 } problems ? problems
                : WordImprovement.Problem(page, request, Lines(json)[page.Number], book.AgeRange) is { } problem ? [problem] : [], cancellationToken);
        return (template, answer.Model, Lines(answer.Text)[page.Number]);
    }

    private async Task<(PromptTemplate Template, StoryStep Answer)> AskForWordsAsync(Book book, BookVersion version, int? storyNumber, string purpose, string changes,
        BookDefaults options, Func<string, IReadOnlyList<string>> check, CancellationToken cancellationToken)
    {
        var template = await prompts.GetAsync("story.improve", cancellationToken);
        var answer = await editor.AskAsync(book, purpose, template, new Dictionary<string, string>
        {
            ["ageRange"] = book.AgeRange,
            ["style"] = AgeProfile.For(book.AgeRange, options.AgeProfiles).ForWriter(),
            ["feelings"] = AgeProfile.Feelings(book.AgeRange),
            ["outline"] = version.StoryPlan?.OutlineFor(storyNumber)?.ForWriter("Page") ?? "none",
            ["story"] = string.Join("\n", version.StoryPages(storyNumber).Select(StoryWords.Describe)),
            ["changes"] = changes,
            ["limit"] = book.Type switch
            {
                BookType.Comic => $"at most {BookStudio.Core.Comics.ComicRules.LimitsFor(book.AgeRange, options.ComicLimits).WordsPerBubble} words in a bubble",
                BookType.StoryCollection => "about as many words as now",
                _ => $"at most {StoryRules.MaxWordsPerPage(book.AgeRange)} words on a page",
            },
            ["Language"] = book.Language,
        }, await history.WriterTextAsync(book, version, storyNumber, cancellationToken), check, cancellationToken);
        return (template, answer);
    }

    internal static IReadOnlyList<string> Problems(string json, IReadOnlyList<Page> asked)
    {
        Dictionary<int, List<string>> lines;
        try
        {
            lines = Lines(json);
        }
        catch (JsonException)
        {
            return ["the answer is not JSON"];
        }

        var problems = asked.Where(p => !lines.ContainsKey(p.Number)).Select(p => $"page {p.Number} is missing").ToList();
        problems.AddRange(lines.Keys.Where(n => asked.All(p => p.Number != n)).Select(n => $"page {n} was not asked for"));
        problems.AddRange(asked.Where(p => lines.ContainsKey(p.Number)).Select(p => StoryWords.Problem(p, lines[p.Number])).OfType<string>());
        return problems;
    }

    private static Dictionary<int, List<string>> Lines(string json)
    {
        var result = new Dictionary<int, List<string>>();
        foreach (var page in ((JsonNode.Parse(json) as JsonObject)?["pages"] as JsonArray ?? []).OfType<JsonObject>())
        {
            if (page["number"] is JsonValue v && v.TryGetValue<int>(out var number))
            {
                result[number] = (page["lines"] as JsonArray ?? []).Select(l => l is JsonValue t && t.TryGetValue<string>(out var s) ? s : "").ToList();
            }
        }

        return result;
    }

    /// <summary>New words are used only when their own check finished and nothing got worse.</summary>
    private static bool IsBetter(ReviewScoring scoring, BookVersion before, StoryReview first, BookVersion after, StoryReview second, int? storyNumber)
    {
        static int Failed(BookVersion v, int? story) => v.StoryPages(story).Sum(p => p.Checks.Count(c => c.Failed));
        if (!second.Complete || Failed(after, storyNumber) > Failed(before, storyNumber))
        {
            return false;
        }

        return first.Safe != second.Safe ? second.Safe == true
            : first.FactsOk != second.FactsOk ? second.FactsOk == true
            : scoring.Score(second) >= scoring.Score(first);
    }

    /// <summary>Ends the check: the note goes, unless the owner asked for something else meanwhile.</summary>
    public async Task FinishAsync(Book book, string? note, CancellationToken cancellationToken)
    {
        editor.Finish(book.Id);
        await db.Entry(book).ReloadAsync(cancellationToken);
        if (IsChecking(book))
        {
            book.StatusNote = note;
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
