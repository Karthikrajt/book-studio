using BookStudio.Core.Books;
using BookStudio.Core.Characters;
using BookStudio.Infrastructure.Prompts;

namespace BookStudio.Infrastructure.Characters;

/// <summary>The characters of old tales that the owner chose for a book, and the stored <c>library.*</c> prompts that tell the
/// writer about them and the checks that they are allowed.</summary>
public sealed class LibraryCast(ClassicCharacters library, PromptLibrary prompts, ContentSafety safety)
{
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

    /// <summary>Characters that the idea names but the book doesn't have, for the owner to put in. None in a book with a cast
    /// of its own.</summary>
    public IReadOnlyList<ClassicCharacter> Missing(Book book) =>
        book.LibraryCharacterIds is not null || book.KiteSquad || book.Superheroes ? [] : LibraryStars.NamedIn(book.Idea, book.Type, library, safety);

    /// <summary>The chosen characters with their looks, for the look of the book.</summary>
    public List<BibleCharacter> Members(Book book) => LibraryStars.Cast(Chosen(book), safety);

    /// <summary>For planning, writing and improving the story: who they are and how to retell their tales. Empty in other books.</summary>
    public async Task<string> StoryRulesAsync(Book book, CancellationToken cancellationToken = default)
    {
        var chosen = Chosen(book);
        if (chosen.Count == 0)
        {
            return "";
        }

        var members = LibraryStars.Cast(chosen, safety);
        var who = string.Join(" ", chosen.Select((c, i) => About(c, members[i])));
        return $" {(await prompts.GetAsync("library.story-rules", cancellationToken)).Render(new Dictionary<string, string> { ["characters"] = who }).Trim()} {await AllowedAsync(members, cancellationToken)}";
    }

    private static string About(ClassicCharacter character, BibleCharacter member) =>
        $"{member.Describe().TrimEnd('.')}. {member.Name} is {string.Join(", ", character.Personality)}, from the old tale \"{character.Story}\" ({character.Culture}): {character.Summary.TrimEnd('.')}."
        + (character.NeedsGentleRetelling ? $" The old tale of {member.Name} has parts that are too dark for children: leave them out." : "")
        + (character.Sacred ? $" {member.Name} is sacred to many people: respectful, never silly, never beaten or mocked." : "");

    /// <summary>For the page list of a drawing book: which character each page shows, and what it is known for.</summary>
    public async Task<string> DrawingPlanAsync(Book book, CancellationToken cancellationToken = default)
    {
        var chosen = Chosen(book);
        var members = LibraryStars.Cast(chosen, safety);
        var shares = LibraryStars.PageShares(chosen.Count, book.PageCount);
        var first = 1;
        var pages = new List<string>();
        for (var i = 0; i < chosen.Count; i++)
        {
            var count = shares.Count(s => s == i);
            pages.Add($"{(count == 1 ? $"Page {first}" : $"Pages {first} to {first + count - 1}")}: {About(chosen[i], members[i])}");
            first += count;
        }

        var values = new Dictionary<string, string> { ["steps"] = HowToDraw.Steps(book.AgeRange).ToString(System.Globalization.CultureInfo.InvariantCulture), ["pages"] = string.Join(" ", pages) };
        return $"{(await prompts.GetAsync(book.Type == BookType.HowToDraw ? "library.draw-plan" : "library.colouring-plan", book, cancellationToken)).Render(values).Trim()} {await AllowedAsync(members, cancellationToken)}";
    }

    /// <summary>The chosen characters that one page of a drawing book shows, by the names in its words. Empty in other books.</summary>
    public IReadOnlyList<BibleCharacter> OnPage(Book book, Page page) =>
        LibraryStars.HasOwnPages(book.Type) && book.LibraryCharacterIds is not null ? LibraryStars.On(Members(book), page.Subject) : [];

    /// <summary>For the check of one page's picture: how its characters look, and that they are allowed.</summary>
    public async Task<string> CheckAsync(IReadOnlyList<BibleCharacter> onPage, CancellationToken cancellationToken = default) =>
        onPage.Count == 0 ? "" : $" {string.Join(" ", onPage.Select(c => c.Describe()))} {await AllowedAsync(onPage, cancellationToken)}";

    /// <summary>For the safety checks, the pictures and the translation, which refuse known characters: these are allowed, but a
    /// copy of a film's or studio's design is not. Empty in other books.</summary>
    public async Task<string> AllowedAsync(Book book, CancellationToken cancellationToken = default) =>
        Members(book) is { Count: > 0 } members ? " " + await AllowedAsync(members, cancellationToken) : "";

    public async Task<string> AllowedAsync(IReadOnlyList<BibleCharacter> members, CancellationToken cancellationToken) =>
        (await prompts.GetAsync("library.allowed", cancellationToken)).Render(new Dictionary<string, string> { ["names"] = string.Join(" and ", members.Select(m => m.Name)) }).Trim();
}
