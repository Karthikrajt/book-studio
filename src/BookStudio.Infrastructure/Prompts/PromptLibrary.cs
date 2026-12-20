using System.Text.Json;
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

    /// <summary>The active prompts, in the order the steps happen.</summary>
    public async Task<List<PromptTemplate>> ListActiveAsync(CancellationToken cancellationToken = default)
    {
        var active = await db.PromptTemplates.AsNoTracking().Where(p => p.Active).ToListAsync(cancellationToken);
        return active.OrderBy(p => Order.IndexOf(p.Key) is var i && i < 0 ? int.MaxValue : i).ThenBy(p => p.Key).ToList();
    }

    private static readonly List<string> Order =
        ["ideas.suggest", "colouring.page-list", "colouring.line-art", "colouring.auto-redraw", "colouring.vision-check", "colouring.cover-art", "colouring.cover-check", "check.text-safety", "listing.write", "ai.test-text", "ai.test-picture"];

    /// <summary>Every version of one prompt, newest first.</summary>
    public async Task<List<PromptTemplate>> HistoryAsync(string key, CancellationToken cancellationToken = default) =>
        await db.PromptTemplates.AsNoTracking().Where(p => p.Key == key).OrderByDescending(p => p.Version).ToListAsync(cancellationToken);

    /// <summary>A friendly name and what each prompt is for, for the Settings screen.</summary>
    public static (string Name, string About) Describe(string key)
    {
        var name = key switch
        {
            "ideas.suggest" => "Idea suggestions",
            "colouring.page-list" => "Page list",
            "colouring.line-art" => "Colouring page drawing",
            "colouring.auto-redraw" => "Automatic redraw note",
            "colouring.vision-check" => "Picture check",
            "colouring.cover-art" => "Colour cover picture",
            "colouring.cover-check" => "Cover picture check",
            "check.text-safety" => "Text safety check",
            "listing.write" => "Store listing",
            _ => key,
        };
        return (name, LoadDefaults().FirstOrDefault(d => d.Key == key)?.Notes ?? "");
    }

    /// <summary>Saves new wording as the next version and makes it the active one.</summary>
    public async Task<PromptTemplate> SaveNewVersionAsync(string key, string text, string? notes, CancellationToken cancellationToken = default)
    {
        var versions = await db.PromptTemplates.Where(p => p.Key == key).ToListAsync(cancellationToken);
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
        };
        db.PromptTemplates.Add(next);
        await db.SaveChangesAsync(cancellationToken);
        return next;
    }

    /// <summary>Adds any starting prompt whose key isn't in the database yet. A prompt the owner never edited
    /// (its active wording is an older built-in one, listed under "replaces") gets the new built-in wording as
    /// its next version. Prompts the owner edited are never changed.</summary>
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var all = await db.PromptTemplates.ToListAsync(cancellationToken);
        foreach (var seed in LoadDefaults())
        {
            var versions = all.Where(p => p.Key == seed.Key).ToList();
            if (versions.Count == 0)
            {
                db.PromptTemplates.Add(new PromptTemplate { Key = seed.Key, Version = 1, Text = seed.Text, Notes = seed.Notes, Active = true });
                continue;
            }

            var active = versions.Where(v => v.Active).OrderByDescending(v => v.Version).FirstOrDefault();
            if (active is not null && seed.Replaces?.Contains(active.Text.Trim()) == true)
            {
                active.Active = false;
                db.PromptTemplates.Add(new PromptTemplate
                {
                    Key = seed.Key,
                    Version = versions.Max(v => v.Version) + 1,
                    Text = seed.Text,
                    Notes = seed.Notes,
                    Active = true,
                });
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

    /// <param name="Replaces">Older built-in wordings this one updates, when the owner never changed them.</param>
    public sealed record SeedPrompt(string Key, string Text, string? Notes, IReadOnlyList<string>? Replaces = null);
}
