namespace BookStudio.Core.Books;

public enum AssetKind
{
    Illustration,
    LineArt,
    Cover,
    Spine,
    CharacterReference,
}

/// <summary>A generated or processed image, with everything needed to make it again.</summary>
public sealed class Asset
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid? BookId { get; set; }
    public AssetKind Kind { get; set; }

    /// <summary>Path inside the file store, such as "books/{id}/pages/p01-v2.png".</summary>
    public string FilePath { get; set; } = "";

    /// <summary>The prompt as sent, and which stored prompt template and version made it.</summary>
    public string Prompt { get; set; } = "";
    public string? PromptKey { get; set; }
    public int? PromptVersion { get; set; }

    public string Model { get; set; } = "";
    public long? Seed { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public int Dpi { get; set; }

    /// <summary>The result of the vision check, for pictures checked on their own (cover pictures). Null
    /// when not checked this way.</summary>
    public bool? CheckPassed { get; set; }
    public string? CheckNotes { get; set; }
    /// <summary>For a character's reference picture: which character version and which view (front, side,
    /// full body or expressions), and how many times the owner had it redrawn.</summary>
    public Guid? CharacterId { get; set; }
    public string? View { get; set; }
    public int RedoCount { get; set; }

    /// <summary>For a page or cover drawn with reference pictures: the character versions used, comma-separated ids.</summary>
    public string? ReferenceCharacterIds { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
