using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Money;
using BookStudio.Core.Planning;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Jobs;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Publishing;
using BookStudio.Infrastructure.Stories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BookStudio.Infrastructure.Planning;

/// <summary>Searches the web for one rising topic that suits a children's book. The AI finds topics; the app keeps only
/// pages the search really opened, applies its own rules and suggests the best topic that is left. It starts no book.</summary>
public sealed class TrendFinder(
    BookStudioDbContext db,
    AiGateway ai,
    PromptLibrary prompts,
    ContentSafety safety,
    IncomePlanner planner,
    ProfitCalculator profits,
    Publisher publisher,
    BookJobLock locks,
    IOptions<TrendOptions> options,
    TimeProvider clock)
{
    public const string PromptKey = "trend.find";

    /// <summary>What the calls are for, on the Money page.</summary>
    public const string Purpose = "daily topic";

    /// <summary>The lock that lets only one search run at a time.</summary>
    private static readonly Guid LockId = new("0193fd00-0000-7000-8000-7472656e6473");

    /// <summary>"Find one now". Returns null, without a paid call, while enough topics wait for the owner.</summary>
    public async Task<TrendRun?> FindNowAsync(CancellationToken cancellationToken = default)
    {
        await using var held = await locks.AcquireAsync(LockId, TimeSpan.FromMinutes(5), cancellationToken);
        if (await db.BookProposals.CountAsync(p => p.Status == ProposalStatus.Waiting && p.Source == ProposalSource.Trend, cancellationToken) >= options.Value.MaxWaiting)
        {
            return null;
        }

        // Written down before the paid call, so a search that is cut off is still on the list.
        var now = clock.GetUtcNow();
        var run = new TrendRun { Day = TrendRules.DayInIndia(now), ByHand = true, StartedAt = now };
        db.TrendRuns.Add(run);
        await db.SaveChangesAsync(cancellationToken);
        try
        {
            await SearchAsync(run, now, cancellationToken);
        }
        catch (Exception ex) when (ex is SpendLimitException or AiServiceException)
        {
            run.Outcome = TrendOutcome.Failed;
            run.Note = IncomePlanner.Cut(ex.Message, TrendRun.MaxNoteLength);
        }

        run.CostInr = await db.Costs.Where(c => c.BookId == null && c.At >= now && c.Purpose.StartsWith(Purpose)).SumAsync(c => c.AmountInr, CancellationToken.None);
        await db.SaveChangesAsync(CancellationToken.None);
        return run;
    }

    /// <summary>The most one search can cost, in rupees, shown before "Find one now".</summary>
    public async Task<decimal> EstimateInrAsync(CancellationToken cancellationToken = default)
    {
        var template = await prompts.GetAsync(PromptKey, cancellationToken);
        return ai.EstimateInr(new TextRequest(PromptKey, template.Text + new string('x', 2000), new Dictionary<string, string>(),
            MaxOutputTokens: template.MaxOutputTokens ?? AiGateway.DefaultJsonTokens) { WebSearch = true });
    }

    /// <summary>The searches of the last 30 days, newest first.</summary>
    public async Task<IReadOnlyList<TrendRun>> RecentAsync(CancellationToken cancellationToken = default)
    {
        var since = clock.GetUtcNow().AddDays(-30);
        return await db.TrendRuns.AsNoTracking().Where(r => r.StartedAt >= since).OrderByDescending(r => r.StartedAt).ToListAsync(cancellationToken);
    }

    private async Task SearchAsync(TrendRun run, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var limits = options.Value;
        var slot = await publisher.NextFreeSlotAsync(Store.Kdp, BookFormat.Paperback, cancellationToken);
        var mustLast = TrendRules.MustLastUntil(slot, limits);
        var used = await UsedTopicsAsync(now, cancellationToken);
        var titles = await planner.KnownTitlesAsync(now, cancellationToken);
        var template = await prompts.GetAsync(PromptKey, cancellationToken);
        var values = new Dictionary<string, string>
        {
            ["today"] = Long(run.Day),
            ["lastsUntil"] = Long(mustLast),
            ["types"] = string.Join(", ", limits.Types),
            ["topics"] = used.Count == 0 ? "none" : string.Join("; ", used.Take(100)),
            ["titles"] = titles.Count == 0 ? "none" : string.Join("; ", titles.Take(100)),
        };
        var answer = await ai.PromptJsonAsync(null, Purpose, template, values, cancellationToken: cancellationToken, check: Problems, webSearch: true);

        var refused = new List<string>();
        foreach (var found in Read(answer))
        {
            var type = Enum.Parse<BookType>(found.Type, ignoreCase: true);
            var pages = limits.PagesFor(type);
            var profit = (await profits.ForTypeAsync(type, pages, cancellationToken: cancellationToken)).Max(p => p.Profit?.KeepInr);
            var reason = TrendRules.Refuse(found.Trend, mustLast, used, profit, limits)
                ?? (titles.Any(t => IncomePlanner.Same(t, found.Title)) ? "a book with this title exists or was turned down" : null)
                ?? (safety.Check(string.Join(". ", found.Trend.Topic, found.Trend.Search, found.Title, found.Idea, found.Theme, found.Buyer, found.Why)).Count > 0 ? "not suitable for a children's book" : null);
            if (reason is not null)
            {
                refused.Add($"{found.Trend.Topic}: {reason}");
                continue;
            }

            var websites = found.Trend.Pages.Select(p => TrendRules.Website(p.Url)).Distinct().Count();
            var proposal = new BookProposal
            {
                Source = ProposalSource.Trend,
                Type = type,
                Title = IncomePlanner.Cut(found.Title, 200),
                Idea = IncomePlanner.Cut(found.Idea, BookProposal.MaxTextLength),
                Theme = IncomePlanner.Cut(found.Theme, 200),
                AgeRange = found.AgeRange.Trim(),
                PageCount = pages,
                Buyer = IncomePlanner.Cut(found.Buyer, BookProposal.MaxTextLength),
                Why = IncomePlanner.Cut(found.Why, BookProposal.MaxTextLength),
                Risk = IncomePlanner.Cut(found.Risk, BookProposal.MaxTextLength),
                Evidence = $"A guess. {websites} websites write about this topic. How many people search for it, and what rival books sell, is not known.",
                TrendJson = found.Trend.ToJson(),
                CreatedAt = now,
            };
            db.BookProposals.Add(proposal);
            run.Outcome = TrendOutcome.Found;
            run.Note = IncomePlanner.Cut(found.Trend.Topic, TrendRun.MaxNoteLength);
            run.ProposalId = proposal.Id;
            return;
        }

        run.Outcome = TrendOutcome.Nothing;
        run.Note = IncomePlanner.Cut(refused.Count == 0 ? "The search found nothing that is good enough." : string.Join("; ", refused) + ".", TrendRun.MaxNoteLength);
    }

    private async Task<List<string>> UsedTopicsAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var since = now.AddDays(-options.Value.RememberDays);
        var saved = await db.BookProposals.Where(p => p.Source == ProposalSource.Trend && p.CreatedAt >= since)
            .OrderByDescending(p => p.CreatedAt).Select(p => p.TrendJson).ToListAsync(cancellationToken);
        return [.. saved.Select(j => TrendTopic.FromJson(j)?.Topic).OfType<string>()];
    }

    /// <summary>What makes the whole answer unusable, so it is asked for once more. A topic that only breaks a rule is
    /// left out instead: asking again for that would be paid twice.</summary>
    private List<string> Problems(string text)
    {
        var problems = new List<string>();
        foreach (var o in Items(text))
        {
            if (!options.Value.Types.Any(t => IncomePlanner.Same(t.ToString(), Text(o["type"]))))
            {
                problems.Add($"\"{Text(o["type"])}\" is not an allowed book type");
            }

            if (!IncomePlanner.Ages().IsMatch(Text(o["ageRange"])))
            {
                problems.Add($"ages \"{Text(o["ageRange"])}\" must be a child age range such as 4-8");
            }

            if (Text(o["until"]) is { Length: > 0 } until && Date(until) is null)
            {
                problems.Add($"until \"{until}\" must be a date such as 2027-08-02, or empty");
            }
        }

        return problems;
    }

    private static IEnumerable<Found> Read(TextResult answer)
    {
        var seen = answer.Sources.Select(HistoryResearcher.PageKey).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Items(answer.Text).Select(o => new Found(
            new TrendTopic
            {
                Topic = IncomePlanner.Cut(Text(o["topic"]), 200),
                Rising = IncomePlanner.Cut(Text(o["rising"]), BookProposal.MaxTextLength),
                Until = Date(Text(o["until"])),
                Search = IncomePlanner.Cut(Text(o["search"]), 200),
                Pages = [.. (o["pages"] as JsonArray ?? []).OfType<JsonObject>()
                    .Select(p => new TrendPage(IncomePlanner.Cut(Text(p["title"]), 200), Text(p["url"]), IncomePlanner.Cut(Text(p["date"]), 40)))
                    .Where(p => HistoryResearcher.PageKey(p.Url) is { } key && seen.Contains(key))
                    .DistinctBy(p => HistoryResearcher.PageKey(p.Url)).Take(5)],
            },
            Text(o["title"]), Text(o["type"]), Text(o["idea"]), Text(o["theme"]), Text(o["ageRange"]), Text(o["buyer"]), Text(o["why"]), Text(o["risk"])));
    }

    private static IEnumerable<JsonObject> Items(string json) => (JsonNode.Parse(json)?["topics"] as JsonArray ?? []).OfType<JsonObject>().Take(3);

    private static string Text(JsonNode? node) => node is JsonValue v && v.TryGetValue<string>(out var s) ? s.ReplaceLineEndings(" ").Trim() : "";

    private static DateOnly? Date(string text) => DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    private static string Long(DateOnly day) => day.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);

    private sealed record Found(TrendTopic Trend, string Title, string Type, string Idea, string Theme, string AgeRange, string Buyer, string Why, string Risk);
}
