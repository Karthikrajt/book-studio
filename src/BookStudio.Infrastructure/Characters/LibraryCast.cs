using BookStudio.Core.Books;
using BookStudio.Core.Characters;
using BookStudio.Core.Stories;
using BookStudio.Core.Things;
using BookStudio.Infrastructure.Prompts;

namespace BookStudio.Infrastructure.Characters;

/// <summary>The characters of old tales that the owner chose for a book, and the stored <c>library.*</c> prompts that tell the
/// writer about them and the checks that they are allowed. Also the stories of the story library that a book tells, and the
/// things of the thing library in it (prompts <c>things.*</c>).</summary>
public sealed class LibraryCast(ClassicCharacters library, ClassicStories stories, LibraryThings things, PromptLibrary prompts, ContentSafety safety, TimeProvider clock)
{
    /// <summary>The things of the thing library that the owner chose for this book.</summary>
    public IReadOnlyList<LibraryThing> Things(Book book) => [.. ThingRules.Ids(book.LibraryThingIds).Select(things.Find).OfType<LibraryThing>()];

    /// <summary>The thing IDs to keep with a new book, or null when there are none. Throws, in words for the owner, when a thing
    /// can't be in this kind of book.</summary>
    public string? ChooseThings(BookType type, IReadOnlyList<string>? ids, int characters)
    {
        var chosen = (ids ?? []).Distinct(StringComparer.OrdinalIgnoreCase).Select(id => things.Find(id) ?? throw new InvalidOperationException("One of the things isn't in the library any more. Take it out and try again.")).ToList();
        if (ThingRules.Problem(type, chosen, characters, clock.GetUtcNow().Year) is { } problem)
        {
            throw new InvalidOperationException(problem);
        }

        return chosen.Count == 0 ? null : string.Join(',', chosen.Select(t => t.Id));
    }

    public IReadOnlyList<ClassicCharacter> Chosen(Book book) =>
        LibraryStars.Ids(book.LibraryCharacterIds).Select(library.Find).OfType<ClassicCharacter>().ToList();

    /// <summary>The IDs to keep with a new book, or null when no character was chosen. Throws, in words for the owner, when a
    /// character or this kind of book isn't allowed.</summary>
    public string? Choose(BookType type, IReadOnlyList<string>? ids)
    {
        if (ids is not { Count: > 0 })
        {
            return null;
        }

        var chosen = ids.Distinct(StringComparer.OrdinalIgnoreCase).Select(id => library.Find(id) ?? throw new InvalidOperationException("One of the characters isn't in the library any more. Take it out and try again.")).ToList();
        if (LibraryStars.Problem(type, chosen, safety) is { } problem)
        {
            throw new InvalidOperationException(problem);
        }

        return string.Join(',', chosen.Select(c => c.Id));
    }

    /// <summary>The stories of the story library that this book tells.</summary>
    public IReadOnlyList<ClassicStory> Stories(Book book) => [.. StoryLibrary.Ids(book.LibraryStoryIds).Select(stories.Find).OfType<ClassicStory>()];

    /// <summary>The story IDs to keep with a new book, or null when there are none. A collection keeps the stories its lines still
    /// name. Throws, in words for the owner, when a story can't be in this kind of book.</summary>
    public string? ChooseStories(BookType type, string? storyKind, string? concepts, IReadOnlyList<string>? ids, IReadOnlyList<string>? characterIds = null)
    {
        var chosen = (ids ?? []).Distinct(StringComparer.OrdinalIgnoreCase).Select(id => stories.Find(id) ?? throw new InvalidOperationException("One of the stories isn't in the library any more. Take it out and try again."))
            .Where(s => type != BookType.StoryCollection || StoryLibrary.In(concepts, [s]) is not null).ToList();
        if (StoryLibrary.Problem(type, storyKind, chosen, characterIds) is { } problem)
        {
            throw new InvalidOperationException(problem);
        }

        return chosen.Count == 0 ? null : string.Join(',', chosen.Select(s => s.Id));
    }

    /// <summary>The characters of a library story that keep their names and looks: those ready to use, the most important first.</summary>
    private List<BibleCharacter> StoryCast(ClassicStory story) =>
        LibraryStars.Cast(StoryLibrary.Stars(story, library, safety), safety);

    /// <summary>Everybody from an old tale who may be named in this book: the chosen characters, and in a collection those of its
    /// stories.</summary>
    private List<BibleCharacter> Named(Book book) =>
        [.. Characters(book).Concat(book.Type == BookType.StoryCollection ? Stories(book).SelectMany(StoryCast) : []).DistinctBy(c => c.Name)];

