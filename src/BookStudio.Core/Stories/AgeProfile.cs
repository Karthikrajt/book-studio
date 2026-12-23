using System.Globalization;
using System.Text.RegularExpressions;

namespace BookStudio.Core.Stories;

/// <summary>How stories are written for one age group (Phase 23): the style the AI follows and the longest usual
/// sentence. Settings data, so the owner can change it.</summary>
public sealed partial record AgeProfile
{
    /// <summary>The ages, such as "5-7".</summary>
    public string Ages { get; set; } = "";

    /// <summary>The most words a sentence should usually have.</summary>
    public int SentenceWords { get; set; } = 14;

    /// <summary>The writing style, sent to the AI.</summary>
    public string Style { get; set; } = "";

    /// <summary>From this age, a story may hold gentle sadness that is resolved safely (the owner, 2026-12-22).</summary>
    public const int SadnessFromAge = 7;

    public static List<AgeProfile> Defaults() =>
    [
        new() { Ages = "3-5", SentenceWords = 10, Style = "Very simple words and short sentences. Clear, familiar situations and friendly characters. Show feelings simply. Repeat a phrase only on purpose, as a playful refrain. No complicated plot and no long descriptions." },
        new() { Ages = "5-7", SentenceWords = 14, Style = "Simple but imaginative. Natural dialogue, small challenges and discoveries, gentle humour, and warm links between the characters. The story moves forward clearly on every page." },
        new() { Ages = "7-9", SentenceWords = 18, Style = "A more developed plot. Characters want something and have reasons for what they do. They solve the problem themselves, step by step, through meaningful dialogue, adventure and discovery, and they grow a little." },
        new() { Ages = "9-12", SentenceWords = 24, Style = "Richer words and more detail. Well-drawn characters, deeper themes and a meaningful conflict that is complex but easy to follow, with a strong build-up and an ending the characters earn." },
    ];

    /// <summary>The profile an age range overlaps most; the younger one when two overlap the same. "Adults", with no
    /// number in it, uses the oldest. An empty range counts as ages up to 8, like the word limits.</summary>
    public static AgeProfile For(string? ageRange, IReadOnlyList<AgeProfile>? profiles)
    {
        var usable = (profiles ?? []).Where(p => Range(p.Ages) is not null).OrderBy(p => Range(p.Ages)!.Value.From).ToList();
        if (usable.Count == 0)
        {
            usable = Defaults();
        }

        if (Range(string.IsNullOrWhiteSpace(ageRange) ? "4-8" : ageRange) is not { } ages)
        {
            return usable[^1];
        }

        return usable.MaxBy(p =>
        {
            var (from, to) = Range(p.Ages)!.Value;
            return Math.Min(to, ages.To) - Math.Max(from, ages.From);
        })!;
    }

    /// <summary>Whether a book for this age range may hold gentle sadness: only when its youngest reader is old
    /// enough, so "6-10" may not.</summary>
    public static bool AllowsSadness(string? ageRange) =>
        !string.IsNullOrWhiteSpace(ageRange) && (Range(ageRange) is not { } ages || ages.From >= SadnessFromAge);

    /// <summary>The rule about sad feelings, for the writing prompts' {feelings}.</summary>
    public static string Feelings(string? ageRange) => AllowsSadness(ageRange)
        ? "Gentle sadness or disappointment is allowed, such as missing a friend or losing a game, but it is always resolved safely and kindly before the end."
        : "Nothing sad: a small worry is fine when it is quickly put right.";

    /// <summary>The style as sent to the writer.</summary>
    public string ForWriter() => $"Writing style for ages {Ages}: {Style.Trim()} Most sentences have at most {SentenceWords.ToString(CultureInfo.InvariantCulture)} words.";

    /// <summary>Reads the Settings box: one profile per line, "Ages | words in a sentence | style".</summary>
    public static List<AgeProfile> Parse(string? text) =>
        (text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Split('|', 3, StringSplitOptions.TrimEntries))
            .Select(parts => new AgeProfile
            {
                Ages = parts[0],
                SentenceWords = parts.Length > 1 && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var words) ? words : 0,
                Style = parts.Length > 2 ? parts[2] : "",
            })
            .ToList();

    /// <summary>The Settings box text for <paramref name="profiles"/>.</summary>
    public static string Format(IEnumerable<AgeProfile> profiles) =>
        string.Join("\n", profiles.Select(p => $"{p.Ages} | {p.SentenceWords.ToString(CultureInfo.InvariantCulture)} | {p.Style}"));

    /// <summary>What is wrong with the list, in plain words, or null.</summary>
    public static string? ListProblem(IReadOnlyList<AgeProfile>? profiles)
    {
        if (profiles is null || profiles.Count is 0 or > 8)
        {
            return "Add 1 to 8 writing styles by age.";
        }

        if (profiles.Any(p => Range(p.Ages) is not { } ages || ages.From >= ages.To))
        {
            return "Each writing style starts with its ages, such as 5-7.";
        }

        if (profiles.Any(p => p.SentenceWords is < 4 or > 60 || string.IsNullOrWhiteSpace(p.Style) || p.Style.Length > 600))
        {
            return "Each writing style needs 4 to 60 words for a sentence and a description of up to 600 characters.";
        }

        return profiles.Select(p => Range(p.Ages)).Distinct().Count() == profiles.Count ? null : "Two writing styles have the same ages.";
    }

    private static (int From, int To)? Range(string? ages)
    {
        var numbers = Numbers().Matches(ages ?? "").Select(m => int.Parse(m.Value, CultureInfo.InvariantCulture)).ToList();
        return numbers.Count == 0 ? null : (numbers.Min(), numbers.Max());
    }

    [GeneratedRegex(@"[0-9]{1,3}")]
    private static partial Regex Numbers();
}
