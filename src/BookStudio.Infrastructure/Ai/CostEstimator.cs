using BookStudio.Core.Ai;
using BookStudio.Core.Books;

namespace BookStudio.Infrastructure.Ai;

/// <summary>Estimates what a book will cost in AI calls, shown at Gate 1 before any money is spent on drawings.</summary>
public sealed class CostEstimator(ITextModel text, IImageModel image, IVisionModel vision, AiGateway gateway)
{
    /// <summary>Drawings plus checks for every page, a 30% allowance for redraws, the colour cover picture
    /// and its check (counted even when switched off in Settings, so the estimate errs high), the listing text and the visual bible.</summary>
    public decimal EstimateBookInr(Book book)
    {
        var pages = Math.Max(1, book.PageCount);
        var none = new Dictionary<string, string>();
        var drawing = image.EstimateCostUsd(new ImageRequest("colouring.line-art", new string('x', 400), 1024, 1536));
        var check = vision.EstimateCostUsd(new VisionRequest("colouring.vision-check", new string('x', 300), []));
        var listing = text.EstimateCostUsd(new TextRequest("listing.write", new string('x', 2000), none));
        var bible = text.EstimateCostUsd(new TextRequest("book.visual-bible", new string('x', 2500), none));
        var cover = image.EstimateCostUsd(new ImageRequest("colouring.cover-art", new string('x', 600), 1024, 1536)) + check;
        var usd = pages * (drawing + check) * 1.3m + cover + listing + bible;
        return gateway.ToInr(usd);
    }
}
