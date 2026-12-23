using BookStudio.Core.Books;
using BookStudio.Core.Comics;

namespace BookStudio.Core.Stories;

/// <summary>What the owner asks the AI to do with one page's words.</summary>
public enum ImproveKind
{
    Page,
    Paragraph,
    Dialogue,
    Ending,
    Simpler,
    Creative,
    Feeling,
    Continuity,
}

/// <summary>One request to improve a page's words.</summary>
/// <param name="Line">The paragraph (or the comic caption or bubble) to change, from 1, for
/// <see cref="ImproveKind.Paragraph"/>. Null for the other kinds.</param>
/// <param name="Note">The owner's own wish, or null.</param>
public sealed record ImproveRequest(int Page, ImproveKind Kind, int? Line = null, string? Note = null);

/// <summary>How often the AI rewrote one page's words at the owner's request, and why the last try was not used.
/// Kept with the version's <see cref="StoryPlan"/>, so it moves on with every next version.</summary>
public sealed record WordRewrite(int Page, int Count, string? Problem = null);

/// <summary>Words a page had in an earlier version.</summary>
/// <param name="Version">The version that has them.</param>
/// <param name="Text">The page's text as stored.</param>
/// <param name="Words">The words to read: a comic's captions, bubbles and sounds.</param>
/// <param name="ReplacedBy">The note of the version that replaced these words.</param>
public sealed record EarlierWords(int Version, string Text, string Words, string? ReplacedBy);

/// <summary>The rules for improving one page's words with the AI (Phase 23): which pages, how often, what is asked, and
/// which words of an answer are used. The picture's scene never changes.</summary>
public static class WordImprovement
{
    /// <summary>AI rewrites of one page's words, like redraws. Settings can lower it, never raise it.</summary>
    public const int MaxRewrites = 3;

    public const int MaxNoteLength = 300;

    /// <summary>The check that the new words still say what the page's picture shows.</summary>
    public const string PictureCheck = "Words match the picture";

    /// <summary>The check that the new words follow the page before and lead to the page after.</summary>
    public const string LinkCheck = "Fits the pages around it";

    private const string NotePrefix = "Improving the words of page ";

    /// <summary>The note on a book while a page's words are being improved.</summary>
    public static string WorkingNote(int page) => $"{NotePrefix}{page}";

    public static bool IsWorking(Book book) => book.StatusNote?.StartsWith(NotePrefix, StringComparison.Ordinal) == true;

    public static bool IsWorkingOn(Book book, int page) => book.StatusNote == WorkingNote(page);

    public static string Label(ImproveKind kind) => kind switch
    {
        ImproveKind.Page => "Write this page again",
        ImproveKind.Paragraph => "Improve one part of it",
        ImproveKind.Dialogue => "Better dialogue",
        ImproveKind.Ending => "Better ending",
        ImproveKind.Simpler => "Simpler words",
        ImproveKind.Creative => "More imagination",
        ImproveKind.Feeling => "More feeling",
        ImproveKind.Continuity => "Fit the pages around it better",
        _ => kind.ToString(),
    };

    /// <summary>The kinds that make sense for a page: an ending only on the story's last page, one part only when there
    /// are several, dialogue only where a comic page has bubbles.</summary>
    public static IReadOnlyList<ImproveKind> KindsFor(BookVersion version, Page page) =>
        [.. Enum.GetValues<ImproveKind>().Where(k => k switch
        {
            ImproveKind.Ending => version.StoryPages(page.StoryNumber)[^1].Number == page.Number,
            ImproveKind.Paragraph => StoryWords.Lines(page).Count > 1,
            ImproveKind.Dialogue => ComicPageSpec.Parse(page.Text) is not { } comic || comic.Panels.Any(p => p.Bubbles.Count > 0),
            _ => true,
        })];

    /// <summary>Why this page's words can't be improved in the book's state, in plain words, or null when they can.</summary>
    public static string? NotAllowed(Book book, BookVersion version, Page page)
    {
        if (!BookTypes.IsStory(book.Type) || page.Text.Length == 0)
        {
            return "Only a story page has words to improve.";
        }

        if (page.Locked)
        {
            return "This page is locked. Unlock it to change its words.";
        }

        if (book.Type != BookType.StoryCollection)
        {
            return book.Status is BookStatus.Idea or BookStatus.DraftReady ? null : "Words can be improved while the story waits for you at Gate 1 or Gate 2.";
        }

        var part = version.StoryParts.FirstOrDefault(p => p.Number == page.StoryNumber);
        return part?.State == StoryPartState.Approved ? $"Story {part.Number} is approved. Open it again first, then improve its words."
            : book.Status == BookStatus.Generating && part?.State == StoryPartState.WordsReady && StoryPartRules.Current(version.StoryParts) == part ? null
            : "This story's words aren't waiting for you.";
    }

