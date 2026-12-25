using System.Text.RegularExpressions;

namespace BookStudio.Core.Books;

/// <summary>Children's-content rules for text: no violence, scary or romantic content, and no known
/// characters, brands or real people. The word lists come from configuration ("ContentSafety"),
/// so they can grow without a code change; these are the starting lists.</summary>
public sealed class ContentSafety
{
    public static readonly string[] DefaultBlockedNames =
    [
        "disney", "mickey", "minnie", "frozen", "elsa", "pixar", "marvel", "spider-man", "spiderman", "batman", "superman",
        "spider man", "iron man", "ironman", "captain america", "wonder woman", "avengers", "justice league", "hulk", "krrish", "shaktimaan",
        "dc comics", "peppa", "paw patrol", "pokemon", "pokémon", "pikachu", "barbie", "lego", "hello kitty", "bluey",
        "cocomelon", "chhota bheem", "motu patlu", "doraemon", "shinchan", "minecraft", "roblox", "sonic", "mario",
        "nintendo", "harry potter", "star wars", "dora", "thomas the tank", "sesame street", "nike", "adidas",
        "coca-cola", "mcdonald", "taylor swift", "modi", "virat kohli",
        "olympic", "olympics", "paralympic", "paralympics", "fifa", "world cup", "super bowl",
    ];

    public static readonly string[] DefaultBlockedWords =
    [
        "gun", "guns", "rifle", "pistol", "bomb", "blood", "bloody", "kill", "killed", "killing", "murder", "dead",
        "death", "die", "dies", "knife", "knives", "sword fight", "war", "weapon", "weapons", "zombie", "zombies",
        "ghost", "ghosts", "monster", "monsters", "demon", "devil", "skull", "skeleton", "scary", "horror", "haunted",
        "witch", "vampire", "kiss", "kissing", "romance", "romantic", "sexy", "boyfriend", "girlfriend", "dating",
        "beer", "wine", "cigarette", "smoking", "drunk", "drugs", "fight", "fighting", "punch",
    ];

    private readonly Regex names;
    private readonly Regex words;

    public ContentSafety(IEnumerable<string>? blockedNames = null, IEnumerable<string>? blockedWords = null)
    {
        names = Build(blockedNames ?? DefaultBlockedNames);
        words = Build(blockedWords ?? DefaultBlockedWords);
    }

    /// <summary>Problems found in <paramref name="text"/>, in plain words. Empty when the text is fine.</summary>
    public IReadOnlyList<string> Check(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        var problems = new List<string>();
        foreach (var match in names.Matches(text).Select(m => m.Value.ToLowerInvariant()).Distinct())
        {
            problems.Add($"Names a known character, brand or person: \"{match}\"");
        }

        foreach (var match in words.Matches(text).Select(m => m.Value.ToLowerInvariant()).Distinct())
        {
            problems.Add($"Not suitable for children: \"{match}\"");
        }

        return problems;
    }

    /// <summary>Subjects that repeat another page's subject (same words, ignoring case and punctuation).</summary>
    public static IReadOnlyList<int> DuplicateIndexes(IReadOnlyList<string> subjects)
    {
        var seen = new HashSet<string>();
        var duplicates = new List<int>();
        for (var i = 0; i < subjects.Count; i++)
        {
            var key = string.Join(' ', Regex.Matches(subjects[i].ToLowerInvariant(), "[a-z0-9]+")
                .Select(m => m.Value)
                .Where(w => w is not ("a" or "an" or "the"))
                .Order());
            if (!seen.Add(key))
            {
                duplicates.Add(i);
            }
        }

        return duplicates;
    }

    private static Regex Build(IEnumerable<string> terms)
    {
        var alternatives = terms.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => Regex.Escape(t.Trim()));
        return new Regex($@"(?<![\p{{L}}\p{{N}}])({string.Join('|', alternatives)})(?![\p{{L}}\p{{N}}])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    }
}
