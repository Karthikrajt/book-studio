using System.Text.Json;
using System.Text.Json.Nodes;
using BookStudio.Core.Books;
using BookStudio.Core.Prompts;
using BookStudio.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Prompts;

/// <summary>Reads the active version of each prompt from the database, and adds the starting prompts
/// (from default-prompts.json) the first time the app runs. Editing a prompt in Settings saves a new version.</summary>
public sealed class PromptLibrary(BookStudioDbContext db)
{
    public async Task<PromptTemplate> GetAsync(string key, CancellationToken cancellationToken = default)
    {
        return await db.PromptTemplates.AsNoTracking()
            .Where(p => p.Key == key && p.Active)
            .OrderByDescending(p => p.Version)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException($"No active prompt named {key}.");
    }

    /// <summary>The active version of a prompt for this book. In a book for adults the words of a children's book are
    /// changed first (<c>grownup.words</c>), so no request asks for both.</summary>
    public async Task<PromptTemplate> GetAsync(string key, Book book, CancellationToken cancellationToken = default)
    {
        var template = await GetAsync(key, cancellationToken);
        if (GrownUps.Are(book.AgeRange))
        {
            // Read without tracking, so the stored prompt never changes.
            template.Text = GrownUps.Reword(template.Text, (await GetAsync("grownup.words", cancellationToken)).Text);
        }

        return template;
    }

    /// <summary>The active prompts, in the order the steps happen.</summary>
    public async Task<List<PromptTemplate>> ListActiveAsync(CancellationToken cancellationToken = default)
    {
        var active = await db.PromptTemplates.AsNoTracking().Where(p => p.Active).ToListAsync(cancellationToken);
        return active.OrderBy(p => Order.IndexOf(p.Key) is var i && i < 0 ? int.MaxValue : i).ThenBy(p => p.Key).ToList();
    }

    private static readonly List<string> Order =
        ["ideas.suggest", "income.plan", "colouring.page-list", "book.printable-words", "book.visual-bible", "colouring.line-art", "colouring.auto-redraw", "colouring.vision-check", "colouring.cover-art", "colouring.cover-check", "example.page-plan", "example.variety-plan", "example.views", "example.colours", "example.page-look", "example.picture", "example.auto-redraw", "example.vision-check", "story.plan", "story.write", "story.chart", "story.picture", "story.auto-redraw", "picture.fixes", "story.vision-check", "story.cover-art", "collection.plan", "collection.write-story", "collection.story-check", "history.facts", "history.people", "history.rules", "history.pictures", "history.fact-check", "squad.style", "squad.page-plan", "squad.story-rules", "anime.style", "library.story-rules", "library.draw-plan", "library.colouring-plan", "library.allowed", "library.tale", "library.tale-pages", "library.stories-pages", "library.true-story", "things.draw-plan", "things.colouring-plan", "things.story-rules", "things.people", "things.cover", "grownup.plan", "grownup.style", "grownup.words", "grownup.check", "story.translate", "comic.script", "comic.page-picture", "comic.panel-picture", "comic.auto-redraw", "comic.vision-check", "comic.cover-art", "character.sheet", "character.sheet-check", "check.text-safety", "story.review", "story.improve", "story.page-check", "listing.write", "ai.test-text", "ai.test-picture"];

    /// <summary>Every version of one prompt, newest first.</summary>
    public async Task<List<PromptTemplate>> HistoryAsync(string key, CancellationToken cancellationToken = default) =>
        await db.PromptTemplates.AsNoTracking().Where(p => p.Key == key).OrderByDescending(p => p.Version).ToListAsync(cancellationToken);

    /// <summary>How many books and pictures each version of a prompt made, by version number. Only pictures record
    /// their prompt version, so text prompts show none.</summary>
    public async Task<Dictionary<int, (int Books, int Pictures)>> UsageAsync(string key, CancellationToken cancellationToken = default)
    {
        var rows = await db.Assets.AsNoTracking()
            .Where(a => a.PromptKey == key && a.PromptVersion != null)
            .GroupBy(a => a.PromptVersion!.Value)
            .Select(g => new { Version = g.Key, Books = g.Select(a => a.BookId).Distinct().Count(), Pictures = g.Count() })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(r => r.Version, r => (r.Books, r.Pictures));
    }

    /// <summary>The Settings group names, in the order the steps happen.</summary>
    public static readonly IReadOnlyList<string> Categories = ["Ideas", "Planning", "Drawing", "Covers", "Checks", "Listings", "Service tests"];

