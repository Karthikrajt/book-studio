using System.Globalization;
using System.Text;

namespace BookStudio.Core.Characters;

/// <summary>What the owner is looking for in the library. Empty parts don't narrow the search.</summary>
public sealed record CharacterSearch(string? Text = null, string? Category = null, string? Country = null, string? AgeRange = null, bool ReadyOnly = false);

/// <summary>The character library, held in memory. Searching calls no AI and no database.</summary>
public sealed class ClassicCharacters
{
    private static readonly string[] PopularityOrder =
        ["World famous", "Very well known", "Well known in its region", "Known to readers of the tradition", "Rare"];

    private readonly Dictionary<string, ClassicCharacter> byId;
    private readonly List<Entry> entries;

    public ClassicCharacters(IEnumerable<ClassicCharacter> characters)
    {
        All = characters.ToList();
        byId = All.ToDictionary(c => c.Id, StringComparer.OrdinalIgnoreCase);
        entries = All
            .Select(c => new Entry(c, Plain(c.Name), Plain(string.Join(" | ", c.OtherNames)), Plain($"{c.Story} | {c.Subcategory}"), Popularity(c)))
            .OrderBy(e => e.Popularity).ThenBy(e => e.Character.Id, StringComparer.Ordinal).ToList();
        Categories = All.Select(c => c.Category).Distinct().ToList();
        Countries = All.Select(c => c.Country).Distinct().Order(StringComparer.Ordinal).ToList();
        AgeRanges = All.Select(c => c.AgeRange).Distinct().Order(StringComparer.Ordinal).ToList();
    }

    public IReadOnlyList<ClassicCharacter> All { get; }
    public IReadOnlyList<string> Categories { get; }
    public IReadOnlyList<string> Countries { get; }
    public IReadOnlyList<string> AgeRanges { get; }

    public ClassicCharacter? Find(string? id) => id is not null && byId.TryGetValue(id, out var found) ? found : null;

    /// <summary>The best known first; with words typed, names that start with them come before other names and stories.
    /// Accents don't matter, so "Yashoda" and "Yaśodā" find the same character.</summary>
    public IReadOnlyList<ClassicCharacter> Search(CharacterSearch search)
    {
        var text = Plain(search.Text);
        return entries
            .Where(e => (string.IsNullOrEmpty(search.Category) || e.Character.Category == search.Category)
                && (string.IsNullOrEmpty(search.Country) || e.Character.Country == search.Country)
                && (string.IsNullOrEmpty(search.AgeRange) || e.Character.AgeRange == search.AgeRange)
                && (!search.ReadyOnly || e.Character.ReadyToUse))
            .Select(e => (e.Character, Rank: Rank(e, text)))
            .Where(x => x.Rank >= 0)
            .OrderBy(x => x.Rank)
            .Select(x => x.Character)
            .ToList();
    }

    private static int Rank(Entry entry, string text) =>
        text.Length == 0 || entry.Name.StartsWith(text, StringComparison.Ordinal) ? 0
        : entry.Name.Contains(text, StringComparison.Ordinal) ? 1
        : entry.OtherNames.Contains(text, StringComparison.Ordinal) ? 2
        : entry.Story.Contains(text, StringComparison.Ordinal) ? 3
        : -1;

    private static int Popularity(ClassicCharacter character) =>
        Array.IndexOf(PopularityOrder, character.Popularity) is >= 0 and var i ? i : PopularityOrder.Length;

    /// <summary>Lower case, without accents and without "the" in front.</summary>
    internal static string Plain(string? text)
    {
        var plain = new StringBuilder();
        foreach (var c in (text ?? "").Trim().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                plain.Append(char.ToLowerInvariant(c == '’' ? '\'' : c));
            }
        }

        var result = plain.ToString();
        return result.StartsWith("the ", StringComparison.Ordinal) ? result[4..] : result;
    }

    private sealed record Entry(ClassicCharacter Character, string Name, string OtherNames, string Story, int Popularity);
}
