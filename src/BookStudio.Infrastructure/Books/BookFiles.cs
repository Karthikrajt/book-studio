namespace BookStudio.Infrastructure.Books;

/// <summary>Where each book's files go inside the file store.</summary>
public static class BookFiles
{
    public static string Raw(Guid bookId, Guid assetId) => $"books/{bookId:N}/raw/{assetId:N}.png";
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

    /// <summary>The printable for another paper size, next to the US Letter one.</summary>
    public static string PrintableBeside(string letterPath, BookStudio.Core.Books.PrintableSize size) =>
        size == BookStudio.Core.Books.PrintableSize.Letter ? letterPath : letterPath.Replace("printable.pdf", $"printable-{size.Key}.pdf", StringComparison.Ordinal);
}
