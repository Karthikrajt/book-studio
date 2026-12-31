using System.Security.Cryptography;
using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Layout;
using BookStudio.Infrastructure.Settings;

namespace BookStudio.Infrastructure.Books;

/// <summary>Builds a version's <see cref="QualityReport"/> from its pages, its stored drawings and its print files.
/// A story book given as <c>book</c> also gets the free story checks. Free: no AI call is made.</summary>
public sealed class QualityReporter(IFileStore files, PrintChecker print, BookDefaultsStore defaults)
{
    public async Task<QualityReport> BuildAsync(BookVersion version, CancellationToken cancellationToken = default, BookType type = BookType.Colouring, Book? book = null)
    {
        var drawings = new List<DrawingFacts>();
        foreach (var page in version.Pages.Where(p => p.Image is not null).OrderBy(p => p.Number))
        {
            string? hash = null;
            if (files.Exists(page.Image!.FilePath))
            {
                hash = Convert.ToHexString(SHA256.HashData(await files.ReadAsync(page.Image.FilePath, cancellationToken)));
            }

            drawings.Add(new DrawingFacts(page.Number, hash, page.Image.Width, page.Image.Height));
        }

        var printChecks = version.InteriorPdfPath is null && version.CoverPdfPath is null ? [] : await print.CheckAsync(version, cancellationToken, type, book?.StoryKind);
        var story = book is null ? [] : StoryChecks.For(book, version, (await defaults.GetAsync(cancellationToken)).AgeProfiles);
        return QualityReport.Build(version.Pages, drawings, printChecks, story);
    }
}
