using BookStudio.Core.Books;
using BookStudio.Core.Stories;

namespace BookStudio.Core.Characters;

/// <summary>What the owner is looking for on the page Gods. Empty parts don't narrow the search.</summary>
public sealed record GodSearch(string? Text = null, string? Group = null, bool WithStories = false);

/// <summary>The gods and sacred figures of the character library with the stories of the story library about them (Phase 87).
/// Held in memory: looking around calls no AI and no database.</summary>
public sealed class Gods
{
    /// <summary>The groups of the page, those of India first.</summary>
    public static readonly System.Collections.Immutable.ImmutableArray<string> Groups =
    [
        "Shiva, Ganesha and Murugan", "Goddesses of India", "Vishnu, Brahma and the sky gods", "Krishna and his friends", "Rama, Hanuman and the Ramayana",
        "Heroes of the Mahabharata", "Village and regional gods of India", "Greece and Rome", "Egypt", "Northern and Celtic Europe", "China, Japan and East Asia",
        "Near East and Persia", "Africa", "The Americas", "Pacific and Australia",
    ];

    private readonly ClassicCharacters characters;
    private readonly Dictionary<string, List<ClassicStory>> stories;

    public Gods(ClassicCharacters characters, ClassicStories library)
    {
        this.characters = characters;
        All = [.. characters.Search(new CharacterSearch()).Where(c => GroupOf(c) is not null)];
        // The stories that are mostly about the god first, and of those the best known.
        stories = library.All.Where(s => !s.True).SelectMany(s => s.Characters.Distinct().Select(id => (Id: id, Story: s)))
            .GroupBy(x => x.Id, x => x.Story).ToDictionary(g => g.Key, g => g.OrderBy(s => s.Characters[0] == g.Key ? 0 : 1).ToList(), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>The best known first.</summary>
    public IReadOnlyList<ClassicCharacter> All { get; }

    public ClassicCharacter? Find(string? id) => characters.Find(id) is { } found && GroupOf(found) is not null ? found : null;

    /// <summary>The old stories this god is in, its own first.</summary>
    public IReadOnlyList<ClassicStory> StoriesOf(ClassicCharacter god) => stories.GetValueOrDefault(god.Id) ?? [];

    /// <summary>The stories that can become pages of this god's colouring book, as many as one book can have.</summary>
    public IReadOnlyList<ClassicStory> ForColouring(ClassicCharacter god) => [.. StoriesOf(god).Where(s => s.Ready).Take(StoryPartRules.MaxStories)];

    /// <summary>In the order of the groups, unless the owner searches for a name.</summary>
    public IReadOnlyList<ClassicCharacter> Search(GodSearch search) => string.IsNullOrWhiteSpace(search.Text)
        ? [.. Found(search).OrderBy(c => Groups.IndexOf(GroupOf(c)!))]
        : [.. Found(search)];

    private IEnumerable<ClassicCharacter> Found(GodSearch search) =>
        characters.Search(new CharacterSearch(search.Text)).Where(c => GroupOf(c) is { } group
            && (string.IsNullOrEmpty(search.Group) || group == search.Group)
            && (!search.WithStories || StoriesOf(c).Any(s => s.Ready)));

    /// <summary>The group a character stands in, or null when it isn't a god or, in India, a sacred figure.</summary>
    public static string? GroupOf(ClassicCharacter character)
    {
        var indian = character.Category.StartsWith("Indian", StringComparison.Ordinal);
        return character.Kind != "Deity" && !(indian && character.Sacred) ? null
            // He is in both, and his own stories are those of the cowherds.
            : character.Name == "Krishna" ? Groups[3]
            : character.Subcategory switch
            {
                "Shiva, Parvati and Ganesha" => Groups[0],
                "Goddesses" => Groups[1],
                "Krishna stories" => Groups[3],
                "Ramayana" => Groups[4],
                "Mahabharata" => Groups[5],
                "Tamil saints and village gods" or "Gods of regions" => Groups[6],
                "North African and Egyptian tales" => Groups[8],
                "Norse myths" => Groups[9],
                "Māori traditions" or "Hawaiian legends" or "Pacific island stories" or "Aboriginal Australian stories" => Groups[14],
                _ => character.Category switch
                {
                    "Indian Mythology Characters" => Groups[2],
                    "Indian Folklore Characters" => Groups[6],
                    "Greek and Roman Mythology" => Groups[7],
                    "European Folklore" => Groups[9],
                    "Asian Folklore" => Groups[10],
                    "African Folklore" => Groups[12],
                    "American and Latin American Folklore" => Groups[13],
                    _ => Groups[11],
                },
            };
    }
}