    /// <summary>For a story from the story library: what happens in it, that it is told anew, who may be named and what to be
    /// careful with. A true story sends only the care note, because its facts are the ones the owner ticked. In a collection,
    /// <paramref name="concept"/> says which story. Empty when there is none.</summary>
    public async Task<string> RetellingAsync(Book book, string? concept, CancellationToken cancellationToken = default)
    {
        var told = Stories(book);
        if (LibraryStars.HasOwnPages(book.Type) && told.Count > 1)
        {
            return await StoriesOfOneAsync(book, told, cancellationToken);
        }

        if ((book.Type == BookType.StoryCollection ? StoryLibrary.In(concept, told) : told.FirstOrDefault()) is not { } story || (story.True && story.Care.Length == 0))
        {
            return "";
        }

        var cast = book.Type == BookType.StoryCollection ? StoryCast(story) : Characters(book);
        var values = new Dictionary<string, string>
        {
            ["name"] = story.Name,
            ["origin"] = story.Origin,
            ["story"] = story.Story,
            ["who"] = story.Who,
            ["lesson"] = story.Lesson,
            ["names"] = cast.Count == 0 ? "nobody" : string.Join(" and ", cast.Select(c => c.Name)),
            ["care"] = story.Care.Length == 0 ? "nothing special" : story.Care,
        };
        var key = story.True ? "library.true-story" : LibraryStars.HasOwnPages(book.Type) ? "library.tale-pages" : "library.tale";
        var text = " " + (await prompts.GetAsync(key, cancellationToken)).Render(values).Trim();
        return book.Type != BookType.StoryCollection || cast.Count == 0 ? text
            : $"{text} How they look: {string.Join(" ", cast.Select(c => c.Describe()))}{await CharactersAllowedAsync(cast, cancellationToken)}";
    }

    /// <summary>For a colouring book about one god or hero: the old stories its scenes come from.</summary>
    private async Task<string> StoriesOfOneAsync(Book book, IReadOnlyList<ClassicStory> told, CancellationToken cancellationToken) =>
        " " + (await prompts.GetAsync("library.stories-pages", cancellationToken)).Render(new Dictionary<string, string>
        {
            ["stories"] = string.Join(" ", told.Select((s, i) => $"{i + 1}. \"{s.Name}\": {s.Story}{(s.Care.Length == 0 ? "" : $" (Be careful with: {s.Care}.)")}")),
            ["names"] = string.Join(" and ", Characters(book).Select(c => c.Name)),
        }).Trim();

    /// <summary>Characters that the idea names but the book doesn't have, for the owner to put in. None in a book with a cast
    /// of its own.</summary>
    public IReadOnlyList<ClassicCharacter> Missing(Book book) =>
        book.LibraryCharacterIds is not null || book.LibraryThingIds is not null || book.KiteSquad || book.Superheroes ? [] : LibraryStars.NamedIn(book.Idea, book.Type, library, safety);

    private List<BibleCharacter> Characters(Book book) => LibraryStars.Cast(Chosen(book), safety);

    /// <summary>The chosen characters with their looks, for the look of the book. In a drawing book the chosen things follow them,
    /// because they have pages of their own too.</summary>
    public List<BibleCharacter> Members(Book book) =>
        [.. Characters(book), .. LibraryStars.HasOwnPages(book.Type) ? Things(book).Select(ThingRules.Member) : []];

    /// <summary>The members that have one page only, as positions among them: flags always look the same.</summary>
    public IReadOnlySet<int> OnePageOnly(Book book)
    {
        var characters = Chosen(book).Count;
        return Things(book).Select((t, i) => (t.IsFlag, At: characters + i)).Where(t => t.IsFlag).Select(t => t.At).ToHashSet();
    }

    /// <summary>A book of flags only has one page for each and no more.</summary>
    public bool OnlyFlags(string? ids) => ThingRules.Ids(ids).Select(things.Find).ToList() is { Count: > 0 } chosen && chosen.All(t => t is { IsFlag: true });

    /// <summary>The members that may be on the cover: not a flag or a real person.</summary>
    public List<BibleCharacter> CoverMembers(Book book)
    {
        var not = Things(book).Where(t => !ThingRules.OnCover(t)).Select(t => t.Name).ToHashSet();
        return [.. Members(book).Where(m => !not.Contains(m.Name))];
    }

