namespace BookStudio.Infrastructure.Books;

/// <summary>Where each book's files go inside the file store.</summary>
public static class BookFiles
{
    public static string Raw(Guid bookId, Guid assetId) => $"books/{bookId:N}/raw/{assetId:N}.png";
    /// <summary>The finished colour picture that a "colouring with example" page was traced from, next to the page.</summary>
    public static string Coloured(string pagePath) => pagePath.Replace("/pages/", "/raw/", StringComparison.Ordinal);

    public static string Page(Guid bookId, Guid assetId) => $"books/{bookId:N}/pages/{assetId:N}.png";
    public static string StoryChart(Guid bookId, Guid assetId) => $"books/{bookId:N}/story-chart/{assetId:N}.png";
    public static string CoverArt(Guid bookId, Guid assetId) => $"books/{bookId:N}/cover-art/{assetId:N}.png";
    /// <summary>A comic page as lettered by the app, small, for the Gate 2 screens.</summary>
    public static string ComicPage(Guid bookId, int version, int page) => $"books/{bookId:N}/v{version}/comic/page-{page}.png";

    /// <summary>Answers already paid for while a story is being written; deleted once the story is saved.</summary>
    public static string StorySteps(Guid bookId) => $"books/{bookId:N}/story-steps.json";

    public static string Interior(Guid bookId, int version) => $"books/{bookId:N}/v{version}/interior.pdf";
    public static string Cover(Guid bookId, int version) => $"books/{bookId:N}/v{version}/cover.pdf";
    public static string CoverPreview(Guid bookId, int version) => $"books/{bookId:N}/v{version}/cover-full.png";
    public static string FrontCover(Guid bookId, int version) => $"books/{bookId:N}/v{version}/cover-front.png";
    public static string Printable(Guid bookId, int version) => $"books/{bookId:N}/v{version}/printable.pdf";

    /// <summary>The printable PDF for one paper size. US Letter keeps the original <c>printable.pdf</c> name, so
    /// <see cref="BookStudio.Core.Books.BookVersion.PrintablePdfPath"/> still points at it.</summary>
    public static string Printable(Guid bookId, int version, BookStudio.Core.Books.PrintableSize size) =>
        size == BookStudio.Core.Books.PrintableSize.Letter ? Printable(bookId, version) : $"books/{bookId:N}/v{version}/printable-{size.Key}.pdf";

    /// <summary>How many inside pages a store listing shows.</summary>
    public const int PreviewCount = 4;

    /// <summary>An inside page of the printable as a picture, for store listings. Numbered from 1.</summary>
    public static string Preview(Guid bookId, int version, int number) => $"books/{bookId:N}/v{version}/preview-{number}.png";

    /// <summary>The printable for another paper size, next to the US Letter one.</summary>
    public static string PrintableBeside(string letterPath, BookStudio.Core.Books.PrintableSize size) =>
        size == BookStudio.Core.Books.PrintableSize.Letter ? letterPath : letterPath.Replace("printable.pdf", $"printable-{size.Key}.pdf", StringComparison.Ordinal);
}

/// <summary>The preview pictures of a book's printable in the file store.</summary>
public static class BookPreviews
{
    public static async Task SavePreviewsAsync(this BookStudio.Core.Common.IFileStore files, Guid bookId, int version, IReadOnlyList<byte[]> pictures, CancellationToken cancellationToken = default)
    {
        for (var i = 0; i < pictures.Count; i++)
        {
            await files.SaveAsync(BookFiles.Preview(bookId, version, i + 1), pictures[i], cancellationToken);
        }
    }

    /// <summary>The saved previews, in order. Books laid out before Phase 26 have none.</summary>
    public static async Task<List<byte[]>> ReadPreviewsAsync(this BookStudio.Core.Common.IFileStore files, Guid bookId, int version, CancellationToken cancellationToken = default)
    {
        var pictures = new List<byte[]>();
        for (var i = 1; i <= BookFiles.PreviewCount && files.Exists(BookFiles.Preview(bookId, version, i)); i++)
        {
            pictures.Add(await files.ReadAsync(BookFiles.Preview(bookId, version, i), cancellationToken));
        }

        return pictures;
    }
}
