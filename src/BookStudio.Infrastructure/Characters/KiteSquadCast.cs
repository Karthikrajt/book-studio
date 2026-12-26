using BookStudio.Core.Books;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Prompts;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Characters;

/// <summary>Who is in the anime-style team and how its books are planned and drawn: the owner's characters from
/// Settings → Characters, and the stored <c>squad.*</c> prompts.</summary>
public sealed class KiteSquadCast(BookStudioDbContext db, PromptLibrary prompts)
{
    /// <summary>The team with the owner's names and looks: the newest locked version of each character in the team's
    /// series, or its draft; the starting team before any was added. The pet always comes last.</summary>
    public async Task<List<BibleCharacter>> MembersAsync(CancellationToken cancellationToken = default)
    {
        var all = await db.Characters.AsNoTracking()
            .Where(c => c.SeriesId != null && db.Series.Any(s => s.Id == c.SeriesId && s.Name == KiteSquad.SeriesName))
            .ToListAsync(cancellationToken);
        var team = all.GroupBy(c => c.LineageId)
            .Where(g => g.MaxBy(c => c.Version)!.State != CharacterState.Archived)
            .Select(g => g.Where(c => c.State == CharacterState.Locked).MaxBy(c => c.Version) ?? g.MaxBy(c => c.Version)!)
            .OrderBy(c => Rank(c.Name)).ThenBy(c => c.CreatedAt)
            .Select(c => new BibleCharacter { Name = c.Name, Look = c.Description })
            .ToList();
        if (team.Count == 0)
        {
            team = [.. KiteSquad.Starters.Select(s => new BibleCharacter { Name = s.Name, Look = s.Description })];
        }

        if (team.All(c => !c.Name.Equals(KiteSquad.Pet.Name, StringComparison.OrdinalIgnoreCase)))
        {
            team.Add(new BibleCharacter { Name = KiteSquad.Pet.Name, Look = KiteSquad.Pet.Description });
        }

        return team;
    }

    private static int Rank(string name) => Array.FindIndex(KiteSquad.Starters, s => s.Name == name) is var i && i < 0 ? int.MaxValue : i;

    /// <summary>The team's drawing style, for the look of the book and the reference pictures.</summary>
    public async Task<string> StyleAsync(CancellationToken cancellationToken = default) =>
        (await prompts.GetAsync("squad.style", cancellationToken)).Text.Trim();

    /// <summary>What the page planner of a colouring book is told about the team.</summary>
    public async Task<string> PagePlanAsync(CancellationToken cancellationToken = default) =>
        (await prompts.GetAsync("squad.page-plan", cancellationToken)).Text.Trim();

    /// <summary>What the planner and the writer of a comic are told about the team.</summary>
    public async Task<string> StoryRulesAsync(IReadOnlyList<BibleCharacter> team, CancellationToken cancellationToken = default) =>
        (await prompts.GetAsync("squad.story-rules", cancellationToken)).Render(new Dictionary<string, string> { ["team"] = Describe(team) }).Trim();

    public static string Describe(IEnumerable<BibleCharacter> team) => string.Join(" ", team.Select(c => c.Describe().TrimEnd('.') + "."));
}
