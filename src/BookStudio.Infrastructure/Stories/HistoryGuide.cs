using System.Globalization;
using BookStudio.Core.Books;
using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Characters;
using BookStudio.Infrastructure.Prompts;
using Microsoft.Extensions.Options;

namespace BookStudio.Infrastructure.Stories;

/// <summary>What the AI is told in a history book, on top of the usual prompts: which real people are allowed, how the
/// story is told, and the facts the owner ticked. A book with characters of old tales gets the character library's rules in
/// the same places, and a book with a story of the story library gets that story. Sent as extra text, so prompts the owner edited get it too. Every text is empty in other books.</summary>
public sealed class HistoryGuide(PromptLibrary prompts, IOptions<HistoryOptions> options, LibraryCast library)
{
    /// <summary>For the plan of the book, before any person or fact is known.</summary>
    public Task<string> PlanTextAsync(Book book, CancellationToken cancellationToken) =>
        !HistoryRules.IsHistory(book) ? library.AllowedAsync(book, cancellationToken) : TextAsync($"real people who died more than {options.Value.MinYearsSinceDeath} years ago", "", ["history.people", "history.rules"], cancellationToken);

    /// <summary>For planning, writing and improving one story.</summary>
    public async Task<string> WriterTextAsync(Book book, BookVersion version, int? story, CancellationToken cancellationToken)
    {
        var concept = version.StoryParts.FirstOrDefault(p => p.Number == story)?.Concept;
        return !HistoryRules.IsHistory(book) ? await library.StoryRulesAsync(book, cancellationToken, concept)
            : await TextAsync(People(version, story), Facts(version, story), ["history.people", "history.rules"], cancellationToken) + await library.RetellingAsync(book, concept, cancellationToken);
    }

    /// <summary>For the safety checks and the translation: only which real people are allowed. Without a story, those of the
    /// whole book.</summary>
    public Task<string> PeopleTextAsync(Book book, BookVersion version, int? story, CancellationToken cancellationToken) =>
        !HistoryRules.IsHistory(book) ? library.AllowedAsync(book, cancellationToken) : TextAsync(People(version, story), "", ["history.people"], cancellationToken);

    /// <summary>For drawing and checking one story's pictures.</summary>
    public Task<string> PictureTextAsync(Book book, BookVersion version, int? story, CancellationToken cancellationToken) =>
        !HistoryRules.IsHistory(book) ? library.AllowedAsync(book, cancellationToken) : TextAsync(People(version, story), "", ["history.people", "history.pictures"], cancellationToken);

    /// <summary>The names the owner approved.</summary>
    public static string People(BookVersion version, int? story) =>
        string.Join(" and ", version.StoryParts.Where(p => story is null || p.Number == story).OrderBy(p => p.Number)
            .SelectMany(p => p.History?.People ?? []).Where(p => p.Approved).Select(p => p.Name).Distinct(StringComparer.OrdinalIgnoreCase)) is { Length: > 0 } names ? names : "nobody";

    /// <summary>The facts the owner ticked, numbered.</summary>
    public static string Facts(BookVersion version, int? story) =>
        string.Join(" ", (version.StoryParts.FirstOrDefault(p => p.Number == story)?.History?.Ticked ?? []).Select((f, i) => $"{(i + 1).ToString(CultureInfo.InvariantCulture)}. {f.Text}"));

    private async Task<string> TextAsync(string people, string facts, string[] keys, CancellationToken cancellationToken)
    {
        var values = new Dictionary<string, string>
        {
            ["people"] = people,
            ["facts"] = facts,
            ["leaveOut"] = string.Join(", ", options.Value.NeverUsed),
            ["years"] = options.Value.MinYearsSinceDeath.ToString(CultureInfo.InvariantCulture),
        };
        var text = "";
        foreach (var key in keys)
        {
            text += "\n\n" + (await prompts.GetAsync(key, cancellationToken)).RenderSections(values);
        }

        return text;
    }
}
