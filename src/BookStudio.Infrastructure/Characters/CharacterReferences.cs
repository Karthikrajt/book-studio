using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Characters;

/// <summary>The reference pictures sent with one drawing, the character versions they belong to (comma-separated
/// ids, recorded on the drawing) and the "who is who" line added to the prompt.</summary>
public sealed record BookReferences(string? CharacterIds, IReadOnlyList<byte[]> Pictures, string WhoIsWho)
{
    /// <summary>What each picture shows, for the record kept on the drawing.</summary>
    public IReadOnlyList<string> Shown { get; init; } = [];

    /// <summary>In a superhero book, the characters whose pictures show other clothes than the book's.</summary>
    public IReadOnlyList<string> EverydayOnly { get; init; } = [];

    public static readonly BookReferences None = new(null, [], "");

    /// <summary>For <see cref="Core.Ai.ImageRequest.References"/>: null when there are none, so the request is as before.</summary>
    public IReadOnlyList<byte[]>? ForRequest => Pictures.Count == 0 ? null : Pictures;
}

/// <summary>
/// Picks the locked characters a book is drawn with and loads their reference pictures.
/// A brand book (Settings → Books has brand heroes) uses the locked brand characters; a series book also uses its
/// series' locked characters. The newest locked version of each is chosen on the book's first drawing and then kept,
/// so a new character version never changes a book that is already being drawn. A book drawn before any character
/// was locked keeps its look and gets no references.
/// </summary>
public sealed class CharacterReferences(BookStudioDbContext db, IFileStore files, BookDefaultsStore defaults, KiteSquadCast squad)
{
    /// <summary>At most this many pictures go with one drawing, whatever the count per character.</summary>
    public const int MaxPictures = 4;

    /// <summary>The same for a book with the anime-style team, or with Dishu and Ruva's friends, so that every child of it can be sent.</summary>
    public const int MaxSquadPictures = 6;

    /// <summary>A colouring page shows one or two of the team, so its drawings carry two pictures.</summary>
    private const int SquadPagePictures = 2;

    /// <summary>The most character pictures one drawing of this book carries.</summary>
    public static int MaxFor(Book book) => book.KiteSquad || book.FriendsLook is not null ? MaxSquadPictures : MaxPictures;

    private static int MostFor(Book book, bool forCover, int wanted) =>
        Math.Min(book.KiteSquad && !forCover && !BookTypes.IsStory(book.Type) ? SquadPagePictures : MaxFor(book), wanted);

    /// <summary>The references for one page drawing (<paramref name="forCover"/> false) or one cover picture.
    /// Pages get the Settings count per character (0, 1 or 2); the cover always gets at least one.</summary>
    /// <param name="scene">The page's picture description. With it, only the characters on the page are sent, and one
    /// alone gets more of its own views. The number of pictures never goes above what the whole cast would take.</param>
    /// <param name="planned">Who the story plan puts on the page.</param>
    public async Task<BookReferences> ForBookAsync(Book book, bool forCover, CancellationToken cancellationToken = default, string? scene = null, IEnumerable<string>? planned = null)
    {
        var settings = await defaults.GetAsync(cancellationToken);
        var characters = await CharactersForAsync(book, settings, cancellationToken);
        if (characters.Count == 0)
        {
            return BookReferences.None;
        }

        var ids = string.Join(",", characters.Select(c => c.Id));
        var perCharacter = Math.Clamp(settings.CharacterPicturesPerPage, 0, BookDefaults.MaxCharacterPicturesPerPage);
        if (forCover)
        {
            perCharacter = Math.Max(1, perCharacter);
        }

        // The recorded ids stay the whole cast: they fix the versions the book is drawn with.
        var most = MostFor(book, forCover, characters.Count * perCharacter);
        if (scene is not null && OnPage(book, characters, scene, planned) is { } onPage)
        {
            characters = characters.Where(c => onPage.Contains(c.Name)).ToList();
            if (characters.Count == 0)
            {
                return new BookReferences(ids, [], "");
            }

            perCharacter = most / characters.Count;
        }

        if ((book.KiteSquad || book.FriendsLook is not null) && most > 0)
        {
            // Everyone in the picture is sent at least once, before anyone gets a second view.
            most = Math.Max(most, Math.Min(characters.Count, MaxSquadPictures));
            perCharacter = Math.Max(1, Math.Min(perCharacter, most / characters.Count));
        }

        var views = ViewsFor(perCharacter);
        if (views.Count == 0)
        {
            return new BookReferences(ids, [], "");
        }

        var characterIds = characters.Select(c => c.Id).ToList();
        var assets = await db.Assets.AsNoTracking()
            .Where(a => a.CharacterId != null && characterIds.Contains(a.CharacterId.Value) && a.Kind == AssetKind.CharacterReference && a.View != null)
            .ToListAsync(cancellationToken);

        var pictures = new List<byte[]>();
        var names = new List<string>();
        var shown = new List<string>();
        foreach (var character in characters)
        {
            foreach (var view in views)
            {
                var asset = assets.Where(a => a.CharacterId == character.Id && a.View == view)
                    .OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id).FirstOrDefault();
                if (asset is null || pictures.Count >= most)
                {
                    continue;
                }

                pictures.Add(await files.ReadAsync(asset.FilePath, cancellationToken));
                var label = CharacterStudio.Views.Single(v => v.Key == view).Label.ToLowerInvariant();
                shown.Add($"{character.Name} ({label})");
                names.Add($"picture {pictures.Count} is {character.Name} ({label})");
            }
        }

