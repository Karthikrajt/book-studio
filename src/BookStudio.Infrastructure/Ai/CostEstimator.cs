using BookStudio.Core.Ai;
using BookStudio.Core.Books;

namespace BookStudio.Infrastructure.Ai;

/// <summary>Estimates what a book will cost in AI calls, shown at Gate 1 before any money is spent on drawings.</summary>
public sealed class CostEstimator(ITextModel text, IImageModel image, IVisionModel vision, AiGateway gateway)
{
    /// <summary>Drawings plus checks for every page, a 30% allowance for redraws, the colour cover picture
    /// and its check (counted even when switched off in Settings, so the estimate errs high), the listing text and the visual bible.
    /// <paramref name="referencesPerPage"/> and <paramref name="referencesOnCover"/> are the character reference
    /// pictures sent with each drawing (see <c>CharacterReferences.CountAsync</c>); each one adds its input cost.</summary>
    public decimal EstimateBookInr(Book book, int referencesPerPage = 0, int referencesOnCover = 0)
    {
        var pages = Math.Max(1, book.PageCount);
        var none = new Dictionary<string, string>();
        var drawing = image.EstimateCostUsd(new ImageRequest("colouring.line-art", new string('x', 400), 1024, 1536, References: Pictures(referencesPerPage)));
        var check = vision.EstimateCostUsd(new VisionRequest("colouring.vision-check", new string('x', 300), []));
        var listing = text.EstimateCostUsd(new TextRequest("listing.write", new string('x', 2000), none));
        var bible = text.EstimateCostUsd(new TextRequest("book.visual-bible", new string('x', 2500), none));
        var cover = image.EstimateCostUsd(new ImageRequest("colouring.cover-art", new string('x', 600), 1024, 1536, References: Pictures(referencesOnCover))) + check;
        var usd = pages * (drawing + check) * 1.3m + cover + listing + bible;
        return gateway.ToInr(usd);
    }

    /// <summary>What redrawing <paramref name="pages"/> pages costs: a drawing and its check each, with the
    /// book's character pictures. Shown before the owner confirms a group redraw.</summary>
    public decimal EstimateRedrawInr(int pages, int referencesPerPage = 0)
    {
        var drawing = image.EstimateCostUsd(new ImageRequest("colouring.line-art", new string('x', 400), 1024, 1536, References: Pictures(referencesPerPage)));
        var check = vision.EstimateCostUsd(new VisionRequest("colouring.vision-check", new string('x', 300), []));
        return gateway.ToInr(Math.Max(0, pages) * (drawing + check));
    }

    /// <summary>Stand-in pictures: only their number counts in an estimate.</summary>
    private static IReadOnlyList<byte[]>? Pictures(int count) =>
        count <= 0 ? null : Enumerable.Repeat(Array.Empty<byte>(), count).ToList();
}
