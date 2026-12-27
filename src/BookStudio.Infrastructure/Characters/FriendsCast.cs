using BookStudio.Core.Books;
using BookStudio.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Characters;

/// <summary>Who Dishu and Ruva's friends are now: the owner's characters from Settings → Characters.</summary>
public sealed class FriendsCast(BookStudioDbContext db)
{
    /// <summary>Their names and looks for a new book: the newest locked version of each, or its draft. Null when the owner has none.</summary>
    public async Task<string?> LookAsync(CancellationToken cancellationToken = default)
    {
        var all = await db.Characters.AsNoTracking()
            .Where(c => c.SeriesId != null && db.Series.Any(s => s.Id == c.SeriesId && s.Name == Friends.SeriesName))
            .ToListAsync(cancellationToken);
        return Friends.Describe(all.GroupBy(c => c.LineageId)
            .Where(g => g.MaxBy(c => c.Version)!.State != CharacterState.Archived)
            .OrderBy(g => g.Min(c => c.CreatedAt)).ThenBy(g => g.Key)
            .Select(g => g.Where(c => c.State == CharacterState.Locked).MaxBy(c => c.Version) ?? g.MaxBy(c => c.Version)!)
            .Take(CharacterReferences.MaxSquadPictures - CharacterStudio.BrandStarters.Length)
            .Select(c => (c.Name, c.Description)));
    }
}