    /// <summary>What the AI is asked to do, as one line of the prompt's list of changes.</summary>
    public static string Instruction(ImproveRequest request)
    {
        var what = request.Kind switch
        {
            ImproveKind.Paragraph => $"change only line {request.Line}, to make it clearer and more alive. Give the other lines back exactly as they are",
            ImproveKind.Dialogue => "make what the characters say sound natural and like themselves, each with their own voice. Leave everything that is not spoken as it is",
            ImproveKind.Ending => "write a better ending: it solves the story's problem because of what the characters did, feels warm and complete, and does not preach or come too suddenly",
            ImproveKind.Simpler => "use simpler, shorter words and sentences that a child of this age knows, with the same meaning",
            ImproveKind.Creative => "make it more imaginative with one fresh, concrete detail or image, without changing what happens",
            ImproveKind.Feeling => "show what the characters feel through what they do and say, so that the child feels it too",
            ImproveKind.Continuity => "make it follow on from the page before and lead to the page after, with the same names, place, time and things",
            _ => "write it again so that it reads better aloud, with the same events",
        };
        return $"Page {request.Page}: {what}." + (request.Note is { } note ? $" The owner also asks: {note}" : "");
    }

    /// <summary>The lines to use from the AI's answer: all of them, only the chosen part, or only a comic's bubbles when
    /// the dialogue was asked for. Everything else stays word for word.</summary>
    public static List<string> Take(Page page, ImproveRequest request, IReadOnlyList<string> answer)
    {
        var now = StoryWords.Lines(page);
        if (request.Kind == ImproveKind.Paragraph && request.Line is { } line)
        {
            return [.. now.Select((words, i) => i == line - 1 ? answer[i] : words)];
        }

        return request.Kind == ImproveKind.Dialogue && StoryWords.Captions(page) is { Count: > 0 } captions
            ? [.. now.Select((words, i) => captions.Contains(i) ? words : answer[i])]
            : [.. answer];
    }

    /// <summary>What is wrong with the AI's lines for this request, in plain words, or null.</summary>
    public static string? Problem(Page page, ImproveRequest request, IReadOnlyList<string> answer, string? ageRange)
    {
        if (StoryWords.Problem(page, answer) is { } problem)
        {
            return problem;
        }

        var now = StoryWords.Lines(page);
        if (request.Kind == ImproveKind.Paragraph && answer.Count != now.Count)
        {
            return $"page {page.Number} must keep exactly {now.Count} lines, not {answer.Count}";
        }

        var next = Take(page, request, answer);
        if (next.Select(l => l.Trim()).SequenceEqual(now.Select(l => l.Trim())))
        {
            return $"page {page.Number} has the same words as before";
        }

        // A picture story page must still fit on its picture. A page that was already too long may stay so.
        return page.StoryNumber is null && ComicPageSpec.Parse(page.Text) is null
            && StoryRules.CheckWords(page.Text, ageRange).Passed && !StoryRules.CheckWords(next[0], ageRange).Passed
            ? $"page {page.Number} has more than {StoryRules.MaxWordsPerPage(ageRange)} words"
            : null;
    }

    /// <summary>The different words this page had before in the same story, newest first. A story that was written anew
    /// starts a new list: its pages tell something else.</summary>
    public static IReadOnlyList<EarlierWords> Earlier(Book book, int pageNumber)
    {
        var versions = book.Versions.OrderByDescending(v => v.Number).ToList();
        if (versions.Count == 0 || versions[0].Pages.FirstOrDefault(p => p.Number == pageNumber) is not { } now)
        {
            return [];
        }

        static string? Outline(BookVersion v, int? story) =>
            v.StoryPlan?.OutlineFor(story) is { } outline ? new StoryPlan().With(outline).ToJson() : null;

        var outline = Outline(versions[0], now.StoryNumber);
        var seen = new HashSet<string> { StoryWords.Plain(now) };
        var earlier = new List<EarlierWords>();
        for (var i = 1; i < versions.Count; i++)
        {
            var page = versions[i].Pages.FirstOrDefault(p => p.Number == pageNumber);
            if (page is null || page.StoryNumber != now.StoryNumber || versions[i].ManuscriptJson != versions[0].ManuscriptJson
                || Outline(versions[i], now.StoryNumber) != outline)
            {
                break;
            }

            if (page.Text.Length > 0 && StoryWords.WithWordsOf(now, page.Text) is not null && seen.Add(StoryWords.Plain(page)))
            {
                earlier.Add(new EarlierWords(versions[i].Number, page.Text, StoryWords.Plain(page), versions[i - 1].Notes));
            }
        }

        return earlier;
    }
}