        return pictures.Count == 0 ? new BookReferences(ids, [], "") : new BookReferences(ids, pictures, WhoIsWho(names, inColour: forCover || BookTypes.IsStory(book.Type) || book.Type == BookType.ColourByExample) + EverydayClothes(book, characters) + OnlyWhoTheyAre(book)) { Shown = shown, EverydayOnly = book.Superheroes ? [.. characters.Where(c => c.IsBrand).Select(c => c.Name)] : [] };
    }

    /// <summary>Who is in the picture. A colouring page of the team names everyone on it, so "the children" there means
    /// the ones it names; elsewhere such words mean the whole cast.</summary>
    private static IReadOnlyList<string>? OnPage(Book book, List<Character> characters, string scene, IEnumerable<string>? planned) =>
        book.KiteSquad && !BookTypes.IsStory(book.Type)
            ? [.. characters.Select(c => c.Name).Where(n => PageCast.Mentions(scene, n))]
            : PageCast.On(characters.Select(c => c.Name), scene, planned);

    /// <summary>How many reference pictures a drawing of this book would carry, for the Gate 1 cost estimate.
    /// Counts the characters that would be chosen now; a little high when a picture is missing.</summary>
    public async Task<(int PerPage, int Cover)> CountAsync(Book book, CancellationToken cancellationToken = default)
    {
        var settings = await defaults.GetAsync(cancellationToken);
        var characters = (await CharactersForAsync(book, settings, cancellationToken)).Count;
        var perCharacter = Math.Clamp(settings.CharacterPicturesPerPage, 0, BookDefaults.MaxCharacterPicturesPerPage);
        return (MostFor(book, forCover: false, characters * perCharacter), MostFor(book, forCover: true, characters * Math.Max(1, perCharacter)));
    }

    /// <summary>The characters this book is drawn with: the ones recorded on its first drawing that had any, otherwise
    /// the newest locked versions now (none if the book already has drawings made without them).</summary>
    internal async Task<List<Character>> CharactersForAsync(Book book, BookDefaults settings, CancellationToken cancellationToken)
    {
        var recorded = await db.Assets.AsNoTracking()
            .Where(a => a.BookId == book.Id && a.ReferenceCharacterIds != null)
            .OrderBy(a => a.CreatedAt).ThenBy(a => a.Id)
            .Select(a => a.ReferenceCharacterIds)
            .FirstOrDefaultAsync(cancellationToken);
        if (recorded is not null)
        {
            var ids = recorded.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(s => Guid.TryParse(s, out var id) ? id : Guid.Empty)
                .Where(id => id != Guid.Empty)
                .ToList();
            var kept = await db.Characters.AsNoTracking().Where(c => ids.Contains(c.Id)).ToListAsync(cancellationToken);
            return Ordered(kept);
        }

        // A book that already has drawings made without references (before any character was locked) keeps its look.
        if (book.CurrentVersion?.Pages.Any(p => p.Image is { PromptKey: not null }) == true)
        {
            return [];
        }

        // A comic with its own characters has no Dishu and Ruva at all, not even on the cover.
        var brand = settings.Heroes.Trim().Length > 0 && book.HeroPresence != HeroPresence.None;
        var seriesId = book.SeriesId;
        var superheroes = brand && book.Superheroes;
        var history = HistoryRules.IsHistory(book);
        var kiteSquad = book.KiteSquad;
        var friends = brand && book.FriendsLook is not null;
        var locked = await db.Characters.AsNoTracking()
            .Where(c => c.State == CharacterState.Locked && ((brand && c.IsBrand) || (seriesId != null && c.SeriesId == seriesId)
                || (superheroes && c.SeriesId != null && db.Series.Any(s => s.Id == c.SeriesId && s.Name == Superheroes.SeriesName))
                || (kiteSquad && c.SeriesId != null && db.Series.Any(s => s.Id == c.SeriesId && s.Name == KiteSquad.SeriesName))
                || (friends && c.SeriesId != null && db.Series.Any(s => s.Id == c.SeriesId && s.Name == Friends.SeriesName))
                || (history && c.SeriesId != null && db.Series.Any(s => s.Id == c.SeriesId && s.Name == HistoryRules.SeriesName))))
            .ToListAsync(cancellationToken);

        // A superhero book is drawn from a hero's locked outfit pictures ("Super Dishu"), whatever its series, and then
        // not from the everyday pictures of the same hero ("Dishu"): the two would disagree about the clothes.
        if (superheroes)
        {
            locked = locked.Where(c => !c.IsBrand || !locked.Any(o => !o.IsBrand && o.Name.Contains(c.Name, StringComparison.OrdinalIgnoreCase))).ToList();
        }
        return Ordered(locked.GroupBy(c => c.LineageId).Select(g => g.OrderByDescending(c => c.Version).First()));
    }

    /// <summary>True when this superhero book has no locked outfit pictures yet for one of its heroes, so the everyday
    /// ones are used for faces and hair (or none at all). Gate 1 tells the owner.</summary>
    public async Task<bool> OutfitsMissingAsync(Book book, CancellationToken cancellationToken = default)
    {
        if (!book.Superheroes)
        {
            return false;
        }

        var characters = await CharactersForAsync(book, await defaults.GetAsync(cancellationToken), cancellationToken);
        return characters.Count == 0 || characters.Any(c => c.IsBrand);
    }

    /// <summary>True when a child of the team has no locked pictures yet. Gate 1 tells the owner.</summary>
    public async Task<bool> SquadPicturesMissingAsync(Book book, CancellationToken cancellationToken = default)
    {
        if (!book.KiteSquad)
        {
            return false;
        }

        var locked = (await CharactersForAsync(book, await defaults.GetAsync(cancellationToken), cancellationToken)).Select(c => c.Name).ToList();
        return (await squad.MembersAsync(cancellationToken)).Any(m => m.Name != KiteSquad.Pet.Name && !locked.Contains(m.Name, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>True when one of the friends in this book has no locked pictures yet. Gate 1 tells the owner.</summary>
    public async Task<bool> FriendsPicturesMissingAsync(Book book, CancellationToken cancellationToken = default)
    {
        if (book.FriendsLook is null)
        {
            return false;
        }

        var locked = (await CharactersForAsync(book, await defaults.GetAsync(cancellationToken), cancellationToken)).Select(c => c.Name).ToList();
        return Friends.Names(book.FriendsLook).Any(n => !locked.Contains(n, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>True when this history book's Grandpa or Grandma has no locked pictures yet. Gate 1 tells the owner.</summary>
    public async Task<bool> GrandparentsMissingAsync(Book book, CancellationToken cancellationToken = default)
    {
        if (!HistoryRules.IsHistory(book))
        {
            return false;
        }

        var names = (await CharactersForAsync(book, await defaults.GetAsync(cancellationToken), cancellationToken)).Select(c => c.Name).ToList();
        return HistoryRules.Grandparents.Any(g => !names.Contains(g, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>The friends' pictures show them with gift boxes and a teddy, which don't belong in every scene.</summary>
    private static string OnlyWhoTheyAre(Book book) => book.FriendsLook is null ? ""
        : " Take only the faces, hair, clothes and sizes from the reference pictures: leave out what the children hold there, and how they sit or stand, unless the scene asks for it.";

    /// <summary>In a superhero book, a hero's everyday pictures are for the face, hair and size only.</summary>
    private static string EverydayClothes(Book book, IReadOnlyList<Character> characters)
    {
        var everyday = book.Superheroes ? characters.Where(c => c.IsBrand).Select(c => c.Name).ToList() : [];
        return everyday.Count == 0 ? "" : $" The pictures of {string.Join(" and ", everyday)} show everyday clothes: copy only the face, hair and size from them, and dress them in the superhero outfits described here.";
    }

    private static List<Character> Ordered(IEnumerable<Character> characters) =>
        characters.OrderByDescending(c => c.IsBrand).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ThenBy(c => c.Id).ToList();

    private static List<string> ViewsFor(int perCharacter) => perCharacter switch
    {
        <= 0 => [],
        1 => ["full-body"],
        _ => ["full-body", "front"],
    };

    /// <summary>Covers and story pictures are painted in colour; every other page is line art.</summary>
    private static string WhoIsWho(List<string> names, bool inColour) => inColour
        ? $"The reference pictures show the book's characters: {string.Join("; ", names)}. When a character is in the picture, paint them exactly as they look there (face, hair, clothes and colours), in full colour."
        : $"The reference pictures show the book's characters: {string.Join("; ", names)}. When a character is in the scene, draw them exactly as they look there (face, hair and clothes), but as black and white line art like the rest of the page: ignore the colours in the reference pictures and copy nothing else from them.";
}
