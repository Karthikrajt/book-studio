namespace BookStudio.Core.Books;

public enum ApprovalDecision
{
    Approved,
    Redo,
    Rejected,
}

/// <summary>One decision at a gate: the approval log, kept as a record for the stores.</summary>
public sealed class Approval
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid BookId { get; set; }

    /// <summary>1 = idea, 2 = draft, 3 = listing.</summary>
    public int Gate { get; set; }
    public ApprovalDecision Decision { get; set; }
    public string? Note { get; set; }
    public string By { get; set; } = "";
    public DateTimeOffset At { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>The book version the decision was about (0 before generation).</summary>
    public int VersionNumber { get; set; }
}

/// <summary>A change the owner made by hand: evidence of human creative input.</summary>
public sealed class HumanEdit
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid BookId { get; set; }
    public Guid BookVersionId { get; set; }
    public Guid? PageId { get; set; }

    /// <summary>What was changed, such as "Page 3 text", "Title" or "Redo note".</summary>
    public string Field { get; set; } = "";
    public string Before { get; set; } = "";
    public string After { get; set; } = "";
    public int Seconds { get; set; }
    public string By { get; set; } = "";
    public DateTimeOffset At { get; set; } = DateTimeOffset.UtcNow;
}
