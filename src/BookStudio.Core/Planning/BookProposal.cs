using BookStudio.Core.Books;

namespace BookStudio.Core.Planning;

public enum ProposalStatus
{
    /// <summary>Waiting for the owner.</summary>
    Waiting,

    /// <summary>The owner chose it, and its idea is at Gate 1 or beyond.</summary>
    Made,
    Skipped,
}

/// <summary>Who suggested a book.</summary>
public enum ProposalSource
{
    /// <summary>The Monday income planner.</summary>
    Planner,

    /// <summary>The daily search for a rising topic.</summary>
    Trend,
}

/// <summary>A book the income planner or the daily topic search suggests. It isn't a book yet: only the owner's choice turns it into an idea,
/// which then goes through the three gates like any other.</summary>
public sealed class BookProposal
{
    public const int MaxTextLength = 600;

    public Guid Id { get; set; } = Guid.CreateVersion7();
    public ProposalSource Source { get; set; }
    public BookType Type { get; set; }
    public string Title { get; set; } = "";
    public string Idea { get; set; } = "";
    public string Theme { get; set; } = "";
    public string AgeRange { get; set; } = "";
    public int PageCount { get; set; }
    public string? SeriesName { get; set; }

    /// <summary>Who buys it.</summary>
    public string Buyer { get; set; } = "";
    public string Why { get; set; } = "";

    /// <summary>What could go wrong.</summary>
    public string Risk { get; set; } = "";

    /// <summary>The festival or season it is for, or null for an all-year book.</summary>
    public string? Occasion { get; set; }
    public DateOnly? OccasionDate { get; set; }

    /// <summary>What the suggestion rests on, written by the app from real sales, never by the AI.</summary>
    public string Evidence { get; set; } = "";

    /// <summary>For a daily topic: what is rising and the pages it was found on (<see cref="TrendTopic"/>).</summary>
    public string? TrendJson { get; set; }

    public ProposalStatus Status { get; set; } = ProposalStatus.Waiting;
    public Guid? BookId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? DecidedAt { get; set; }
    public string? DecidedBy { get; set; }
}
