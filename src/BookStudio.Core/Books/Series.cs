namespace BookStudio.Core.Books;

/// <summary>A group of books sold together, such as "Tamil Festival Colouring".</summary>
public sealed class Series
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Name { get; set; } = "";
    public string Theme { get; set; } = "";
    public string AgeRange { get; set; } = "";
    public int NextNumber { get; set; } = 1;
    public List<Character> Characters { get; set; } = [];
}

/// <summary>Where a character is in its life: a draft can change; a locked version never changes (books drawn with
/// it keep pointing at it); an archived character is hidden but kept, because old books use its pictures.</summary>
public enum CharacterState
{
    Draft,
    Locked,
    Archived,
}

/// <summary>A character reused across books: a brand character (in every book) or one series' character, with
/// reference pictures so it looks the same each time. Each version is its own row; all versions of one character
/// share a <see cref="LineageId"/>, and a locked version is never changed.</summary>
public sealed class Character
{
    public const int MaxNameLength = 100;
    public const int MaxDescriptionLength = 1000;

    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>The same for every version of this character (the first version's id).</summary>
    public Guid LineageId { get; set; }
    public int Version { get; set; } = 1;
    public CharacterState State { get; set; } = CharacterState.Draft;

    /// <summary>A brand character appears in every brand book; otherwise the character belongs to <see cref="SeriesId"/>.</summary>
    public bool IsBrand { get; set; }
    public Guid? SeriesId { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";

    /// <summary>The front view, shown on the character's card.</summary>
    public Guid? ReferenceAssetId { get; set; }
    public Asset? ReferenceAsset { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ApprovedAt { get; set; }
    public string? ApprovedBy { get; set; }

    public bool CanChange => State == CharacterState.Draft;

    /// <summary>The next version: a draft copy of this one's words. Pictures are made again for it.</summary>
    public Character NextVersion() => new()
    {
        LineageId = LineageId,
        Version = Version + 1,
        IsBrand = IsBrand,
        SeriesId = SeriesId,
        Name = Name,
        Description = Description,
    };
}