    /// <summary>For planning, writing and improving the story: who they are and how to retell their tales, and the story of the
    /// story library it tells. Empty in other books.</summary>
    public async Task<string> StoryRulesAsync(Book book, CancellationToken cancellationToken = default, string? concept = null) =>
        await CastRulesAsync(book, cancellationToken) + await ThingRulesAsync(book, cancellationToken) + await RetellingAsync(book, concept, cancellationToken);

    private async Task<string> ThingRulesAsync(Book book, CancellationToken cancellationToken) =>
        Things(book) is not { Count: > 0 } chosen ? ""
            : " " + (await prompts.GetAsync("things.story-rules", cancellationToken)).Render(new Dictionary<string, string> { ["things"] = string.Join(" ", chosen.Select(About)) }).Trim();

    private static string About(LibraryThing thing) => $"{ThingRules.Member(thing).Describe().TrimEnd('.')}. True fact: {thing.Fact}";

    private async Task<string> CastRulesAsync(Book book, CancellationToken cancellationToken)
    {
        var chosen = Chosen(book);
        if (chosen.Count == 0)
        {
            return "";
        }

        var members = LibraryStars.Cast(chosen, safety);
        var who = string.Join(" ", chosen.Select((c, i) => About(c, members[i])));
        return $" {(await prompts.GetAsync("library.story-rules", cancellationToken)).Render(new Dictionary<string, string> { ["characters"] = who }).Trim()}{await CharactersAllowedAsync(members, cancellationToken)}";
    }

    private static string About(ClassicCharacter character, BibleCharacter member) =>
        $"{member.Describe().TrimEnd('.')}. {member.Name} is {string.Join(", ", character.Personality)}, from the old tale \"{character.Story}\" ({character.Culture}): {character.Summary.TrimEnd('.')}."
        + (character.NeedsGentleRetelling ? $" The old tale of {member.Name} has parts that are too dark for children: leave them out." : "")
        + (character.Sacred ? $" {member.Name} is sacred to many people: respectful, never silly, never beaten or mocked." : "");

    /// <summary>For the page list of a drawing book: which character each page shows, and what it is known for.</summary>
    public async Task<string> DrawingPlanAsync(Book book, CancellationToken cancellationToken = default)
    {
        var chosen = Chosen(book);
        var characters = LibraryStars.Cast(chosen, safety);
        var about = chosen.Select((c, i) => About(c, characters[i])).Concat(Things(book).Select(About)).ToList();
        var shares = LibraryStars.PageShares(about.Count, book.PageCount, OnePageOnly(book));
        var first = 1;
        var pages = new List<string>();
        for (var i = 0; i < about.Count; i++)
        {
            var count = shares.Count(s => s == i);
            pages.Add($"{(count == 1 ? $"Page {first}" : $"Pages {first} to {first + count - 1}")}: {about[i]}");
            first += count;
        }

        var values = new Dictionary<string, string> { ["steps"] = HowToDraw.Steps(book.AgeRange).ToString(System.Globalization.CultureInfo.InvariantCulture), ["pages"] = string.Join(" ", pages) };
        var key = (book.LibraryThingIds is null ? "library." : "things.") + (book.Type == BookType.HowToDraw ? "draw-plan" : "colouring-plan");
        return $"{(await prompts.GetAsync(key, book, cancellationToken)).Render(values).Trim()}{await AllowedAsync(book, cancellationToken)}{await SacredStepsAsync(book, Characters(book), "howtodraw.sacred-plan", cancellationToken)}";
    }

    /// <summary>For a how to draw book: what the plan, a step sheet or its check must know about the gods and sacred figures
    /// among these characters, so that no step shows one in parts, and in a children's book that they are drawn as children (the
    /// owner's decision of 2027-01-02). Without a prompt key only the second. Empty when there are none.</summary>
    public async Task<string> SacredStepsAsync(Book book, IReadOnlyList<BibleCharacter> shown, string? promptKey, CancellationToken cancellationToken = default)
    {
        if (book.Type != BookType.HowToDraw)
        {
            return "";
        }

        var chosen = Chosen(book);
        var names = LibraryStars.Cast(chosen, safety).Where((_, i) => chosen[i].Sacred).Select(c => c.Name).Intersect(shown.Select(c => c.Name)).ToList();
        var text = "";
        foreach (var key in names.Count == 0 ? [] : new[] { promptKey, GrownUps.Are(book.AgeRange) ? null : "howtodraw.child-gods" }.OfType<string>())
        {
            text += " " + (await prompts.GetAsync(key, cancellationToken)).Render(new Dictionary<string, string> { ["names"] = string.Join(" and ", names) }).Trim();
        }

        return text;
    }

