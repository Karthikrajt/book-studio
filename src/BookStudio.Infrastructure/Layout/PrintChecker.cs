using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Infrastructure.Settings;

namespace BookStudio.Infrastructure.Layout;

/// <summary>Checks a version's print files (interior and cover PDF) against the print specification.</summary>
public sealed class PrintChecker(IFileStore files, BookDefaultsStore defaults)
{
    public async Task<List<PageCheck>> CheckAsync(BookVersion version, CancellationToken cancellationToken = default)
    {
        var settings = await defaults.GetAsync(cancellationToken);
        var drawings = version.Pages.Count(p => p.ImageAssetId is not null);
        var checks = new List<PageCheck>();
        if (version.InteriorPdfPath is not { } interiorPath || !files.Exists(interiorPath))
        {
            checks.Add(new PageCheck { Name = "Interior PDF", Passed = false, Detail = "Not laid out yet" });
        }
        else
        {
            checks.AddRange(PrintCheck.Interior(PdfInspector.Read(await files.ReadAsync(interiorPath, cancellationToken)), drawings, settings.BlankBacks)
                .Select(c => c with { Name = c.Name.StartsWith("Interior", StringComparison.Ordinal) ? c.Name : "Interior: " + c.Name.ToLowerInvariant() }));
        }

        if (version.CoverPdfPath is not { } coverPath || !files.Exists(coverPath))
        {
            checks.Add(new PageCheck { Name = "Cover PDF", Passed = false, Detail = "Not laid out yet" });
        }
        else
        {
            checks.AddRange(PrintCheck.Cover(PdfInspector.Read(await files.ReadAsync(coverPath, cancellationToken)), PrintSpec.InteriorPages(drawings, settings.BlankBacks), settings.Paper)
                .Select(c => c with { Name = c.Name.StartsWith("Cover", StringComparison.Ordinal) ? c.Name : "Cover: " + c.Name.ToLowerInvariant() }));
        }

        return checks;
    }
}
