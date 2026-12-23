using System.Text.RegularExpressions;

namespace BookStudio.Core.Stories;

/// <summary>What the story plan says about one picture: where, when, the feeling, and from where we look (Phase 25).</summary>
public sealed partial record ScenePlan(string Place, string Time, string Mood, string Shot)
{
    /// <summary>The kinds of view, with the words sent to the picture model.</summary>
    public static readonly IReadOnlyDictionary<string, string> Shots = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["wide"] = "a wide view: much of the place is seen, with the characters small but clear",
        ["full"] = "a full view: the characters from head to toe, with some of the place around them",
        ["close"] = "a close view: faces and hands fill much of the picture",
        ["side"] = "a side view: the characters are seen from the side, moving across the picture",
        ["low"] = "a low view: looking up at the characters from near the ground",
        ["high"] = "a high view: looking down on the scene from above",
        ["behind"] = "a view from behind the characters, showing what they are looking at",
    };

    /// <summary>The views the app picks from itself. The others need a reason in the story.</summary>
    private static readonly string[] Everyday = ["full", "close", "wide", "side"];

    /// <summary>The view in the words of the picture prompt. Empty when there is none.</summary>
    public string View => Shots.GetValueOrDefault(Shot, "");

    /// <summary>One plan per scene, in order. A view written in the scene itself always stands. A planned view stands
    /// unless the picture before already has it, and a missing one is filled in, so neighbours never look alike by
    /// accident.</summary>
    public static IReadOnlyList<ScenePlan> For(IReadOnlyList<string> scenes, IReadOnlyList<OutlinePage>? planned = null)
    {
        var written = scenes.Select(Written).ToList();
        var plans = new List<ScenePlan>();
        for (var i = 0; i < scenes.Count; i++)
        {
            var page = planned is not null && i < planned.Count ? planned[i] : new OutlinePage();
            var before = i == 0 ? null : plans[i - 1].Shot;
            var after = i + 1 < scenes.Count ? written[i + 1] : null;
            var wish = page.Shot.Trim().ToLowerInvariant();
            var shot = written[i]
                ?? (Shots.ContainsKey(wish) && wish != before ? wish
                    : Everyday.Where(s => s != before && s != after).OrderBy(s => plans.Count(p => p.Shot == s)).ThenBy(s => i == 0 && s == "wide" ? 0 : 1).First());
            plans.Add(new ScenePlan(page.Place, page.Time, page.Mood, shot));
        }

        return plans;
    }

    /// <summary>The view the scene's own words ask for, such as "Close view of Ruva" or "Seen from below". Null when
    /// they don't say.</summary>
    private static string? Written(string scene) =>
        Close().IsMatch(scene) ? "close"
        : Behind().IsMatch(scene) ? "behind"
        : Low().IsMatch(scene) ? "low"
        : High().IsMatch(scene) ? "high"
        : Wide().IsMatch(scene) ? "wide"
        : Side().IsMatch(scene) ? "side"
        : null;

    [GeneratedRegex(@"\bclose(?:[- ]up|\s+view)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Close();

    [GeneratedRegex(@"\b(?:seen|view|viewed|shown) from behind\b", RegexOptions.IgnoreCase)]
    private static partial Regex Behind();

    [GeneratedRegex(@"\b(?:(?:seen|view|viewed|shown) from below|low view)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Low();

    [GeneratedRegex(@"\b(?:(?:seen|view|viewed|shown) from above|high view|bird's[- ]eye)\b", RegexOptions.IgnoreCase)]
    private static partial Regex High();

    [GeneratedRegex(@"\b(?:wide view|(?:seen|view|viewed|shown) from far away)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Wide();

    [GeneratedRegex(@"\bside view\b", RegexOptions.IgnoreCase)]
    private static partial Regex Side();
}
