namespace BookStudio.Core.Books;

/// <summary>One version of a book's contents. Every regeneration or edit makes a new version;
/// old versions are never changed.</summary>
public sealed class BookVersion
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid BookId { get; set; }
    public int Number { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Why this version was made, such as "Redo page 4: make the elephant smaller".</summary>
    public string? Notes { get; set; }

    /// <summary>The structured plan the text model returned (outline, page list), as JSON.</summary>
    public string? ManuscriptJson { get; set; }

    /// <summary>The interior and cover files laid out from this version, once made.</summary>
    public string? InteriorPdfPath { get; set; }
    public string? CoverPdfPath { get; set; }
    public string? PrintablePdfPath { get; set; }

    public List<Page> Pages { get; set; } = [];

    /// <summary>Makes the next version: a copy of every page that later steps may change.
    /// The pages keep pointing at the same images until a page is redrawn.</summary>
    public BookVersion CopyAsNext(string notes) => new()
    {
        BookId = BookId,
        Number = Number + 1,
        Notes = notes,
        ManuscriptJson = ManuscriptJson,
        Pages = Pages.OrderBy(p => p.Number).Select(p => p.Copy()).ToList(),
    };
}
