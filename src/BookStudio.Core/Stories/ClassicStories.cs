using BookStudio.Core.Characters;

namespace BookStudio.Core.Stories;

/// <summary>What the owner is looking for in the story library. Empty parts don't narrow the search.</summary>
public sealed record StorySearch(string? Text = null, string? Size = null, string? Part = null, string? Age = null, string? Kind = null, bool ReadyOnly = false);

/// <summary>The story library, held in memory, the best known first. Searching calls no AI and no database.</summary>
public sealed class ClassicStories
{
    private readonly Dictionary<string, ClassicStory> byId;
    private readonly List<(ClassicStory Story, string Name, string Other)> entries;

    public ClassicStories(IEnumerable<ClassicStory> stories)
    {
        All = stories.ToList();
        byId = All.ToDictionary(s => s.Id, StringComparer.OrdinalIgnoreCase);
        entries = [.. All.Select(s => (s, ClassicCharacters.Plain(s.Name), ClassicCharacters.Plain($"{s.Who} | {s.Group} | {s.Origin} | {s.Source} | {s.Lesson}")))];
    }

    public IReadOnlyList<ClassicStory> All { get; }

    public ClassicStory? Find(string? id) => id is not null && byId.TryGetValue(id, out var found) ? found : null;

    /// <summary>The stories that fit; with words typed, those with the words in their name come first.</summary>
    public IReadOnlyList<ClassicStory> Search(StorySearch search)
    {
        var text = ClassicCharacters.Plain(search.Text);
        return [.. entries
            .Where(e => (string.IsNullOrEmpty(search.Size) || e.Story.Big == (search.Size == StoryLibrary.Big))
                && (string.IsNullOrEmpty(search.Part) || e.Story.Part == search.Part)
                && (string.IsNullOrEmpty(search.Age) || e.Story.Age == search.Age)
                && (string.IsNullOrEmpty(search.Kind) || e.Story.Kind == search.Kind)
                && (!search.ReadyOnly || e.Story.Ready)
                && (e.Name.Contains(text, StringComparison.Ordinal) || e.Other.Contains(text, StringComparison.Ordinal)))
            .OrderBy(e => e.Name.Contains(text, StringComparison.Ordinal) ? 0 : 1)
            .Select(e => e.Story)];
    }
}
