using BookStudio.Core.Books;
using BookStudio.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Characters;

/// <summary>What the owner can do with characters in Settings → Characters: add one, change a draft, start a new
/// version of a locked one, and archive. Every version is its own row; a locked version is never changed.</summary>
public sealed class CharacterStudio(BookStudioDbContext db, TimeProvider clock)
{
    /// <summary>The brand's first characters, added once as drafts. Their words come from the starting brand heroes
    /// text; the owner makes their pictures and locks them.</summary>
    public static readonly (string Name, string Description)[] BrandStarters =
    [
        ("Dishu", "An Indian boy of about 6, the older brother: short wavy dark-brown hair, big brown eyes, a red polo shirt with a small grey elephant on it. Cheerful, kind and curious."),
        ("Ruva", "An Indian boy of about 4, Dishu's little brother: curly brown hair, big brown eyes, a yellow t-shirt with a small blue car on it. Cheerful, kind and curious."),
    ];

    /// <summary>The newest version of every character that isn't archived, brand characters first, then by series and name.</summary>
    public async Task<List<Character>> ListAsync(CancellationToken cancellationToken = default)
    {
        var all = await db.Characters.AsNoTracking().Include(c => c.ReferenceAsset).ToListAsync(cancellationToken);
        return all.GroupBy(c => c.LineageId)
            .Select(g => g.OrderByDescending(c => c.Version).First())
            .Where(c => c.State != CharacterState.Archived)
            .OrderByDescending(c => c.IsBrand).ThenBy(c => c.SeriesId).ThenBy(c => c.Name)
            .ToList();
    }

    /// <summary>Every version of one character, newest first.</summary>
    public async Task<List<Character>> VersionsAsync(Guid lineageId, CancellationToken cancellationToken = default) =>
        await db.Characters.AsNoTracking().Where(c => c.LineageId == lineageId).OrderByDescending(c => c.Version).ToListAsync(cancellationToken);

    /// <summary>Adds a draft character: a brand character, or one for the named series (made if it doesn't exist).</summary>
    public async Task<Character> AddAsync(string name, string description, bool isBrand, string? seriesName, CancellationToken cancellationToken = default)
    {
        var (cleanName, cleanDescription) = Check(name, description);
        Guid? seriesId = null;
        if (!isBrand)
        {
            if (string.IsNullOrWhiteSpace(seriesName))
            {
                throw new InvalidOperationException("Choose a series, or make it a brand character.");
            }

            var title = seriesName.Trim();
            var series = await db.Series.FirstOrDefaultAsync(s => s.Name == title, cancellationToken)
                ?? db.Series.Add(new Series { Name = title }).Entity;
            seriesId = series.Id;
        }

        var character = new Character
        {
            Name = cleanName,
            Description = cleanDescription,
            IsBrand = isBrand,
            SeriesId = seriesId,
            CreatedAt = clock.GetUtcNow(),
        };
        character.LineageId = character.Id;
        db.Characters.Add(character);
        await db.SaveChangesAsync(cancellationToken);
        return character;
    }

    /// <summary>Changes a draft's name and words. A locked or archived version can't change.</summary>
    public async Task UpdateDraftAsync(Guid characterId, string name, string description, CancellationToken cancellationToken = default)
    {
        var character = await FindAsync(characterId, cancellationToken);
        if (!character.CanChange)
        {
            throw new InvalidOperationException($"{character.Name} v{character.Version} is locked. Start a new version to change it.");
        }

        (character.Name, character.Description) = Check(name, description);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Starts the next version of a locked character as a draft. The locked version and its pictures stay,
    /// and books drawn with it keep it.</summary>
    public async Task<Character> NewVersionAsync(Guid characterId, CancellationToken cancellationToken = default)
    {
        var character = await FindAsync(characterId, cancellationToken);
        var newest = await db.Characters.Where(c => c.LineageId == character.LineageId).MaxAsync(c => c.Version, cancellationToken);
        if (character.Version != newest)
        {
            throw new InvalidOperationException("Only the newest version can have a next version.");
        }

        if (character.State != CharacterState.Locked)
        {
            throw new InvalidOperationException("This version is still a draft: change it directly.");
        }

        var next = character.NextVersion();
        next.CreatedAt = clock.GetUtcNow();
        db.Characters.Add(next);
        await db.SaveChangesAsync(cancellationToken);
        return next;
    }

    /// <summary>Hides a character (every version). Nothing is deleted, because old books use its pictures.</summary>
    public async Task ArchiveAsync(Guid characterId, CancellationToken cancellationToken = default)
    {
        var character = await FindAsync(characterId, cancellationToken);
        foreach (var version in await db.Characters.Where(c => c.LineageId == character.LineageId).ToListAsync(cancellationToken))
        {
            version.State = CharacterState.Archived;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Adds Dishu and Ruva as draft brand characters, once: only when no character has ever been added.</summary>
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await db.Characters.AnyAsync(cancellationToken))
        {
            return;
        }

        foreach (var (name, description) in BrandStarters)
        {
            var character = new Character { Name = name, Description = description, IsBrand = true, CreatedAt = clock.GetUtcNow() };
            character.LineageId = character.Id;
            db.Characters.Add(character);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<Character> FindAsync(Guid characterId, CancellationToken cancellationToken) =>
        await db.Characters.FirstOrDefaultAsync(c => c.Id == characterId, cancellationToken)
        ?? throw new InvalidOperationException("Character not found.");

    private static (string Name, string Description) Check(string name, string description)
    {
        var cleanName = (name ?? "").Trim();
        var cleanDescription = (description ?? "").Trim();
        if (cleanName.Length == 0 || cleanName.Length > Character.MaxNameLength)
        {
            throw new InvalidOperationException($"Give the character a name of up to {Character.MaxNameLength} letters.");
        }

        if (cleanDescription.Length < 10 || cleanDescription.Length > Character.MaxDescriptionLength)
        {
            throw new InvalidOperationException($"Describe how the character looks in 10 to {Character.MaxDescriptionLength} letters.");
        }

        return (cleanName, cleanDescription);
    }
}
