using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Money;
using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Prompts;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BookStudio.Infrastructure.Stories;

/// <summary>Finds the real people and facts of a history book's stories on the web, for the owner to tick. A fact is kept
/// only when its page is one the AI really saw, its words suit children and it names nobody the law keeps out.</summary>
public sealed class HistoryResearcher(
    BookStudioDbContext db,
    AiGateway ai,
    PromptLibrary prompts,
    ContentSafety safety,
    IOptions<HistoryOptions> options,
    TimeProvider clock,
    ILogger<HistoryResearcher> logger)
{
    public const int MaxFactLength = 300;

    /// <summary>What is still missing before a story may be written, or null.</summary>
    public string? NotReady(StoryPart part) => HistoryRules.NotReady(part, clock.GetUtcNow().Year, options.Value);

    /// <summary>Looks up every story that has no facts yet, one paid call each, and saves after each one. The book is
    /// handed back when this ends, also when it fails.</summary>
    public async Task LookUpMissingAsync(Book book, BookVersion version, CancellationToken cancellationToken)
    {
        var missing = version.StoryParts.OrderBy(p => p.Number).Where(p => p.HistoryJson is null && p.State == StoryPartState.Waiting).ToList();
        string? note = null;
        try
        {
            foreach (var part in missing)
            {
                book.StatusNote = HistoryRules.LookingUpNote(part.Number);
                await db.SaveChangesAsync(cancellationToken);
                await LookUpAsync(book, part, null, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
            }
        }
        catch (SpendLimitException ex)
        {
            note = "Waiting: " + ex.Message;
        }
        catch (AiServiceException ex)
        {
            logger.LogWarning("The facts of book {BookId} were not all looked up: {Reason}", book.Id, ex.Message);
            note = "The facts were not all looked up. " + ex.Message;
        }
        finally
        {
            if (HistoryRules.IsLookingUp(book))
            {
                book.StatusNote = note;
                await db.SaveChangesAsync(CancellationToken.None);
            }
        }
    }

    /// <summary>One story's people and facts. An answer that can't be used leaves the reason on the sheet.</summary>
    /// <param name="note">What the owner asks for, such as "more about her childhood".</param>
    public async Task LookUpAsync(Book book, StoryPart part, string? note, CancellationToken cancellationToken)
    {
        var limits = options.Value;
        if (HistoryRules.NeverUsed(part.Concept, limits) is { } name)
        {
            // Not worth paying for.
            part.HistoryJson = new HistorySheet { Problem = $"{name} is a name the law keeps out of commercial books. Change the idea." }.ToJson();
            return;
        }

        var template = await prompts.GetAsync("history.facts", cancellationToken);
        var values = new Dictionary<string, string>
        {
            ["ageRange"] = book.AgeRange,
            ["concept"] = part.Concept,
            ["years"] = limits.MinYearsSinceDeath.ToString(CultureInfo.InvariantCulture),
            ["leaveOut"] = string.Join(", ", limits.NeverUsed),
            ["note"] = string.IsNullOrWhiteSpace(note) ? "" : $"The owner asks for: {note.Trim()}",
        };
        try
        {
            var answer = await ai.PromptJsonAsync(book.Id, $"story {part.Number} facts", template, values, cancellationToken: cancellationToken,
                webSearch: true, checkSources: a => Problems(a));
            part.HistoryJson = Read(answer).ToJson();
        }
        catch (AiServiceException ex) when (ex.BadAnswer)
        {
            logger.LogWarning("No usable facts for story {Story} of book {BookId}: {Reason}", part.Number, book.Id, ex.Message);
            part.HistoryJson = new HistorySheet { Problem = "not enough facts with a real page behind them were found. Look again with a note, or change the idea." }.ToJson();
        }
    }

    private List<string> Problems(TextResult answer)
    {
        HistorySheet sheet;
        try
        {
            sheet = Read(answer);
        }
        catch (JsonException)
        {
            return ["the answer is not JSON"];
        }

        var problems = new List<string>();
        if (sheet.People.Count == 0)
        {
            problems.Add("people is empty");
        }

        if (sheet.Facts.Count < options.Value.MinFacts)
        {
            problems.Add($"only {sheet.Facts.Count} facts can be used: every source must be the full address of a page you opened in this search, and every fact short, in gentle words and without the names to leave out");
        }

        return problems;
    }

    internal HistorySheet Read(TextResult answer)
    {
        var node = JsonNode.Parse(answer.Text) as JsonObject ?? [];
        var seen = answer.Sources.Select(PageKey).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool Seen(string url) => PageKey(url) is { } key && seen.Contains(key);
        return new HistorySheet
        {
            // A year of death from a page the AI never saw counts as not known.
            People = [.. Items(node["people"]).Select(o => (Name: Text(o["name"]), Source: Text(o["source"]), Died: Year(o["died"])))
                .Where(p => p.Name.Length is > 0 and <= 100)
                .Select(p => Seen(p.Source) ? new HistoryPerson(p.Name, p.Died, p.Source) : new HistoryPerson(p.Name, null, ""))
                .DistinctBy(p => p.Name, StringComparer.OrdinalIgnoreCase).Take(3)],
            Facts = [.. Items(node["facts"]).Select(o => new HistoryFact(Text(o["text"]), Text(o["source"])))
                .Where(f => f.Text.Length is > 0 and <= MaxFactLength && Seen(f.Source) && safety.Check(f.Text).Count == 0 && HistoryRules.NeverUsed(f.Text, options.Value) is null)
                .DistinctBy(f => f.Text, StringComparer.OrdinalIgnoreCase).Take(options.Value.MaxFacts)],
        };
    }

    /// <summary>A web address without the parts that don't change the page: http or https, "www.", tracking, a last slash.</summary>
    internal static string? PageKey(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return null;
        }

        var host = uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.Host[4..] : uri.Host;
        var query = string.Join('&', uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries).Where(q => !q.StartsWith("utm_", StringComparison.OrdinalIgnoreCase)));
        return $"{host}{Uri.UnescapeDataString(uri.AbsolutePath).TrimEnd('/')}{(query.Length > 0 ? "?" + query : "")}";
    }

    private static IEnumerable<JsonObject> Items(JsonNode? node) => (node as JsonArray ?? []).OfType<JsonObject>();

    private static string Text(JsonNode? node) => node is JsonValue v && v.TryGetValue<string>(out var s) ? s.ReplaceLineEndings(" ").Trim() : "";

    private static int? Year(JsonNode? node) => node is JsonValue v && v.TryGetValue<int>(out var year) && year > 0 ? year : null;
}
