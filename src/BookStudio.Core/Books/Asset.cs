namespace BookStudio.Core.Books;

public enum AssetKind
{
    Illustration,
    LineArt,
    Cover,
    Spine,
    CharacterReference,

    /// <summary>A picture story's chart: the characters, places and things every page is drawn from.</summary>
    StoryChart,

    /// <summary>An activity book's sticker sheet: 12 small pictures the app cuts up for its puzzles (Phase 21).</summary>
    StickerSheet,

    /// <summary>One comic panel drawn on its own at Gate 2, in place of the panel cut from the page picture (Phase 22).</summary>
    ComicPanel,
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

    /// <summary>For a picture checked on its own (a character's reference picture): the kinds of fault the failed check
    /// named, from <see cref="PictureIssues"/>, with commas between them. Null when it passed, or when it was checked
    /// before the check named its faults. A picture that may be unsafe can't be accepted.</summary>
    public string? CheckIssues { get; set; }
    /// <summary>For a character's reference picture: which character version and which view (front, side,
    /// full body or expressions), and how many times the owner had it redrawn.</summary>
    public Guid? CharacterId { get; set; }
    public string? View { get; set; }
    public int RedoCount { get; set; }

    /// <summary>For a page or cover drawn with reference pictures: the character versions used, comma-separated ids.</summary>
    public string? ReferenceCharacterIds { get; set; }

    /// <summary>Why a page drawing was made: one of <see cref="AssetOrigins"/>. Null for drawings made before
    /// Phase 5; they are labelled from their model instead.</summary>
    public string? Origin { get; set; }

    /// <summary>How the picture was made (<see cref="PictureRecord"/> as JSON). Null for pictures made before Phase 25.</summary>
    public string? GenerationJson { get; set; }

    public PictureRecord? Generation => PictureRecord.Parse(GenerationJson);

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>The reasons a page drawing was made, stored in <see cref="Asset.Origin"/>.</summary>
public static class AssetOrigins
{
    public const string First = "first";
    public const string Automatic = "automatic";
    public const string Owner = "owner";
    public const string Upload = "upload";

    /// <summary>A comic panel cut from its page picture when the owner changed the page's layout (no AI call).</summary>
    public const string Cut = "cut";

    /// <summary>Plain words for a drawing's origin, for the page editor.</summary>
    public static string Describe(Asset asset) => asset.Origin switch
    {
        First => "First drawing",
        Automatic => "Automatic redraw after a failed check",
        Owner => "Your redraw",
        Upload => "Your drawing",
        Cut => "Cut from the page picture",
        _ => asset.Model == "owner upload" ? "Your drawing" : "Drawing",
    };
}
