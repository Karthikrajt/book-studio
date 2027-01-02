using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Stories;

namespace BookStudio.Infrastructure.Ai;

/// <summary>Estimates what a book will cost in AI calls, shown at Gate 1 before any money is spent on drawings.</summary>
public sealed class CostEstimator(ITextModel text, IVisionModel vision, AiGateway gateway)
{
    /// <summary>The estimate for any kind of book.</summary>
    /// <param name="paidPages">An activity book's picture pages, once they are planned; the usual share before that.</param>
    public decimal EstimateInr(Book book, int picturesPerStory, int referencesPerPage = 0, int referencesOnCover = 0, int? paidPages = null) => book.Type switch
    {
        BookType.StoryCollection => EstimateCollectionInr(book, picturesPerStory, referencesPerPage, referencesOnCover),
        BookType.Comic => EstimateComicInr(book, referencesPerPage, referencesOnCover),
        BookType.PictureStory => EstimateStoryBookInr(book, referencesPerPage, referencesOnCover),
        BookType.Activity when BookStudio.Core.Activities.MadeBook.Of(book) == BookStudio.Core.Activities.MadeBookKind.Learning =>
            EstimateActivityInr(0, 0, referencesOnCover, drawer: book.DrawingService, sheets: BookStudio.Core.Activities.LearningRules.Pictures(BookStudio.Core.Activities.LearningRules.Parts(book.StoryKind)) / BookStudio.Core.Activities.ActivityRules.Stickers),
        BookType.Activity => EstimateActivityInr(paidPages ?? (int)(book.PageCount * BookStudio.Core.Activities.ActivityRules.MaxPaidShare), referencesPerPage, referencesOnCover, gateway.PageShare(book), drawer: book.DrawingService),
        _ => EstimateBookInr(book, referencesPerPage, referencesOnCover),
    };

    /// <summary>Drawings plus checks for every page, a 30% allowance for redraws, the colour cover picture
    /// and its check (counted even when switched off in Settings, so the estimate errs high), the listing text and the visual bible.
    /// <paramref name="referencesPerPage"/> and <paramref name="referencesOnCover"/> are the character reference
    /// pictures sent with each drawing (see <c>CharacterReferences.CountAsync</c>); each one adds its input cost.</summary>
    public decimal EstimateBookInr(Book book, int referencesPerPage = 0, int referencesOnCover = 0)
    {
        var pages = Math.Max(1, book.PageCount);
        var none = new Dictionary<string, string>();
        var drawing = gateway.EstimateUsd(new ImageRequest("colouring.line-art", new string('x', 400), 1024, 1536, References: Pictures(referencesPerPage)), book.DrawingService);
        var check = vision.EstimateCostUsd(new VisionRequest("colouring.vision-check", new string('x', 600), [], References: Pictures(referencesPerPage)));
        var listing = text.EstimateCostUsd(new TextRequest("listing.write", new string('x', 2000), none));
        var bible = text.EstimateCostUsd(new TextRequest("book.visual-bible", new string('x', 2500), none));
        var cover = gateway.EstimateUsd(new ImageRequest("colouring.cover-art", new string('x', 600), 1024, 1536, References: Pictures(referencesOnCover)), book.DrawingService)
            + vision.EstimateCostUsd(new VisionRequest("colouring.cover-check", new string('x', 300), []));
        var usd = pages * (drawing * gateway.PageShare(book) + check) * 1.3m + cover + listing + bible;
        return gateway.ToInr(usd);
    }