    /// <summary>A friendly name and what each prompt is for, for the Settings screen.</summary>
    public static (string Name, string About) Describe(string key)
    {
        var name = key switch
        {
            "ideas.suggest" => "Idea suggestions",
            "income.plan" => "Income planner: which books to make",
            "colouring.page-list" => "Page list",
            "book.printable-words" => "Updating a book: welcome page, certificate and page names",
            "book.visual-bible" => "Look of the book (visual bible)",
            "colouring.line-art" => "Colouring page drawing",
            "colouring.auto-redraw" => "Automatic redraw note",
            "colouring.vision-check" => "Picture check",
            "example.page-plan" => "Colouring with example: page list rules",
            "example.variety-plan" => "Colouring with example: a different scene on every page",
            "example.views" => "Colouring with example: the views, one per line",
            "example.colours" => "Colouring with example: the sets of colours, one per line",
            "example.page-look" => "Colouring with example: one page's own look",
            "grownup.plan" => "Books for adults: planning rules",
            "grownup.style" => "Books for adults: the drawing style",
            "grownup.words" => "Books for adults: words changed in the other prompts",
            "grownup.check" => "Books for adults: added to the picture checks",
            "grownup.steps-plan" => "How to draw for adults: planning rules",
            "grownup.steps-style" => "How to draw for adults: the drawing style",
            "grownup.steps-check" => "How to draw for adults: added to the check",
            "howtodraw.sacred-plan" => "How to draw: poses of gods and sacred figures",
            "howtodraw.sacred" => "How to draw: steps of a god or sacred figure",
            "howtodraw.child-gods" => "How to draw: gods as children, in children's books",
            "howtodraw.sacred-check" => "How to draw: check of a god or sacred figure",
            "example.picture" => "Colouring with example: the coloured picture",
            "example.auto-redraw" => "Colouring with example: automatic redraw note",
            "example.vision-check" => "Colouring with example: picture check",
            "colouring.cover-art" => "Colour cover picture",
            "colouring.cover-check" => "Cover picture check",
            "story.plan" => "Stories: the outline",
            "story.write" => "Picture story: the story",
            "story.chart" => "Picture story: story picture chart",
            "story.picture" => "Picture story: page picture",
            "story.auto-redraw" => "Picture story: automatic redraw note",
            "history.facts" => "History books: looking up the facts",
            "history.people" => "History books: which real people are allowed",
            "history.rules" => "History books: how a story is told",
            "history.pictures" => "History books: pictures of the past",
            "history.fact-check" => "History books: checking a story against its facts",
            "squad.style" => "Sky Kite Squad: the anime drawing style",
            "squad.page-plan" => "Sky Kite Squad: colouring page rules",
            "squad.story-rules" => "Sky Kite Squad: comic story rules",
            "anime.style" => "Old tales in the anime style: the drawing style",
            "library.story-rules" => "Character library: how an old tale is retold",
            "library.draw-plan" => "Character library: pages of a how to draw book",
            "library.colouring-plan" => "Character library: pages of a colouring book",
            "library.allowed" => "Character library: which characters are allowed",
            "library.tale" => "Story library: how an old story is told anew",
            "library.tale-pages" => "Story library: pages of a colouring book",
            "library.stories-pages" => "Story library: pages of a colouring book about one god or hero",
            "library.true-story" => "Story library: care note of a true story",
            "things.draw-plan" => "Thing library: pages of a how to draw book",
            "things.colouring-plan" => "Thing library: pages of a colouring book",
            "things.story-rules" => "Thing library: things in a story",
            "things.people" => "Thing library: which real people are allowed",
            "things.cover" => "Thing library: no flags or real people on the cover",
            "picture.fixes" => "Every book: how to correct each fault",
            "story.vision-check" => "Picture story: picture check",
            "story.cover-art" => "Picture story: cover picture",
            "collection.plan" => "Story collection: plan and concepts",
            "collection.write-story" => "Story collection: one story",
            "collection.story-check" => "Story collection: kind check",
            "story.translate" => "Story books: edition in another language",
            "comic.script" => "Comic story: the script",
            "comic.page-picture" => "Comic story: page picture",
            "comic.panel-picture" => "Comic story: one panel redrawn",
            "comic.auto-redraw" => "Comic story: automatic redraw note",
            "comic.vision-check" => "Comic story: page check",
            "comic.cover-art" => "Comic story: cover picture",
            "character.sheet" => "Character reference picture",
            "character.sheet-check" => "Character picture check",
            "check.text-safety" => "Text safety check",
            "story.review" => "Stories: the review and scores",
            "story.improve" => "Stories: improve words",
            "story.page-check" => "Stories: do new words fit",
            "listing.write" => "Store listing",
            _ => key,
        };
        return (name, LoadDefaults().FirstOrDefault(d => d.Key == key)?.Notes ?? "");
    }

