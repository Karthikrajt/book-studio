using BookStudio.Core.Characters;

namespace BookStudio.Core.Things;

/// <summary>What the owner is looking for in the thing library. Empty parts don't narrow the search.</summary>
public sealed record ThingSearch(string? Text = null, string? Group = null, string? Kind = null);

/// <summary>The thing library, held in memory. Searching calls no AI and no database.</summary>
public sealed class LibraryThings
{
    private readonly Dictionary<string, LibraryThing> byId;
    private readonly List<(LibraryThing Thing, string Name, string Other)> entries;

    public LibraryThings(IEnumerable<LibraryThing> things)
    {
        All = things.ToList();
        byId = All.ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);
        entries = [.. All.Select(t => (t, ClassicCharacters.Plain(t.Name), ClassicCharacters.Plain($"{string.Join(" | ", t.OtherNames)} | {t.Kind} | {t.Group} | {t.Capital}")))];
        Groups = All.Select(t => t.Group).Distinct().ToList();
    }

    public IReadOnlyList<LibraryThing> All { get; }
    public IReadOnlyList<string> Groups { get; }

    /// <summary>The kinds inside one group, such as "Birds of India".</summary>
    public IReadOnlyList<string> KindsIn(string? group) => All.Where(t => t.Group == group).Select(t => t.Kind).Distinct().ToList();

    public LibraryThing? Find(string? id) => id is not null && byId.TryGetValue(id, out var found) ? found : null;

    /// <summary>The things that fit, in the library's own order. With words typed, names that start with them come first, then
    /// other names, and the best known first among those.</summary>
    public IReadOnlyList<LibraryThing> Search(ThingSearch search)
    {
        var text = ClassicCharacters.Plain(search.Text);
        var fits = entries
            .Where(e => (string.IsNullOrEmpty(search.Group) || e.Thing.Group == search.Group) && (string.IsNullOrEmpty(search.Kind) || e.Thing.Kind == search.Kind))
            .Select(e => (e.Thing, Rank: Rank(e.Name, e.Other, text)))
            .Where(e => e.Rank >= 0);
        return [.. (text.Length == 0 ? fits : fits.OrderBy(e => e.Rank).ThenByDescending(e => e.Thing.Languages)).Select(e => e.Thing)];
    }

    private static int Rank(string name, string other, string text) =>
        name == text || other.Split('|').Any(o => o.Trim() == text) ? 0
        : name.StartsWith(text, StringComparison.Ordinal) ? 1
        : name.Contains(text, StringComparison.Ordinal) ? 2
        : other.Contains(text, StringComparison.Ordinal) ? 3
        : -1;
}
