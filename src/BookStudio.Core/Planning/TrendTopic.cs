using System.Text.Json;

namespace BookStudio.Core.Planning;

/// <summary>A web page a topic was found on. <see cref="Date"/> is what the search said, or empty when it isn't known.</summary>
public sealed record TrendPage(string Title, string Url, string Date);

/// <summary>What a suggestion from the daily search rests on, kept as JSON on its <see cref="BookProposal"/>.</summary>
public sealed record TrendTopic
{
    /// <summary>The topic in a few words, such as "solar eclipse of August 2027".</summary>
    public string Topic { get; init; } = "";

    /// <summary>What is rising now, in one or two sentences.</summary>
    public string Rising { get; init; } = "";

    /// <summary>The last day people are expected to look for it, or null when it has no clear end.</summary>
    public DateOnly? Until { get; init; }

    /// <summary>What a buyer would type in a store.</summary>
    public string Search { get; init; } = "";

    /// <summary>Only pages the search really opened.</summary>
    public IReadOnlyList<TrendPage> Pages { get; init; } = [];

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public string ToJson() => JsonSerializer.Serialize(this, Web);

    public static TrendTopic? FromJson(string? json) => string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<TrendTopic>(json, Web);
}

public enum TrendOutcome
{
    /// <summary>Running now, or the app stopped during the search.</summary>
    Started,
    Found,

    /// <summary>No topic passed the rules.</summary>
    Nothing,
    Failed,
}

/// <summary>One search for a topic: what came of it and what it cost, also when it led to no book.</summary>
public sealed class TrendRun
{
    public const int MaxNoteLength = 1000;

    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>The day in India.</summary>
    public DateOnly Day { get; set; }

    /// <summary>The owner pressed "Find one now". The app's own search runs once a day at most.</summary>
    public bool ByHand { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public TrendOutcome Outcome { get; set; }

    /// <summary>In plain words: the topic that was chosen, or why there is none.</summary>
    public string Note { get; set; } = "";
    public decimal CostInr { get; set; }
    public Guid? ProposalId { get; set; }
}
