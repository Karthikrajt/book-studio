using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Money;
using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Characters;

/// <summary>What the owner can do with characters in Settings → Characters: add one, change a draft, start a new
/// version of a locked one, and archive. Every version is its own row; a locked version is never changed.</summary>
public sealed class CharacterStudio(
    BookStudioDbContext db,
    AiGateway ai,
    PromptLibrary prompts,
    IFileStore files,
    AppSettings settings,
    KiteSquadCast squad,
    TimeProvider clock)
{
    /// <summary>The reference views, in the order they are shown, with what each picture shows.</summary>
    public static readonly IReadOnlyList<(string Key, string Label, string Shows)> Views =
    [
        ("front", "Front", "a head-and-shoulders portrait facing the viewer, smiling"),
        ("side", "Side", "the whole character in an exact side profile, standing: face, body and feet all turned to the left edge of the picture, the nose pointing left, only one eye visible; not a three-quarter view"),
        ("full-body", "Full body", "the whole character standing, facing the viewer, arms relaxed, feet visible"),
        ("expressions", "Expressions", "four head shots of the same character in a 2 by 2 grid: happy, surprised, thinking and sleepy"),
    ];

    public const int PictureSize = 1024;

    /// <summary>Adds Super Dishu and Captain Ruva as drafts in the superhero series, once (Settings → Characters).
    /// Nothing is drawn: the owner makes their reference pictures and locks them like any other character.
    /// Returns how many were added.</summary>
    public Task<int> AddSuperheroesAsync(CancellationToken cancellationToken = default) =>
        AddStartersAsync(Superheroes.Starters, Superheroes.SeriesName, cancellationToken);

    /// <summary>Adds Grandpa and Grandma, the storytellers of history books, as drafts, once, with the owner's own pictures of
    /// them. A draft that was there before without any picture gets them too; one with pictures, or locked, stays as it is.</summary>
    public async Task<int> AddGrandparentsAsync(CancellationToken cancellationToken = default)
    {
        var added = await AddStartersAsync(HistoryRules.Starters, HistoryRules.SeriesName, cancellationToken);
        foreach (var name in HistoryRules.Grandparents)
        {
            var character = (await ListAsync(cancellationToken)).FirstOrDefault(c => c.Name == name);
            if (character is { CanChange: true } && (await PicturesAsync(character.Id, cancellationToken)).Count == 0)
            {
                await UseShippedAsync(character.Id, name.ToLowerInvariant(), cancellationToken);
            }
        }

        return added;
    }

    /// <summary>Adds the five children of the anime-style team as drafts, once.</summary>
    public Task<int> AddKiteSquadAsync(CancellationToken cancellationToken = default) =>
        AddStartersAsync(KiteSquad.Starters, KiteSquad.SeriesName, cancellationToken);

    /// <summary>Adds Dishu and Ruva's friends as drafts, once, with the owner's own pictures of them.</summary>
    public async Task<int> AddFriendsAsync(CancellationToken cancellationToken = default)
    {
        var added = 0;
        foreach (var (name, description, picture) in Friends.Starters)
        {
            if (await AddStartersAsync([(name, description)], Friends.SeriesName, cancellationToken) == 0)
            {
                continue;
            }

            var character = await db.Characters.Where(c => c.Name == name && c.State == CharacterState.Draft).OrderByDescending(c => c.CreatedAt).FirstAsync(cancellationToken);
            await UseShippedAsync(character.Id, picture, cancellationToken);
            added++;
        }

        return added;
    }

    /// <summary>Set once the friends were put in Settings → Characters, so archived ones never come back by themselves.</summary>
    public const string FriendsAddedKey = "Characters:FriendsAdded";

    /// <summary>The same for Grandpa and Grandma.</summary>
    public const string GrandparentsAddedKey = "Characters:GrandparentsAdded";

    /// <summary>Adds the friends when the app starts, once ever.</summary>
    public Task SeedFriendsAsync(CancellationToken cancellationToken = default) => OnceAsync(FriendsAddedKey, AddFriendsAsync, cancellationToken);

    /// <summary>Adds Grandpa and Grandma when the app starts, once ever.</summary>
    public Task SeedGrandparentsAsync(CancellationToken cancellationToken = default) => OnceAsync(GrandparentsAddedKey, AddGrandparentsAsync, cancellationToken);

    private async Task OnceAsync(string key, Func<CancellationToken, Task<int>> add, CancellationToken cancellationToken)
    {
        if (await settings.GetAsync(key, "", cancellationToken) == "yes")
        {
            return;
        }

        await add(cancellationToken);
        await settings.SetAsync(key, "yes", cancellationToken);
        await settings.SaveAsync(cancellationToken);
    }

    /// <summary>The views drawings are made from. A character with the owner's own pictures needs only these.</summary>
    public static readonly IReadOnlyList<string> OwnViews = ["full-body", "front"];

    public const int MaxUploadBytes = 15 * 1024 * 1024;

    /// <summary>The smallest longest side of an own picture, in pixels. Smaller ones lose the face.</summary>
    public const int MinUploadPixels = 400;

    /// <summary>The views a character needs before it can be locked. The side view and the expressions are only for the
    /// owner's own check of an AI-drawn character, so the owner's own whole picture does without them.</summary>
    public static IReadOnlyList<(string Key, string Label, string Shows)> Needed(IReadOnlyDictionary<string, Asset> made) =>
        made.TryGetValue("full-body", out var whole) && whole.Origin == AssetOrigins.Upload ? [.. Views.Where(v => OwnViews.Contains(v.Key))] : Views;

    /// <summary>Uses the owner's own picture for one view of a draft. It costs nothing and no AI looks at it: the owner checks
    /// it by eye and approves it by locking the character, and every page drawn from it is still checked.</summary>
    public async Task UseOwnPictureAsync(Guid characterId, string view, byte[] image, CancellationToken cancellationToken = default)
    {
        var character = await FindDraftAsync(characterId, cancellationToken);
        if (Views.All(v => v.Key != view))
        {
            throw new InvalidOperationException("Unknown view.");
        }

        if (image.Length == 0 || image.Length > MaxUploadBytes)
        {
            throw new InvalidOperationException("Use a PNG or JPEG of up to 15 MB.");
        }

        byte[] square;
        try
        {
            using var stream = new MemoryStream(image);
            if (StbImageSharp.ImageInfo.FromStream(stream) is not { } size)
            {
                throw new ArgumentException("Not a picture.");
            }

            if (Math.Max(size.Width, size.Height) < MinUploadPixels)
            {
                throw new InvalidOperationException($"The picture is too small ({size.Width} × {size.Height} px). Use one at least {MinUploadPixels} px across; 1000 px is better.");
            }

            square = Imaging.SquarePicture.From(image, PictureSize);
        }
        catch (Exception ex) when (ex is not OperationCanceledException && (ex is not InvalidOperationException || !ex.Message.StartsWith("The picture is too small", StringComparison.Ordinal)))
        {
            throw new InvalidOperationException("That file could not be read as a picture. Use a PNG or JPEG.");
        }

        var path = PicturePath(character, view);
        await files.SaveAsync(path, square, cancellationToken);
        db.Assets.Add(new Asset
        {
            Kind = AssetKind.CharacterReference,
            CharacterId = character.Id,
            View = view,
            FilePath = path,
            Prompt = "Picture given by the owner",
            Model = "owner upload",
            Origin = AssetOrigins.Upload,
            Width = PictureSize,
            Height = PictureSize,
            CheckPassed = true,
            CheckNotes = "Your own picture",
            CreatedAt = clock.GetUtcNow(),
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task UseShippedAsync(Guid characterId, string picture, CancellationToken cancellationToken)
    {
        foreach (var view in OwnViews)
        {
            await UseOwnPictureAsync(characterId, view, Shipped($"{picture}-{view}"), cancellationToken);
        }
    }

    private static byte[] Shipped(string name)
    {
        using var stream = typeof(CharacterStudio).Assembly.GetManifestResourceStream($"BookStudio.Infrastructure.character-{name}.jpg")
            ?? throw new InvalidOperationException($"The picture {name} is missing from the app.");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    private static string PicturePath(Character character, string view) =>
        $"characters/{character.LineageId:N}/v{character.Version}/{view}-{Guid.CreateVersion7():N}.png";

    private async Task<int> AddStartersAsync((string Name, string Description)[] starters, string series, CancellationToken cancellationToken)
    {
        var added = 0;
        foreach (var (name, description) in starters)
        {
            if (!await db.Characters.AnyAsync(c => c.Name == name && c.State != CharacterState.Archived, cancellationToken))
            {
                await AddAsync(name, description, isBrand: false, series, cancellationToken);
                added++;
            }
        }

        return added;
    }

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

    /// <summary>The newest picture of each view of one character version, by view key. Older pictures stay on file.</summary>
    public async Task<Dictionary<string, Asset>> PicturesAsync(Guid characterId, CancellationToken cancellationToken = default)
    {
        var assets = await db.Assets.AsNoTracking()
            .Where(a => a.CharacterId == characterId && a.Kind == AssetKind.CharacterReference && a.View != null)
            .ToListAsync(cancellationToken);
        return assets.GroupBy(a => a.View!)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id).First());
    }

    /// <summary>The most the missing pictures (and their checks) can cost, shown before the owner confirms.</summary>
    public async Task<decimal> EstimateInrAsync(Guid characterId, CancellationToken cancellationToken = default)
    {
        var character = await FindAsync(characterId, cancellationToken);
        var made = await PicturesAsync(characterId, cancellationToken);
        var missing = Needed(made).Count(v => !made.ContainsKey(v.Key));
        return missing * OnePictureInr(character);
    }

    /// <summary>Draws every view this draft doesn't have yet, each through the spending guard (cost rows with no book),
    /// and checks each one. Stops at the first refused or failed call; pictures already made are kept.</summary>
    public async Task MakePicturesAsync(Guid characterId, CancellationToken cancellationToken = default)
    {
        var character = await FindDraftAsync(characterId, cancellationToken);
        var made = await PicturesAsync(characterId, cancellationToken);
        foreach (var view in Needed(made).Where(v => !made.ContainsKey(v.Key)))
        {
            await DrawAsync(character, view.Key, note: null, redoCount: 0, cancellationToken);
        }
    }

    /// <summary>Draws one view again with the owner's note, up to the redo limit in Settings (at most 3).</summary>
    public async Task RedrawAsync(Guid characterId, string view, string? note, CancellationToken cancellationToken = default)
    {
        var character = await FindDraftAsync(characterId, cancellationToken);
        if (Views.All(v => v.Key != view))
        {
            throw new InvalidOperationException("Unknown view.");
        }

        var made = await PicturesAsync(characterId, cancellationToken);
        var count = made.TryGetValue(view, out var current) ? current.RedoCount + 1 : 0;
        var limit = Math.Clamp((await settings.GetSpendLimitsAsync(cancellationToken)).MaxRedosPerPage, 0, Page.MaxRedos);
        if (current is not null && count > limit)
        {
            throw new InvalidOperationException($"This view has been redrawn {limit} times, the most allowed. Keep it, or change the words and start a new character.");
        }

        // What the check found wrong goes with the redraw, so the same mistake isn't paid for twice.
        var wrong = current is { CheckPassed: false } && !string.IsNullOrWhiteSpace(current.CheckNotes) ? $"The last try was wrong: {current.CheckNotes.Trim()}" : "";
        await DrawAsync(character, view, string.Join(". ", new[] { note?.Trim().TrimEnd('.') ?? "", wrong }.Where(t => t.Length > 0)), count, cancellationToken);
    }

    /// <summary>True when a character picture's failed check found, or may have found, something unsafe for children
    /// (hard rule 5): such a picture can't be accepted.</summary>
    public static bool MayBeUnsafe(Asset picture) => picture.CheckPassed == false && PictureIssues.MayBeUnsafe(picture.CheckIssues);

    /// <summary>The start of the notes on a picture whose failed check the owner accepted.</summary>
    public const string AcceptedStart = "Accepted by ";

    /// <summary>The owner looked at a picture that failed its check and keeps it. Who accepted it, and what the check
    /// said, stay on the picture. A picture that was never checked can't be accepted.</summary>
    public async Task AcceptPictureAsync(Guid characterId, string view, string by, CancellationToken cancellationToken = default)
    {
        await FindDraftAsync(characterId, cancellationToken);
        var shown = (await PicturesAsync(characterId, cancellationToken)).GetValueOrDefault(view);
        if (shown is not { CheckPassed: false })
        {
            throw new InvalidOperationException("Only a picture that failed its check can be accepted.");
        }

        if (MayBeUnsafe(shown))
        {
            throw new InvalidOperationException("This picture may not be safe for children, so it can't be accepted. Redraw it, or use your own picture.");
        }

        var asset = await db.Assets.FirstAsync(a => a.Id == shown.Id, cancellationToken);
        asset.CheckPassed = true;
        asset.CheckNotes = $"{AcceptedStart}{by}. The check said: {asset.CheckNotes}";
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Locks a draft once every view it needs exists and passed its check. A locked version never changes.</summary>
    public async Task ApproveAsync(Guid characterId, string by, CancellationToken cancellationToken = default)
    {
        var character = await FindDraftAsync(characterId, cancellationToken);
        var made = await PicturesAsync(characterId, cancellationToken);
        var missing = Needed(made).Where(v => !made.ContainsKey(v.Key)).Select(v => v.Label).ToList();
        if (missing.Count > 0)
        {
            throw new InvalidOperationException($"Make every picture first. Missing: {string.Join(", ", missing)}.");
        }

        var failed = Needed(made).Where(v => made[v.Key].CheckPassed != true).Select(v => v.Label).ToList();
        if (failed.Count > 0)
        {
            throw new InvalidOperationException($"Redraw or accept the pictures that didn't pass their check first: {string.Join(", ", failed)}.");
        }

        character.State = CharacterState.Locked;
        character.ApprovedAt = clock.GetUtcNow();
        character.ApprovedBy = by;
        character.ReferenceAssetId = made["front"].Id;
        await db.SaveChangesAsync(cancellationToken);
    }

    private decimal OnePictureInr(Character character)
    {
        var picture = ai.EstimateInr(new ImageRequest("character.sheet", new string('x', 900), PictureSize, PictureSize));
        var check = ai.EstimateInr(new VisionRequest("character.sheet-check", new string('x', 600), []));
        return picture + check;
    }

    private async Task DrawAsync(Character character, string view, string? note, int redoCount, CancellationToken cancellationToken)
    {
        var shows = Views.Single(v => v.Key == view).Shows;
        var inSquad = character.SeriesId is { } seriesId && await db.Series.AnyAsync(s => s.Id == seriesId && s.Name == KiteSquad.SeriesName, cancellationToken);
        var style = inSquad ? $"Use this drawing style instead of the one above: {await squad.StyleAsync(cancellationToken)} " : "";
        var values = new Dictionary<string, string>
        {
            ["Name"] = character.Name,
            ["Description"] = character.Description.EndsWith('.') ? character.Description : character.Description + ".",
            ["View"] = shows,
            ["Note"] = $"{style}{(string.IsNullOrWhiteSpace(note) ? "" : $"Change from the last try: {note.Trim()}")}".Trim(),
        };
        var template = await prompts.GetAsync("character.sheet", cancellationToken);
        var request = new ImageRequest(template.Key, template.Render(values).Trim(), PictureSize, PictureSize, ImageQuality.Medium);
        try
        {
            var result = await ai.ImageAsync(null, $"character {character.Name} v{character.Version}: {view}", request, cancellationToken);
            var path = PicturePath(character, view);
            await files.SaveAsync(path, result.Png, cancellationToken);
            var asset = new Asset
            {
                Kind = AssetKind.CharacterReference,
                CharacterId = character.Id,
                View = view,
                RedoCount = redoCount,
                FilePath = path,
                Prompt = request.Prompt,
                PromptKey = template.Key,
                PromptVersion = template.Version,
                Model = result.Model,
                Seed = result.Seed,
                Width = PictureSize,
                Height = PictureSize,
                GenerationJson = PictureRecord.From(request, result, note).ToJson(),
                CreatedAt = clock.GetUtcNow(),
            };
            // Kept before the check, so a paid picture is never lost if the check call fails.
            db.Assets.Add(asset);
            await db.SaveChangesAsync(cancellationToken);

            var checkTemplate = await prompts.GetAsync("character.sheet-check", cancellationToken);
            var check = await ai.VisionAsync(null, $"character {character.Name} v{character.Version}: {view} check",
                new VisionRequest(checkTemplate.Key, checkTemplate.Render(values).Trim() + (inSquad ? $" It must also pass this: {KiteSquad.CheckRule}." : ""), result.Png, Issues: PictureIssues.ForCharacterSheet), cancellationToken);
            asset.CheckPassed = check.Passed;
            asset.CheckNotes = check.Notes.Length > 500 ? check.Notes[..500] : check.Notes;
            asset.CheckIssues = check is { Passed: false, Issues.Count: > 0 } ? string.Join(",", check.Issues) : null;
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (SpendLimitException ex)
        {
            throw new InvalidOperationException(ex.Message);
        }
        catch (AiServiceException ex)
        {
            throw new InvalidOperationException("The picture couldn't be made: " + ex.Message, ex);
        }
    }

    private async Task<Character> FindDraftAsync(Guid characterId, CancellationToken cancellationToken)
    {
        var character = await FindAsync(characterId, cancellationToken);
        return character.CanChange
            ? character
            : throw new InvalidOperationException($"{character.Name} v{character.Version} is locked. Start a new version to change its pictures.");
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
