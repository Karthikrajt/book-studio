using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Infrastructure.Settings;

namespace BookStudio.Infrastructure.Layout;

/// <summary>Checks a version's print files (interior and cover PDF) against the print specification.</summary>
public sealed class PrintChecker(IFileStore files, BookDefaultsStore defaults)
{
    public async Task<List<PageCheck>> CheckAsync(BookVersion version, CancellationToken cancellationToken = default, BookType type = BookType.Colouring, string? storyKind = null)
    {
        var story = type is BookType.PictureStory or BookType.StoryCollection;
        var comic = type == BookType.Comic;
        var example = type == BookType.ColourByExample;
        var collection = type == BookType.StoryCollection;
        var interiorPages = StoryRules.InteriorPages(version.Pages.Count);
        var settings = await defaults.GetAsync(cancellationToken);
        var drawings = version.Pages.Count(p => p.ImageAssetId is not null);
        var blankBacks = BookStudio.Core.Activities.MadeBook.BlankBacks(type, storyKind, settings.BlankBacks);
        var answerPages = type == BookType.Activity ? BookStudio.Core.Activities.ActivityRules.AnswerPages(version.Pages) : 0;
        var checks = new List<PageCheck>();
        if (version.InteriorPdfPath is not { } interiorPath || !files.Exists(interiorPath))
        {
            checks.Add(new PageCheck { Name = "Interior PDF", Passed = false, Detail = "Not laid out yet" });
        }
        else
        {
            var interior = PdfInspector.Read(await files.ReadAsync(interiorPath, cancellationToken));
            interiorPages = interior.PageCount;
            checks.AddRange((comic ? PrintCheck.ComicInterior(interior, version.Pages.Count) : collection ? PrintCheck.CollectionInterior(interior, drawings) : story ? PrintCheck.StoryInterior(interior, version.Pages.Count) : example ? PrintCheck.Interior(interior, 2 * drawings, ColourExample.InteriorPages(drawings)) : PrintCheck.Interior(interior, drawings, blankBacks, answerPages))
                .Select(c => c with { Name = c.Name.StartsWith("Interior", StringComparison.Ordinal) ? c.Name : "Interior: " + c.Name.ToLowerInvariant() }));
        }

        if (version.CoverPdfPath is not { } coverPath || !files.Exists(coverPath))
        {
            checks.Add(new PageCheck { Name = "Cover PDF", Passed = false, Detail = "Not laid out yet" });
        }
        else
        {
            var cover = PdfInspector.Read(await files.ReadAsync(coverPath, cancellationToken));
            checks.AddRange((comic ? PrintCheck.ComicCover(cover, BookStudio.Core.Comics.ComicRules.InteriorPages(version.Pages.Count)) : story ? PrintCheck.StoryCover(cover, collection ? interiorPages : StoryRules.InteriorPages(version.Pages.Count)) : example ? PrintCheck.Cover(cover, ColourExample.InteriorPages(drawings), PrintSpec.WhitePaper, ColourExample.SpinePerPage(ColourExample.InteriorPages(drawings))) : PrintCheck.Cover(cover, PrintSpec.InteriorPages(drawings, blankBacks, answerPages), settings.Paper))
                .Select(c => c with { Name = c.Name.StartsWith("Cover", StringComparison.Ordinal) ? c.Name : "Cover: " + c.Name.ToLowerInvariant() }));
        }

        return checks;
    }
}