    /// <summary>An activity book (Phase 21), shown at Gate 1: only the picture activities are paid (one drawing and
    /// one check each, with a 30% redraw allowance); the app makes the other puzzles free. Plus the sticker sheet and
    /// its check, the colour cover and its check, the plan, the listing and the visual bible.
    /// <paramref name="paidPages"/> is the number of picture-activity pages in the plan.</summary>
    public decimal EstimateActivityInr(int paidPages, int referencesPerPage = 0, int referencesOnCover = 0, decimal pageShare = 1m, int sheets = 1, string? drawer = null)
    {
        var none = new Dictionary<string, string>();
        var drawing = gateway.EstimateUsd(new ImageRequest("activity.picture", new string('x', 600), 1024, 1536, References: Pictures(referencesPerPage)), drawer);
        var check = vision.EstimateCostUsd(new VisionRequest("activity.vision-check", new string('x', 700), [], References: Pictures(referencesPerPage)));
        var plainCheck = vision.EstimateCostUsd(new VisionRequest("colouring.cover-check", new string('x', 400), []));
        var stickers = gateway.EstimateUsd(new ImageRequest("activity.sticker-sheet", new string('x', 600), 1536, 1024, References: Pictures(referencesPerPage)), drawer) + plainCheck;
        var cover = gateway.EstimateUsd(new ImageRequest("colouring.cover-art", new string('x', 600), 1024, 1536, References: Pictures(referencesOnCover)), drawer) + plainCheck;
        var plan = text.EstimateCostUsd(new TextRequest("activity.page-list", new string('x', 4000), none));
        var listing = text.EstimateCostUsd(new TextRequest("listing.write", new string('x', 2000), none));
        var bible = text.EstimateCostUsd(new TextRequest("book.visual-bible", new string('x', 2500), none));
        var usd = Math.Max(0, paidPages) * (drawing * pageShare + check) * 1.3m + stickers * (sheets > 1 ? sheets * 1.3m : 1) + cover + plan + listing + bible;
        return gateway.ToInr(usd);
    }

    /// <summary>A picture story book (Phase 14), shown at Gate 1 before any picture is paid for: the story picture
    /// chart and its check, one colour picture and check per page with the heroes' pictures and the chart, a 30%
    /// allowance for redraws, the cover with the chart, the listing, the story and the visual bible.</summary>
    public decimal EstimateStoryBookInr(Book book, int referencesPerPage = 0, int referencesOnCover = 0)
    {
        var pages = StoryRules.ClampStoryPages(book.PageCount);
        var none = new Dictionary<string, string>();
        var picture = DrawnUsd(book.FinerPictures, new ImageRequest("story.picture", new string('x', 600), 1024, 1024, References: Pictures(referencesPerPage + 1)), book.DrawingService);
        var check = vision.EstimateCostUsd(new VisionRequest("story.vision-check", new string('x', 600), [], References: Pictures(referencesPerPage + 1)));
        var plainCheck = vision.EstimateCostUsd(new VisionRequest("colouring.cover-check", new string('x', 600), []));
        var chart = DrawnUsd(book.FinerPictures, new ImageRequest("story.chart", new string('x', 800), 1536, 1024, References: Pictures(referencesOnCover)), book.DrawingService) + plainCheck;
        var cover = DrawnUsd(book.FinerPictures, new ImageRequest("story.cover-art", new string('x', 600), 1024, 1536, References: Pictures(referencesOnCover + 1)), book.DrawingService) + plainCheck;
        var story = OutlineUsd() + CheckUsd() + text.EstimateCostUsd(new TextRequest("story.write", new string('x', 3000), none));
        var listing = text.EstimateCostUsd(new TextRequest("listing.write", new string('x', 2000), none));
        var bible = text.EstimateCostUsd(new TextRequest("book.visual-bible", new string('x', 2500), none));
        var usd = pages * (picture * gateway.PageShare(book) + check) * 1.3m + chart + cover + story + listing + bible + AnswerRoom();
        return gateway.ToInr(usd);
    }

    /// <summary>A comic story (Phase 22), shown at Gate 1 before any picture is paid for: the chart and its check, one
    /// tall colour picture and check per comic page (all its panels in one picture) with the chart and, with Dishu and
    /// Ruva, their pictures; a 30% redraw allowance, the cover, the listing, the script and the visual bible.</summary>
    public decimal EstimateComicInr(Book book, int referencesPerPage = 0, int referencesOnCover = 0)
    {
        var pages = BookStudio.Core.Comics.ComicRules.ClampPages(book.PageCount);
        var none = new Dictionary<string, string>();
        var picture = DrawnUsd(book.FinerPictures, new ImageRequest("comic.page-picture", new string('x', 900), 1024, 1536, References: Pictures(referencesPerPage + 1)), book.DrawingService);
        var check = vision.EstimateCostUsd(new VisionRequest("comic.vision-check", new string('x', 800), [], References: Pictures(referencesPerPage + 1)));
        var plainCheck = vision.EstimateCostUsd(new VisionRequest("colouring.cover-check", new string('x', 600), []));
        var chart = DrawnUsd(book.FinerPictures, new ImageRequest("story.chart", new string('x', 800), 1536, 1024, References: Pictures(referencesOnCover)), book.DrawingService) + plainCheck;
        var cover = DrawnUsd(book.FinerPictures, new ImageRequest("comic.cover-art", new string('x', 600), 1024, 1536, References: Pictures(referencesOnCover + 1)), book.DrawingService) + plainCheck;
        var script = OutlineUsd() + CheckUsd() + text.EstimateCostUsd(new TextRequest("comic.script", new string('x', 6000), none));
        var listing = text.EstimateCostUsd(new TextRequest("listing.write", new string('x', 2000), none));
        var bible = text.EstimateCostUsd(new TextRequest("book.visual-bible", new string('x', 2500), none));
        var usd = pages * (picture * gateway.PageShare(book) + check) * 1.3m + chart + cover + script + listing + bible + AnswerRoom();
        return gateway.ToInr(usd);
    }

