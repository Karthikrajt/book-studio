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

/// <summary>A character reused across a series, with a reference image so it looks the same each time.</summary>
public sealed class Character
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid? SeriesId { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public Guid? ReferenceAssetId { get; set; }
    public Asset? ReferenceAsset { get; set; }
}
