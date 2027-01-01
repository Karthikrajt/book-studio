namespace BookStudio.Core.Kids;

/// <summary>How a page stands on the phone. The other layouts of the design come from what a page has: spots, a voice, a game.</summary>
public enum PageLayout
{
    /// <summary>The picture above, the words below.</summary>
    Normal,

    /// <summary>The picture fills the screen. The words are left out, for a page whose picture tells it all.</summary>
    PictureOnly,
}

/// <summary>A gentle movement of a page's picture, once when the page opens.</summary>
public enum PageMotion
{
    None,
    Float,
    Grow,
    Wiggle,
    Drift,
}

/// <summary>What a spot on a picture does when a child touches it.</summary>
public enum SpotKind
{
    /// <summary>Somebody says something, in a bubble.</summary>
    Speak,

    /// <summary>The thing under the finger jumps.</summary>
    Move,

    /// <summary>Something hidden is found.</summary>
    Find,

    /// <summary>The book opens at another page.</summary>
    Go,
}

/// <summary>A place on a page's picture. <paramref name="X"/>, <paramref name="Y"/> and the radius are shares of the
/// picture: 0 is left or top, 1 is right or bottom, and the radius is a share of the width.</summary>
/// <param name="Label">What is there, for a screen reader and as the name of a found thing.</param>
/// <param name="Say">The words in the bubble.</param>
/// <param name="Page">The page to go to.</param>
public sealed record KidsSpot(double X, double Y, double R, SpotKind Kind, string Label, string? Say = null, int? Page = null);

/// <summary>What the owner adds to a page for the app. The printed book stays as it is. It counts for the next copy.</summary>
public sealed class PageExtras
{
    public Guid TitleId { get; set; }
    public int PageNumber { get; set; }
    public PageLayout Layout { get; set; }
    public PageMotion Motion { get; set; }
    public string SpotsJson { get; set; } = "[]";
}

public static class SpotRules
{
    public const int Most = 20, MaxLabel = 40, MaxSay = 160;
    public const double Smallest = .05, Largest = .3, Usual = .1;

    /// <summary>Why these spots can't be used, in words for the owner, or null when they can.</summary>
    public static string? WhyNot(IReadOnlyList<KidsSpot> spots, int page, int pages)
    {
        if (spots.Count > Most)
        {
            return $"A page can have at most {Most} spots.";
        }

        foreach (var spot in spots)
        {
            var problem =
                string.IsNullOrWhiteSpace(spot.Label) ? "Give every spot a name, such as \"Bear\"."
                : spot.Label.Length > MaxLabel ? $"The name of a spot can have at most {MaxLabel} letters."
                : !(spot.X is >= 0 and <= 1 && spot.Y is >= 0 and <= 1) ? $"“{spot.Label}” is outside the picture."
                : !(spot.R is >= Smallest and <= Largest) ? $"“{spot.Label}” is too small or too large to touch."
                : spot.Kind == SpotKind.Speak && string.IsNullOrWhiteSpace(spot.Say) ? $"Write what “{spot.Label}” says."
                : spot.Say?.Length > MaxSay ? $"“{spot.Label}” can say at most {MaxSay} letters."
                : spot.Kind == SpotKind.Go && !(spot.Page >= 1 && spot.Page <= pages && spot.Page != page) ? $"“{spot.Label}” has to lead to another page of this book, 1 to {pages}."
                : null;
            if (problem is not null)
            {
                return problem;
            }
        }

        return null;
    }

    /// <summary>A spot without what its kind doesn't use.</summary>
    public static KidsSpot Tidy(KidsSpot spot) => spot with
    {
        X = Math.Round(spot.X, 4), Y = Math.Round(spot.Y, 4), R = Math.Round(spot.R, 4), Label = spot.Label.Trim(),
        Say = spot.Kind == SpotKind.Speak ? spot.Say?.Trim() : null,
        Page = spot.Kind == SpotKind.Go ? spot.Page : null,
    };
}