    /// <summary>What redrawing one comic page or one panel costs: a picture with the chart (and the heroes'
    /// pictures) and the page check.</summary>
    public decimal EstimateComicRedrawInr(int pages, int referencesPerPage = 0, bool finer = false, string? drawer = null)
    {
        var picture = DrawnUsd(finer, new ImageRequest("comic.page-picture", new string('x', 900), 1024, 1536, References: Pictures(referencesPerPage + 1)), drawer);
        var check = vision.EstimateCostUsd(new VisionRequest("comic.vision-check", new string('x', 800), [], References: Pictures(referencesPerPage + 1)));
        return gateway.ToInr(Math.Max(0, pages) * (picture + check));
    }

    /// <summary>A story collection's estimate (Phase 15): the plan, the chart, each story's words and kind check, its
    /// pictures with the heroes' pictures and the chart, a 30% redraw allowance on the pictures, the cover and the
    /// listing. <paramref name="picturesPerStory"/> comes from Settings.</summary>
    public decimal EstimateCollectionInr(Book book, int picturesPerStory, int referencesPerPage = 0, int referencesOnCover = 0)
    {
        var stories = StoryPartRules.ClampStories(book.PageCount);
        var pictures = stories * StoryPartRules.ClampPictures(picturesPerStory);
        var none = new Dictionary<string, string>();
        var picture = DrawnUsd(book.FinerPictures, new ImageRequest("story.picture", new string('x', 600), 1024, 1024, References: Pictures(referencesPerPage + 1)), book.DrawingService);
        var check = vision.EstimateCostUsd(new VisionRequest("story.vision-check", new string('x', 600), [], References: Pictures(referencesPerPage + 1)));
        var plainCheck = vision.EstimateCostUsd(new VisionRequest("colouring.cover-check", new string('x', 600), []));
        var chart = DrawnUsd(book.FinerPictures, new ImageRequest("story.chart", new string('x', 800), 1536, 1024, References: Pictures(referencesOnCover)), book.DrawingService) + plainCheck;
        var cover = DrawnUsd(book.FinerPictures, new ImageRequest("story.cover-art", new string('x', 600), 1024, 1536, References: Pictures(referencesOnCover + 1)), book.DrawingService) + plainCheck;
        var plan = text.EstimateCostUsd(new TextRequest("collection.plan", new string('x', 2500), none));
        var words = OutlineUsd() + CheckUsd() + text.EstimateCostUsd(new TextRequest("collection.write-story", new string('x', 5000), none))
            + text.EstimateCostUsd(new TextRequest("collection.story-check", new string('x', 3500), none));
        var listing = text.EstimateCostUsd(new TextRequest("listing.write", new string('x', 2000), none));
        var bible = text.EstimateCostUsd(new TextRequest("book.visual-bible", new string('x', 2500), none));
        var history = HistoryRules.IsHistory(book) ? FactsUsd() + 1.5m * FactCheckUsd() : 0m;
        var usd = pictures * (picture + check) * 1.3m + stories * (words + history) + chart + cover + plan + listing + bible + AnswerRoom();
        return gateway.ToInr(usd);
    }

