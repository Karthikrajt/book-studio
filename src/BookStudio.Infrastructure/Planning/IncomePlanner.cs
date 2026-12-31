using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Comics;
using BookStudio.Core.Common;
using BookStudio.Core.Money;
using BookStudio.Core.Planning;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Characters;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Jobs;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Publishing;
using BookStudio.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BookStudio.Infrastructure.Planning;

/// <summary>A live book, its sales and what to do next.</summary>
public sealed record BookResult(Guid BookId, string Title, BookType Type, int DaysLive, int UnitsInPeriod, int UnitsInAll, BookAdvice Advice);

/// <summary>A proposal with the app's own sums beside it.</summary>
public sealed record ProposalView(BookProposal Proposal, IReadOnlyList<ProductProfit> Products, decimal AiCostInr);

/// <summary>Suggests which books to make next so they earn money. The AI suggests topics and words; the app does the
/// sums, checks each suggestion and says what it rests on. Nothing is made until the owner chooses.</summary>
public sealed partial class IncomePlanner(
    BookStudioDbContext db,
    AiGateway ai,
    PromptLibrary prompts,
    ContentSafety safety,
    BookWorkflow workflow,
    Publisher publisher,
    ProfitCalculator profits,
    CostEstimator estimator,
    CharacterReferences characters,
    BookDefaultsStore defaults,
    AppSettings settings,
    BookJobLock locks,
    IOptions<PlannerOptions> options,
    TimeProvider clock)
{
    public const string PromptKey = "income.plan";
    public const string WeeklyKey = "Planner:Weekly";

    /// <summary>The lock that lets only one plan be made at a time.</summary>
    private static readonly Guid LockId = new("0193fd00-0000-7000-8000-696e636f6d65");

    public async Task<bool> IsWeeklyOnAsync(CancellationToken cancellationToken = default) =>
        !string.Equals(await settings.GetAsync(WeeklyKey, "true", cancellationToken), "false", StringComparison.OrdinalIgnoreCase);

    public async Task SetWeeklyAsync(bool on, CancellationToken cancellationToken = default)
    {
        await settings.SetAsync(WeeklyKey, on ? "true" : "false", cancellationToken);
        await settings.SaveAsync(cancellationToken);
    }

    /// <summary>Monday's plan. It does nothing when switched off, when enough proposals wait, or when the books already
    /// made fill the store's slots for weeks. A failure becomes an alert.</summary>
    public async Task RunWeeklyAsync(CancellationToken cancellationToken = default)
    {
        if (!await IsWeeklyOnAsync(cancellationToken) || await WaitingCountAsync(cancellationToken) >= options.Value.MaxWaiting)
        {
            return;
        }

        var slot = await publisher.NextFreeSlotAsync(Store.Kdp, BookFormat.Paperback, cancellationToken);
        if (slot > clock.GetUtcNow().AddDays(options.Value.MaxSlotWaitDays))
        {
            await AlertAsync(AlertLevel.Info, $"No new books suggested this week: the next free KDP slot is {slot:d MMMM}, so finish the books you have first.", cancellationToken);
            return;
        }

        try
        {
            var made = await PlanAsync(cancellationToken);
            if (made > 0)
            {
                await AlertAsync(AlertLevel.Info, $"This week's plan is ready: {made} book {(made == 1 ? "idea" : "ideas")} to choose from in Ideas → Income planner.", cancellationToken);
            }
        }
        catch (SpendLimitException)
        {
            // The spending guard has already told the owner.
        }
        catch (AiServiceException ex)
        {
            await AlertAsync(AlertLevel.Warning, "This week's book plan could not be made: " + ex.Message, cancellationToken);
        }
    }

    /// <summary>Fills up the waiting proposals with one AI call. Returns how many were added.</summary>
    public async Task<int> PlanAsync(CancellationToken cancellationToken = default)
    {
        await using var held = await locks.AcquireAsync(LockId, TimeSpan.FromMinutes(3), cancellationToken);
        var wanted = options.Value.MaxWaiting - await WaitingCountAsync(cancellationToken);
        if (wanted <= 0)
        {
            return 0;
        }

        var now = clock.GetUtcNow();
        var results = await ResultsAsync(cancellationToken);
        var upcoming = IncomeRules.Upcoming(options.Value, DateOnly.FromDateTime(now.UtcDateTime));
        var titles = await KnownTitlesAsync(now, cancellationToken);
        var types = options.Value.Types;
        var template = await prompts.GetAsync(PromptKey, cancellationToken);
        var answer = await ai.PromptJsonAsync(null, "income plan", template, Values(wanted, types, upcoming, results, titles),
            cancellationToken: cancellationToken, check: text => Problems(Read(text), wanted, types, upcoming, titles));

        var sales = results.GroupBy(r => r.Type).ToDictionary(g => g.Key, g => g.Sum(r => r.UnitsInPeriod));
        var books = Read(answer.Text);
        foreach (var book in books)
        {
            var type = Enum.Parse<BookType>(book.Type, ignoreCase: true);
            var occasion = upcoming.FirstOrDefault(o => Same(o.Name, book.Occasion));
            db.BookProposals.Add(new BookProposal
            {
                Type = type,
                Title = Cut(book.Title, 200),
                Idea = Cut(book.Idea, BookProposal.MaxTextLength),
                Theme = Cut(book.Theme, 200),
                AgeRange = book.AgeRange.Trim(),
                PageCount = ClampCount(type, book.PageCount),
                SeriesName = string.IsNullOrWhiteSpace(book.Series) ? null : Cut(book.Series, 200),
                Buyer = Cut(book.Buyer, BookProposal.MaxTextLength),
                Why = Cut(book.Why, BookProposal.MaxTextLength),
                Risk = Cut(book.Risk, BookProposal.MaxTextLength),
                Occasion = occasion.Name,
                OccasionDate = occasion.Name is null ? null : occasion.Date,
                Evidence = Evidence(type, sales.GetValueOrDefault(type), occasion.Name is not null),
                CreatedAt = now,
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        return books.Count;
    }

    /// <summary>The most one plan can cost, in rupees, shown before "Plan now".</summary>
    public async Task<decimal> EstimateInrAsync(CancellationToken cancellationToken = default)
    {
        var template = await prompts.GetAsync(PromptKey, cancellationToken);
        var none = new Dictionary<string, string>();
        return ai.EstimateInr(new TextRequest(PromptKey, template.Text + new string('x', 3000), none, Json: true, MaxOutputTokens: template.MaxOutputTokens ?? AiGateway.DefaultJsonTokens));
    }

    /// <summary>The proposals waiting for the owner, with the profit sums at today's prices.</summary>
    public async Task<IReadOnlyList<ProposalView>> WaitingAsync(ProposalSource source = ProposalSource.Planner, CancellationToken cancellationToken = default)
    {
        var waiting = await db.BookProposals.AsNoTracking().Where(p => p.Status == ProposalStatus.Waiting && p.Source == source).OrderBy(p => p.CreatedAt).ToListAsync(cancellationToken);
        var pictures = (await defaults.GetAsync(cancellationToken)).CollectionPicturesPerStory;
        var views = new List<ProposalView>();
        foreach (var p in waiting)
        {
            var book = new Book { Type = p.Type, PageCount = p.PageCount, AgeRange = p.AgeRange };
            var references = await characters.CountAsync(book, cancellationToken);
            views.Add(new ProposalView(p, await profits.ForTypeAsync(p.Type, p.PageCount, cancellationToken: cancellationToken),
                estimator.EstimateInr(book, pictures, references.PerPage, references.Cover)));
        }

        return views;
    }

    /// <summary>The live books, their sales and the advice for each, best sellers first.</summary>
    public async Task<IReadOnlyList<BookResult>> ResultsAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var since = DateOnly.FromDateTime(now.UtcDateTime).AddDays(-options.Value.SalesDays);
        var books = await db.Books.AsNoTracking().Where(b => b.Status == BookStatus.Live)
            .Select(b => new { b.Id, b.Title, b.Type, b.StatusChangedAt }).ToListAsync(cancellationToken);
        var ids = books.Select(b => b.Id).ToList();
        var units = await db.Sales.AsNoTracking().Where(s => s.BookId != null && ids.Contains(s.BookId.Value)).GroupBy(s => s.BookId!.Value)
            .Select(g => new { g.Key, All = g.Sum(s => s.Units), Period = g.Where(s => s.Date >= since).Sum(s => s.Units) })
            .ToDictionaryAsync(g => g.Key, cancellationToken);
        return [.. books.Select(b =>
        {
            var sold = units.GetValueOrDefault(b.Id);
            var days = Math.Max(0, (int)(now - b.StatusChangedAt).TotalDays);
            return new BookResult(b.Id, b.Title, b.Type, days, sold?.Period ?? 0, sold?.All ?? 0, IncomeRules.Advise(sold?.Period ?? 0, days, options.Value));
        }).OrderByDescending(r => r.UnitsInPeriod).ThenBy(r => r.Title)];
    }

    /// <summary>"Make": the proposal becomes an idea that waits at Gate 1. A second press finds it already taken.</summary>
    public async Task<Guid> MakeAsync(Guid proposalId, string by, CancellationToken cancellationToken = default)
    {
        var p = await db.BookProposals.AsNoTracking().FirstOrDefaultAsync(x => x.Id == proposalId, cancellationToken)
            ?? throw new InvalidOperationException("This suggestion no longer exists.");
        await DecideAsync(proposalId, ProposalStatus.Made, by, cancellationToken);
        Book book;
        try
        {
            book = await workflow.CreateIdeaAsync(new NewIdea(p.Type, p.Idea, p.Title, p.Theme, p.AgeRange, p.PageCount, p.SeriesName, null), by, cancellationToken);
        }
        catch
        {
            // No book was started, so the suggestion is offered again.
            await db.BookProposals.Where(x => x.Id == proposalId).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, ProposalStatus.Waiting).SetProperty(x => x.DecidedAt, (DateTimeOffset?)null).SetProperty(x => x.DecidedBy, (string?)null), CancellationToken.None);
            throw;
        }

        await LinkAsync(proposalId, book.Id, cancellationToken);
        return book.Id;
    }

    public Task SkipAsync(Guid proposalId, string by, CancellationToken cancellationToken = default) =>
        DecideAsync(proposalId, ProposalStatus.Skipped, by, cancellationToken);

    /// <summary>The owner changed a suggestion in the New book form and started that book.</summary>
    public async Task CloseChangedAsync(Guid proposalId, Guid bookId, string by, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        await db.BookProposals.Where(x => x.Id == proposalId && x.Status == ProposalStatus.Waiting).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.Status, ProposalStatus.Made).SetProperty(x => x.BookId, bookId)
            .SetProperty(x => x.DecidedAt, now).SetProperty(x => x.DecidedBy, by), cancellationToken);
    }

    /// <summary>Takes a waiting proposal in one database step, so two presses can't both have it.</summary>
    private async Task DecideAsync(Guid proposalId, ProposalStatus status, string by, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var taken = await db.BookProposals.Where(x => x.Id == proposalId && x.Status == ProposalStatus.Waiting).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.Status, status).SetProperty(x => x.DecidedAt, now).SetProperty(x => x.DecidedBy, by), cancellationToken);
        if (taken == 0)
        {
            throw new InvalidOperationException("You have already decided about this suggestion.");
        }
    }

    private Task LinkAsync(Guid proposalId, Guid bookId, CancellationToken cancellationToken) =>
        db.BookProposals.Where(x => x.Id == proposalId).ExecuteUpdateAsync(s => s.SetProperty(x => x.BookId, bookId), cancellationToken);

    private Task<int> WaitingCountAsync(CancellationToken cancellationToken) =>
        db.BookProposals.CountAsync(p => p.Status == ProposalStatus.Waiting && p.Source == ProposalSource.Planner, cancellationToken);

    /// <summary>Titles that must not be suggested: every book, and suggestions waiting or skipped not long ago.</summary>
    internal async Task<List<string>> KnownTitlesAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var since = now.AddDays(-options.Value.RememberSkippedDays);
        var books = await db.Books.Where(b => b.Title != "" && b.Status != BookStatus.Rejected).OrderByDescending(b => b.CreatedAt).Select(b => b.Title).ToListAsync(cancellationToken);
        var suggested = await db.BookProposals.Where(p => p.Status != ProposalStatus.Made && p.CreatedAt >= since).Select(p => p.Title).ToListAsync(cancellationToken);
        return [.. books.Concat(suggested).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    private Dictionary<string, string> Values(int count, List<BookType> types, IReadOnlyList<(string Name, DateOnly Date)> upcoming, IReadOnlyList<BookResult> results, List<string> titles) => new()
    {
        ["count"] = count.ToString(CultureInfo.InvariantCulture),
        ["types"] = string.Join(", ", types),
        ["occasions"] = upcoming.Count == 0 ? "none" : string.Join("; ", upcoming.Select(o => $"{o.Name} ({o.Date.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)})")),
        ["sales"] = results.Count == 0
            ? "No book is on sale yet."
            : string.Join("\n", results.Take(30).Select(r => $"- {r.Title} ({r.Type}): {r.UnitsInPeriod} sold in the last {options.Value.SalesDays} days, on sale for {r.DaysLive} days")),
        ["titles"] = titles.Count == 0 ? "none" : string.Join("; ", titles.Take(100)),
    };

    /// <summary>What is wrong with an answer, in plain words. Empty when every suggestion can be shown to the owner.</summary>
    private List<string> Problems(List<Suggestion> books, int wanted, List<BookType> types, IReadOnlyList<(string Name, DateOnly Date)> upcoming, List<string> titles)
    {
        var problems = new List<string>();
        if (books.Count == 0 || books.Count > wanted)
        {
            problems.Add($"suggest {wanted} book(s), not {books.Count}");
        }

        foreach (var b in books)
        {
            if (!types.Any(t => Same(t.ToString(), b.Type)))
            {
                problems.Add($"\"{b.Type}\" is not an allowed book type");
            }

            if (!Ages().IsMatch(b.AgeRange.Trim()))
            {
                problems.Add($"ages \"{b.AgeRange}\" must be a child age range such as 4-8");
            }

            if (titles.Any(t => Same(t, b.Title)))
            {
                problems.Add($"\"{b.Title}\" already exists or was turned down");
            }

            if (!string.IsNullOrWhiteSpace(b.Occasion) && !upcoming.Any(o => Same(o.Name, b.Occasion)))
            {
                problems.Add($"\"{b.Occasion}\" is not one of the listed occasions; use one of them or leave it empty");
            }

            problems.AddRange(safety.Check(string.Join(". ", b.Title, b.Idea, b.Theme, b.Series, b.Buyer, b.Why)));
        }

        if (books.Select(b => b.Title.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() < books.Count)
        {
            problems.Add("two suggestions have the same title");
        }

        return problems;
    }

    private string Evidence(BookType type, int sold, bool forOccasion)
    {
        var label = new Book { Type = type }.TypeLabel.ToLowerInvariant();
        return sold > 0
            ? $"Your sales: {sold} {(sold == 1 ? "copy" : "copies")} of this kind of book ({label}) in the last {options.Value.SalesDays} days."
            : forOccasion
                ? "A guess, timed for the festival or season. You have no recent sales of this kind of book."
                : "A guess. You have no recent sales of this kind of book.";
    }

    private static int ClampCount(BookType type, int count) => type switch
    {
        BookType.PictureStory => StoryRules.ClampStoryPages(count),
        BookType.Comic => ComicRules.ClampPages(count),
        BookType.StoryCollection => StoryPartRules.ClampStories(count),
        _ => Math.Clamp(count, 10, 80),
    };

    private static List<Suggestion> Read(string json) =>
        [.. (JsonNode.Parse(json)?["books"] as JsonArray ?? []).Select(n => n.Deserialize<Suggestion>(Web)).OfType<Suggestion>()];

    internal static bool Same(string? a, string? b) => string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);

    internal static string Cut(string? text, int max)
    {
        var trimmed = (text ?? "").Trim();
        return trimmed.Length <= max ? trimmed : trimmed[..(max - 1)].TrimEnd() + "…";
    }

    private async Task AlertAsync(AlertLevel level, string message, CancellationToken cancellationToken)
    {
        db.Alerts.Add(new Alert { Level = level, At = clock.GetUtcNow(), Message = message });
        await db.SaveChangesAsync(cancellationToken);
    }

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [GeneratedRegex(@"^(?:[1-9]|1[0-2])-(?:[2-9]|1[0-2])$")]
    internal static partial Regex Ages();

    private sealed record Suggestion(
        string Title, string Type, string Idea, string Theme, string AgeRange, int PageCount,
        string? Series, string Buyer, string? Occasion, string Why, string Risk);
}