    /// <summary>The things that one page of a drawing book shows, by the names in its words.</summary>
    public IReadOnlyList<LibraryThing> ThingsOn(Book book, Page page)
    {
        var names = OnPage(book, page).Select(m => m.Name).ToHashSet();
        return [.. Things(book).Where(t => names.Contains(t.Name))];
    }

    /// <summary>The flag whose page this is, or null. The app has its page ready, so nothing is drawn by AI.</summary>
    public LibraryThing? FlagOn(Book book, Page page) =>
        OnPage(book, page).Count == 1 && ThingsOn(book, page) is [{ IsFlag: true } flag] ? flag : null;

    /// <summary>The page list with the library's own facts: each thing's first page prints its checked fact, a flag's page is only
    /// the flag, and nothing more is told about a real person.</summary>
    internal List<Colouring.ColouringGenerator.PlannedPage> WithFacts(Book book, List<Colouring.ColouringGenerator.PlannedPage> pages)
    {
        var chosen = Things(book);
        var members = Members(book);
        var told = new HashSet<string>();
        return [.. pages.Select(page =>
        {
            var named = LibraryStars.On(members, page.Subject);
            return named is not [var only] || chosen.FirstOrDefault(t => t.Name == only.Name) is not { } thing ? page
                : thing.IsFlag ? new(thing.Name, thing.Name, thing.Fact)
                : told.Add(thing.Id) ? page with { Fact = thing.Fact }
                : thing.IsPerson ? page with { Fact = null }
                : page;
        })];
    }

    /// <summary>The chosen characters that one page of a drawing book shows, by the names in its words. Empty in other books.</summary>
    public IReadOnlyList<BibleCharacter> OnPage(Book book, Page page) =>
        LibraryStars.HasOwnPages(book.Type) && (book.LibraryCharacterIds ?? book.LibraryThingIds) is not null ? LibraryStars.On(Members(book), page.Subject) : [];

    /// <summary>For the check of one page's picture: how its characters look, and that they are allowed.</summary>
    public async Task<string> CheckAsync(Book book, IReadOnlyList<BibleCharacter> onPage, CancellationToken cancellationToken = default) =>
        onPage.Count == 0 ? "" : $" {string.Join(" ", onPage.Select(c => c.Describe()))}{await AllowedAsync(book, onPage, cancellationToken)}";

    /// <summary>For the safety checks, the pictures and the translation, which refuse known characters and real people: these are
    /// allowed, but a copy of a film's or studio's design is not. Empty in other books.</summary>
    public async Task<string> AllowedAsync(Book book, CancellationToken cancellationToken = default) =>
        await CharactersAllowedAsync(Named(book), cancellationToken) + await PeopleAllowedAsync(Things(book), cancellationToken);

    /// <summary>The same for one page, with a space in front. Empty when everything on it is allowed anyway, such as an animal.</summary>
    public async Task<string> AllowedAsync(Book book, IReadOnlyList<BibleCharacter> onPage, CancellationToken cancellationToken)
    {
        var names = Things(book).Where(t => onPage.Any(m => m.Name == t.Name)).ToList();
        return await CharactersAllowedAsync([.. onPage.Where(m => names.All(t => t.Name != m.Name))], cancellationToken) + await PeopleAllowedAsync(names, cancellationToken);
    }

    /// <summary>For the cover: the characters that are allowed, and that no flag and no real person is on it.</summary>
    public async Task<string> CoverAllowedAsync(Book book, CancellationToken cancellationToken) =>
        await CharactersAllowedAsync(Named(book), cancellationToken)
        + await SacredStepsAsync(book, Characters(book), null, cancellationToken)
        + (Things(book).All(ThingRules.OnCover) ? "" : " " + (await prompts.GetAsync("things.cover", cancellationToken)).Text.Trim());

    private async Task<string> CharactersAllowedAsync(IReadOnlyList<BibleCharacter> members, CancellationToken cancellationToken) =>
        members.Count == 0 ? "" : " " + (await prompts.GetAsync("library.allowed", cancellationToken)).Render(new Dictionary<string, string> { ["names"] = string.Join(" and ", members.Select(m => m.Name)) }).Trim();

    private async Task<string> PeopleAllowedAsync(IReadOnlyList<LibraryThing> shown, CancellationToken cancellationToken) =>
        shown.Where(t => t.IsPerson).Select(t => $"{t.Name} ({ThingRules.Years(t)})").ToList() is not { Count: > 0 } people ? ""
            : " " + (await prompts.GetAsync("things.people", cancellationToken)).Render(new Dictionary<string, string> { ["names"] = string.Join(" and ", people) }).Trim();
}
