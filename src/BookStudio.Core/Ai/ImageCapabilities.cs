namespace BookStudio.Core.Ai;

/// <summary>What a drawing model can do, so the app never pretends a feature is there (Phase 25).</summary>
/// <param name="Known">False when the app has no facts about this model: the numbers are then careful guesses.</param>
/// <param name="MaxReferences">The most reference pictures one request may carry. 0 when the model takes none.</param>
/// <param name="CustomSizes">True when it draws any size up to <paramref name="MaxEdge"/>; otherwise only the three
/// standard sizes (1024 × 1024, 1024 × 1536 and 1536 × 1024).</param>
/// <param name="MaxEdge">The longest edge in pixels.</param>
public sealed record ImageCapabilities(bool Known, int MaxReferences, bool CustomSizes, int MaxEdge)
{
    /// <summary>For models the app knows nothing about.</summary>
    public static readonly ImageCapabilities Unknown = new(false, 16, false, 1536);

    /// <summary>Plain words for Settings.</summary>
    public string Describe() =>
        (Known ? "" : "The app has no facts about this model, so it assumes: ")
        + (MaxReferences == 0 ? "it can't use reference pictures, so characters will not stay alike" : $"up to {MaxReferences} reference pictures for each drawing")
        + (CustomSizes ? $"; any size up to {MaxEdge} pixels" : "; standard sizes only (1024 × 1024, 1024 × 1536, 1536 × 1024)") + ".";
}
