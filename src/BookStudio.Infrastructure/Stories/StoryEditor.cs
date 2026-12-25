using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Prompts;
using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Settings;

namespace BookStudio.Infrastructure.Stories;

/// <summary>The planning step shared by picture stories, comics and story collections (Phase 23): the outline comes
/// first, then the words are written from it. Every finished answer is kept until the story is saved, so a job that
/// stopped half way carries on without paying for the same answer again.</summary>
public sealed class StoryEditor(AiGateway ai, PromptLibrary prompts, BookDefaultsStore defaults, IFileStore files)
{
    /// <summary>Plans one story with the <c>story.plan</c> prompt.</summary>
    public async Task<PlannedStory> PlanAsync(Book book, StoryPlanRequest request, CancellationToken cancellationToken)
    {
        var options = await defaults.GetAsync(cancellationToken);
        var profile = AgeProfile.For(book.AgeRange, options.AgeProfiles);
        var extra = options.SuperheroTextFor(book) + request.Extra;
        var template = await prompts.GetAsync("story.plan", cancellationToken);
        var values = new Dictionary<string, string>
        {
            ["ageRange"] = book.AgeRange,
            ["style"] = profile.ForWriter(),
            ["feelings"] = AgeProfile.Feelings(book.AgeRange),
            ["book"] = request.Book,
            ["kind"] = request.Kind is { } kind ? $"{kind.Name}: {kind.Tone}{(kind.Check.Length > 0 ? $" ({kind.Check})" : "")}" : "choose the shape that suits the idea best",
            ["idea"] = request.Idea,
            ["theme"] = book.Theme,
            ["heroes"] = request.Heroes,
            ["earlier"] = request.Earlier,
            ["count"] = request.Count.ToString(CultureInfo.InvariantCulture),
            ["unit"] = request.Unit.ToLowerInvariant(),
        };
        var answer = await AskAsync(book, request.StoryNumber is { } n ? $"story {n} plan" : "story plan", template, values, extra: extra,
            json => StoryAnswer.Plan(json, request.Count), cancellationToken);
        var outline = StoryOutline.FromAnswer(answer.Text, request.StoryNumber);
        return new PlannedStory(
            outline,
            new StoryPromptUse(template.Key, template.Version, answer.Model, request.StoryNumber),
            $"{extra}\n\n{profile.ForWriter()}\n\n{outline.ForWriter(request.Unit)}");
    }

    /// <summary>One JSON prompt. The same question for the same book, asked again before <see cref="Finish"/>, gets the
    /// answer already paid for.</summary>
    internal async Task<StoryStep> AskAsync(Book book, string purpose, PromptTemplate template, IReadOnlyDictionary<string, string> values,
        string? extra, Func<string, IReadOnlyList<string>> check, CancellationToken cancellationToken)
    {
        var path = BookFiles.StorySteps(book.Id);
        var steps = await StepsAsync(path, cancellationToken);
        var question = $"{template.Key}\n{template.Version}\n{template.RenderSystem(values)}\n{template.Render(values)}\n{extra}";
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(question)));
        if (steps.TryGetValue(key, out var done) && PromptLibrary.Validate(template, done.Text).Count == 0 && check(done.Text).Count == 0)
        {
            return done;
        }

        var result = await ai.PromptJsonAsync(book.Id, purpose, template, values, extra, cancellationToken, check);
        var step = new StoryStep(result.Text, result.Model);
        steps[key] = step;

        // Paid for already: kept even when the job is being stopped.
        await files.SaveAsync(path, JsonSerializer.SerializeToUtf8Bytes(steps), CancellationToken.None);
        return step;
    }

    /// <summary>The story is saved: the kept answers are no longer needed, and a redo starts fresh.</summary>
    public void Finish(Guid bookId)
    {
        if (files.Exists(BookFiles.StorySteps(bookId)))
        {
            files.Delete(BookFiles.StorySteps(bookId));
        }
    }

    private async Task<Dictionary<string, StoryStep>> StepsAsync(string path, CancellationToken cancellationToken)
    {
        if (!files.Exists(path))
        {
            return [];
        }

        try
        {
            var steps = JsonSerializer.Deserialize<Dictionary<string, StoryStep>>(await files.ReadAsync(path, cancellationToken)) ?? [];
            return steps.Where(s => s.Value is { Text: not null, Model: not null }).ToDictionary(s => s.Key, s => s.Value);
        }
        catch (JsonException)
        {
            return [];
        }
    }
}

/// <summary>What to plan.</summary>
/// <param name="Book">"picture story book", "comic story book" or "short story in a collection".</param>
/// <param name="Unit">What one planned entry is: "Page" or "Part".</param>
/// <param name="Extra">More rules for the planner and the writer, such as a history book's facts.</param>
public sealed record StoryPlanRequest(string Book, string Idea, string Heroes, StoryKind? Kind, int Count, string Unit, int? StoryNumber = null, string Earlier = "none", string Extra = "");

/// <param name="ForWriter">The superhero rules (if any), the writing style and the outline, added after the writing prompt. Sent as extra text, so
/// prompts the owner edited get them too.</param>
public sealed record PlannedStory(StoryOutline Outline, StoryPromptUse Prompt, string ForWriter);

/// <summary>An answer that was paid for, and the model that gave it.</summary>
public sealed record StoryStep(string Text, string Model);
