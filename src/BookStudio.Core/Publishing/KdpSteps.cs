namespace BookStudio.Core.Publishing;

/// <summary>The steps of the KDP page, in the order KDP asks for them. The owner ticks each one, and the slot
/// remembers them.</summary>
public static class KdpSteps
{
    public const string Details = "details";
    public const string Print = "print";
    public const string Files = "files";
    public const string Ai = "ai";
    public const string Pricing = "pricing";

    public static IReadOnlyList<string> All { get; } = [Details, Print, Files, Ai, Pricing];

    /// <summary>The ticked steps of a slot, in KDP's order. Anything unknown is left out.</summary>
    public static List<string> Done(PublishJob? job)
    {
        var ticked = (job?.StepsDone ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return All.Where(ticked.Contains).ToList();
    }
}