    /// <summary>Saves new wording as the next version and makes it the active one. The prompt's other settings
    /// (category, system part, model settings, expected answer, sample fill-ins) carry over from the active version,
    /// unless <paramref name="settings"/> gives new ones.</summary>
    public async Task<PromptTemplate> SaveNewVersionAsync(string key, string text, string? notes, CancellationToken cancellationToken = default, PromptSettings? settings = null)
    {
        if (settings?.JsonSchema is { Length: > 0 } schema && JsonAnswerChecker.SchemaProblem(schema) is { } problem)
        {
            throw new InvalidOperationException(problem);
        }

        var versions = await db.PromptTemplates.Where(p => p.Key == key).ToListAsync(cancellationToken);
        var current = versions.Where(v => v.Active).OrderByDescending(v => v.Version).FirstOrDefault()
            ?? versions.OrderByDescending(v => v.Version).FirstOrDefault();
        foreach (var old in versions)
        {
            old.Active = false;
        }

        var next = new PromptTemplate
        {
            Key = key,
            Version = versions.Count == 0 ? 1 : versions.Max(v => v.Version) + 1,
            Text = text,
            Notes = notes,
            Active = true,
            Category = current?.Category,
            OutputFormat = current?.OutputFormat,
            SampleValues = current?.SampleValues,
            SystemText = settings is null ? current?.SystemText : Blank(settings.SystemText),
            Temperature = settings is null ? current?.Temperature : settings.Temperature,
            MaxOutputTokens = settings is null ? current?.MaxOutputTokens : settings.MaxOutputTokens,
            JsonSchema = settings is null ? current?.JsonSchema : Blank(settings.JsonSchema),
        };
        db.PromptTemplates.Add(next);
        await db.SaveChangesAsync(cancellationToken);
        return next;
    }

    /// <summary>Checks a JSON answer against the prompt's expected answer. Empty when it fits, or when the prompt
    /// has no expected answer.</summary>
    public static List<string> Validate(PromptTemplate template, string answer) =>
        string.IsNullOrWhiteSpace(template.JsonSchema) ? [] : JsonAnswerChecker.Check(template.JsonSchema, answer);

    /// <summary>Adds any starting prompt whose key isn't in the database yet. A prompt the owner never edited
    /// (its active wording is an older built-in one, listed under "replaces") gets the new built-in wording as
    /// its next version. A prompt still on today's built-in wording but without its structure (category,
    /// expected answer, sample fill-ins) gets them as a new version. Prompts the owner edited are never changed.</summary>
    /// <summary>The note on every version saved from Settings → AI prompts.</summary>
    public const string EditedInSettings = "Edited in Settings";

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var all = await db.PromptTemplates.ToListAsync(cancellationToken);
        foreach (var seed in LoadDefaults())
        {
            var versions = all.Where(p => p.Key == seed.Key).ToList();
            if (versions.Count == 0)
            {
                db.PromptTemplates.Add(seed.ToTemplate(1));
                continue;
            }

            var active = versions.Where(v => v.Active).OrderByDescending(v => v.Version).FirstOrDefault();
            // A version saved in Settings is the owner's own, even when its wording is an old built-in one (they
            // may have changed only its settings, or chosen that wording on purpose).
            var oldBuiltIn = active is not null && active.Notes != EditedInSettings && seed.Replaces?.Contains(active.Text.Trim()) == true;
            var missingStructure = active is not null && active.Text.Trim() == seed.Text.Trim() && seed.HasStructure && !HasStructure(active);
            if (oldBuiltIn || missingStructure)
            {
                active!.Active = false;
                db.PromptTemplates.Add(seed.ToTemplate(versions.Max(v => v.Version) + 1));
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public static IReadOnlyList<SeedPrompt> LoadDefaults()
    {
        using var stream = typeof(PromptLibrary).Assembly.GetManifestResourceStream("BookStudio.Infrastructure.Prompts.default-prompts.json")
            ?? throw new InvalidOperationException("default-prompts.json is missing from the build.");
        return JsonSerializer.Deserialize<List<SeedPrompt>>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? [];
    }

    private static bool HasStructure(PromptTemplate template) =>
        template.Category is not null || template.OutputFormat is not null || template.JsonSchema is not null || template.SampleValues is not null;

    private static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <param name="Replaces">Older built-in wordings this one updates, when the owner never changed them.</param>
    /// <param name="Schema">The expected answer (JSON Schema subset), for JSON prompts.</param>
    /// <param name="Samples">Example fill-ins for "Try it".</param>
    public sealed record SeedPrompt(
        string Key,
        string Text,
        string? Notes,
        IReadOnlyList<string>? Replaces = null,
        string? Category = null,
        string? OutputFormat = null,
        string? System = null,
        JsonObject? Schema = null,
        JsonObject? Samples = null)
    {
        public bool HasStructure => Category is not null || OutputFormat is not null || Schema is not null || Samples is not null;

        public PromptTemplate ToTemplate(int version) => new()
        {
            Key = Key,
            Version = version,
            Text = Text,
            Notes = Notes,
            Active = true,
            Category = Category,
            OutputFormat = OutputFormat,
            SystemText = System,
            JsonSchema = Schema?.ToJsonString(),
            SampleValues = Samples?.ToJsonString(),
        };
    }
}

/// <summary>The settings of a prompt the owner can change with its wording in Settings.</summary>
public sealed record PromptSettings(string? SystemText, decimal? Temperature, int? MaxOutputTokens, string? JsonSchema);
