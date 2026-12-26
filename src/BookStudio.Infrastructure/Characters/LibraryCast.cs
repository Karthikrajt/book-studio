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

        if (!LibraryStars.CanBe(type))
        {
            throw new InvalidOperationException("Characters from the library can star in picture stories and comics only.");
        }

        var chosen = ids.Distinct(StringComparer.OrdinalIgnoreCase).Select(id => library.Find(id) ?? throw new InvalidOperationException("One of the characters isn't in the library any more. Take it out and try again.")).ToList();
        if (chosen.Count > LibraryStars.Max)
        {
            throw new InvalidOperationException($"Choose at most {LibraryStars.Max} characters from the library.");
        }

        foreach (var character in chosen)
        {
            if (LibraryStars.WhyNot(character, safety) is { } reason)
            {
                throw new InvalidOperationException($"{character.Name} can't star in a book: {reason}.");
            }
        }

        return string.Join(',', chosen.Select(c => c.Id));
    }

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
        var who = string.Join(" ", chosen.Select((c, i) =>
            $"{members[i].Describe().TrimEnd('.')}. {members[i].Name} is {string.Join(", ", c.Personality)}, from the old tale \"{c.Story}\" ({c.Culture}): {c.Summary.TrimEnd('.')}."
            + (c.NeedsGentleRetelling ? $" The old tale of {members[i].Name} has parts that are too dark for children: leave them out." : "")
            + (c.Sacred ? $" {members[i].Name} is sacred to many people: respectful, never silly, never beaten or mocked." : "")));
        return $" {(await prompts.GetAsync("library.story-rules", cancellationToken)).Render(new Dictionary<string, string> { ["characters"] = who }).Trim()} {await AllowedAsync(members, cancellationToken)}";
    }

    /// <summary>For the safety checks, the pictures and the translation, which refuse known characters: these are allowed, but a
    /// copy of a film's or studio's design is not. Empty in other books.</summary>
    public async Task<string> AllowedAsync(Book book, CancellationToken cancellationToken = default) =>
        Members(book) is { Count: > 0 } members ? " " + await AllowedAsync(members, cancellationToken) : "";

    private async Task<string> AllowedAsync(List<BibleCharacter> members, CancellationToken cancellationToken) =>
        (await prompts.GetAsync("library.allowed", cancellationToken)).Render(new Dictionary<string, string> { ["names"] = string.Join(" and ", members.Select(m => m.Name)) }).Trim();
}