    /// <summary>An edition of a story book in another language (Phase 14 US5): the translation (one call for a
    /// picture story; one for the titles plus one per story for a collection) and, when the cover picture has its
    /// words painted in, a new cover picture and its check. No page is drawn again.</summary>
    public decimal EstimateEditionInr(Book book, int stories, bool newCover, int referencesOnCover = 0)
    {
        var none = new Dictionary<string, string>();
        var calls = book.Type == BookType.StoryCollection ? 1 + Math.Max(0, stories) : 1;
        var translate = text.EstimateCostUsd(new TextRequest("story.translate", new string('x', book.Type == BookType.StoryCollection ? 5000 : 3000), none));
        var cover = newCover
            ? DrawnUsd(book.FinerPictures, new ImageRequest("story.cover-art", new string('x', 600), 1024, 1536, References: Pictures(referencesOnCover + 1)), book.DrawingService)
              + vision.EstimateCostUsd(new VisionRequest("story.vision-check", new string('x', 600), []))
            : 0m;
        return gateway.ToInr(calls * translate + cover + AnswerRoom());
    }

    /// <summary>One more cover picture and its check.</summary>
    public decimal EstimateCoverInr(Book book, int referencesOnCover = 0)
    {
        var check = vision.EstimateCostUsd(new VisionRequest("colouring.cover-check", new string('x', 600), []));
        var request = new ImageRequest("colouring.cover-art", new string('x', 600), 1024, 1536, References: Pictures(referencesOnCover + (BookTypes.IsStory(book.Type) ? 1 : 0)));
        return gateway.ToInr(DrawnUsd(book.FinerPictures, request with { PromptKey = BookTypes.IsStory(book.Type) ? "story.cover-art" : request.PromptKey }, book.DrawingService) + check);
    }

    /// <summary>The words of a finished book's welcome page and certificate, with new page names.</summary>
    public decimal EstimatePrintableWordsInr() =>
        gateway.ToInr(text.EstimateCostUsd(new TextRequest("book.printable-words", new string('x', 5000), new Dictionary<string, string>())));

    /// <summary>What redrawing one story page costs: a picture with the heroes' pictures and the chart, and its check.</summary>
    public decimal EstimateStoryRedrawInr(int pages, int referencesPerPage = 0, bool finer = false, string? drawer = null)
    {
        var picture = DrawnUsd(finer, new ImageRequest("story.picture", new string('x', 600), 1024, 1024, References: Pictures(referencesPerPage + 1)), drawer);
        var check = vision.EstimateCostUsd(new VisionRequest("story.vision-check", new string('x', 600), [], References: Pictures(referencesPerPage + 1)));
        return gateway.ToInr(Math.Max(0, pages) * (picture + check));
    }

    /// <summary>What checking story pictures again costs, without drawing.</summary>
    public decimal EstimatePictureCheckInr(int pages, int referencesPerPage = 0) =>
        gateway.ToInr(Math.Max(0, pages) * vision.EstimateCostUsd(new VisionRequest("story.vision-check", new string('x', 1500), [], References: Pictures(referencesPerPage + 1)) { MaxOutputTokens = 1500 }));

    /// <summary>What redrawing <paramref name="pages"/> pages costs: a drawing and its check each, with the
    /// book's character pictures. Shown before the owner confirms a group redraw.</summary>
    public decimal EstimateRedrawInr(int pages, int referencesPerPage = 0, string? drawer = null)
    {
        var drawing = gateway.EstimateUsd(new ImageRequest("colouring.line-art", new string('x', 400), 1024, 1536, References: Pictures(referencesPerPage)), drawer);
        var check = vision.EstimateCostUsd(new VisionRequest("colouring.vision-check", new string('x', 600), [], References: Pictures(referencesPerPage)));
        return gateway.ToInr(Math.Max(0, pages) * (drawing + check));
    }

    /// <summary>A picture at the model and size it will be drawn with.</summary>
    private decimal DrawnUsd(bool finer, ImageRequest request, string? drawer = null) => gateway.EstimateUsd(gateway.Drawn(request, finer, drawer), drawer);

    /// <summary>One story outline (<c>story.plan</c>): one for each story.</summary>
    private decimal OutlineUsd() => text.EstimateCostUsd(new TextRequest("story.plan", new string('x', 4000), new Dictionary<string, string>()));

