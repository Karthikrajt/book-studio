using System.Text.RegularExpressions;

namespace BookStudio.Core.Stories;

/// <summary>Works out which of the book's characters are on one page, so the page is drawn from their approved pictures
/// and not from everyone's (Phase 25). Works on the English picture description that every page has.</summary>
public static partial class PageCast
{
    /// <summary>The names in <paramref name="known"/> that the scene (or the story plan's list for the page) mentions.
    /// Null when that can't be told, because the scene speaks of "the brothers" or names nobody: then everyone counts.</summary>
    public static IReadOnlyList<string>? On(IEnumerable<string> known, string? scene, IEnumerable<string>? planned = null)
    {
        var plan = string.Join(", ", planned ?? []);
        var text = $"{scene} {plan}";
        if (Group().IsMatch(text))
        {
            return null;
        }

        var found = known.Where(name => Mentions(text, name)).ToList();
        // The plan lists who is there, and it is none of these: a page about the puppy alone.
        return found.Count > 0 || (plan.Length > 0 && !Pronoun().IsMatch(text)) ? found : null;
    }

    /// <summary>True when the text has the name, or one telling word of it: "Dishu" for "Super Dishu".</summary>
    public static bool Mentions(string text, string name)
    {
        var words = Regex.Matches(name, @"[\p{L}\p{M}]+").Select(m => m.Value).ToList();
        var telling = words.Where(w => w.Length >= 3 && !Titles.Contains(w)).ToList();
        return (telling.Count > 0 ? telling : words).Any(w => Regex.IsMatch(text, $@"(?<![\p{{L}}\p{{M}}]){Regex.Escape(w)}(?![\p{{L}}\p{{M}}])", RegexOptions.IgnoreCase));
    }

    /// <summary>Words that many names share, so they don't tell one character from another.</summary>
    private static readonly HashSet<string> Titles = new(StringComparer.OrdinalIgnoreCase)
    {
        "the", "and", "super", "captain", "little", "big", "old", "young", "baby", "uncle", "aunt", "aunty", "auntie", "mister", "miss", "mrs", "doctor", "king", "queen",
    };

    [GeneratedRegex(@"\b(brothers?|boys?|both|siblings?|children|kids|heroes|everyone|everybody|all|two|pair)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Group();

    [GeneratedRegex(@"\b(he|him|his|they|them|their)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Pronoun();
}
