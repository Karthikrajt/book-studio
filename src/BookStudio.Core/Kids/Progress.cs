namespace BookStudio.Core.Kids;

/// <summary>How far somebody is in a book, on whichever phone they read.</summary>
public sealed class ReadingProgress
{
    public string UserId { get; set; } = "";
    public Guid TitleId { get; set; }
    public int LastPage { get; set; }
    public int FurthestPage { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }
    public DateTimeOffset ChangedAt { get; set; }

    /// <summary>Takes in what a phone says. The same line twice, or in another order, ends the same: the last page is the later
    /// one, the furthest page the larger, and a finished book stays finished.</summary>
    public void Merge(int page, int furthest, DateTimeOffset? finishedAt, DateTimeOffset at)
    {
        if (at > ChangedAt)
        {
            (LastPage, ChangedAt) = (page, at);
        }

        FurthestPage = Math.Max(FurthestPage, Math.Max(furthest, page));
        FinishedAt = FinishedAt is { } before && (finishedAt is null || before < finishedAt) ? before : finishedAt;
    }
}

/// <summary>A book with a heart. One that was taken away stays as a row, so that another phone hears of it.</summary>
public sealed class Favourite
{
    public string UserId { get; set; } = "";
    public Guid TitleId { get; set; }
    public bool On { get; set; }
    public DateTimeOffset ChangedAt { get; set; }

    /// <summary>The later change wins, taking away included.</summary>
    public void Merge(bool on, DateTimeOffset at)
    {
        if (at > ChangedAt)
        {
            (On, ChangedAt) = (on, at);
        }
    }
}

/// <summary>How often something happened on one day, over all phones. It has no place for who it was.</summary>
public sealed class DailyCount
{
    /// <summary>What may be counted.</summary>
    public static readonly IReadOnlyList<string> Measures = ["opened", "finished"];

    /// <summary>The most one phone can add at once to one thing, so that nobody makes a book popular alone.</summary>
    public const int MostAtOnce = 5;

    public DateOnly Day { get; set; }
    public string Measure { get; set; } = "";
    public Guid TitleId { get; set; }
    public long Count { get; set; }
}