    /// <summary>The checks of one new story: safety and review, and a half share of the one automatic improvement with
    /// its second check, because not every story needs it.</summary>
    private decimal CheckUsd() => OneCheckUsd() + 0.5m * (OneCheckUsd() + text.EstimateCostUsd(new TextRequest("story.improve", new string('x', 7000), new Dictionary<string, string>())));

    private decimal OneCheckUsd()
    {
        var none = new Dictionary<string, string>();
        return text.EstimateCostUsd(new TextRequest("check.text-safety", new string('x', 5000), none, MaxOutputTokens: 1000))
            + text.EstimateCostUsd(new TextRequest("story.review", new string('x', 8000), none));
    }

    /// <summary>What improving one page's words costs: the new words, their safety check and the check that they fit
    /// the picture and the pages around them.</summary>
    public decimal EstimateWordImprovementInr()
    {
        var none = new Dictionary<string, string>();
        return gateway.ToInr(text.EstimateCostUsd(new TextRequest("story.improve", new string('x', 7000), none))
            + text.EstimateCostUsd(new TextRequest("check.text-safety", new string('x', 1500), none, MaxOutputTokens: 1000))
            + text.EstimateCostUsd(new TextRequest("story.page-check", new string('x', 2500), none, MaxOutputTokens: 1000)));
    }

    /// <summary>What "Check this story" costs: the safety check and the review, without any rewrite; in a history book the
    /// fact check too.</summary>
    public decimal EstimateStoryCheckInr(bool history = false) => gateway.ToInr(OneCheckUsd() + (history ? FactCheckUsd() : 0m));

    /// <summary>What looking up one history story's facts costs, web searches included.</summary>
    public decimal EstimateFactsInr() => gateway.ToInr(FactsUsd());

    private decimal FactsUsd() => text.EstimateCostUsd(new TextRequest("history.facts", new string('x', 3500), new Dictionary<string, string>()) { WebSearch = true });

    private decimal FactCheckUsd() => text.EstimateCostUsd(new TextRequest("history.fact-check", new string('x', 9000), new Dictionary<string, string>(), MaxOutputTokens: 1500));

    /// <summary>What writing one collection story again costs: the outline, the words, the kind check and the story checks.</summary>
    public decimal EstimateCollectionStoryInr(bool history = false)
    {
        var none = new Dictionary<string, string>();
        return gateway.ToInr(OutlineUsd() + CheckUsd() + text.EstimateCostUsd(new TextRequest("collection.write-story", new string('x', 5000), none))
            + text.EstimateCostUsd(new TextRequest("collection.story-check", new string('x', 3500), none)) + (history ? 1.5m * FactCheckUsd() : 0m));
    }

    /// <summary>What writing a story again at Gate 1 costs: the outline and the story or script (for a collection,
    /// the plan of its stories) and the look of the book. A usual answer is counted, like the other estimates.</summary>
    public decimal EstimateStoryRewriteInr(BookType type)
    {
        var none = new Dictionary<string, string>();
        var words = type switch
        {
            BookType.Comic => new TextRequest("comic.script", new string('x', 6000), none),
            BookType.StoryCollection => new TextRequest("collection.plan", new string('x', 2500), none),
            _ => new TextRequest("story.write", new string('x', 3000), none),
        };
        var outline = type == BookType.StoryCollection ? 0m : OutlineUsd() + CheckUsd();
        return gateway.ToInr(outline + text.EstimateCostUsd(words) + text.EstimateCostUsd(new TextRequest("book.visual-bible", new string('x', 2500), none)));
    }

    /// <summary>The gateway holds room for a full-length JSON answer (<see cref="AiGateway.DefaultJsonTokens"/>) while a
    /// call runs, then keeps only what it cost. The estimates above count a usual answer for each text call, so one
    /// call's extra room is added: a book whose limit covers its estimate isn't stopped by that hold.</summary>
    private decimal AnswerRoom()
    {
        var usual = new TextRequest("story.write", "", new Dictionary<string, string>());
        return Math.Max(0m, text.EstimateCostUsd(usual with { MaxOutputTokens = AiGateway.DefaultJsonTokens }) - text.EstimateCostUsd(usual));
    }

    /// <summary>Stand-in pictures: only their number counts in an estimate.</summary>
    private static IReadOnlyList<byte[]>? Pictures(int count) =>
        count <= 0 ? null : Enumerable.Repeat(Array.Empty<byte>(), count).ToList();
}
