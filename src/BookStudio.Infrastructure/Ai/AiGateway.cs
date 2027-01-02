using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Money;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BookStudio.Infrastructure.Ai;

/// <summary>
/// The only way the app calls a paid AI model. Before each call it checks the spending guards
/// (monthly limit, per-book limit); after each call it writes a <see cref="Cost"/> row and saves it
/// before the result is handed back, so every rupee is on record even if a later step fails.
/// </summary>
public sealed class AiGateway(
    BookStudioDbContext db,
    ITextModel textModel,
    IImageModel imageModel,
    IVisionModel visionModel,
    AppSettings settings,
    DrawingChoice drawing,
    Google.GoogleImageClient google,
    AiServiceCache service,
    IOptions<AiOptions> options,
    TimeProvider clock,
    ILogger<AiGateway> logger)
{
    /// <summary>The text model in use now, for showing to the owner.</summary>
    public string TextModel => textModel.Model;

    /// <summary>The drawing model in use now, for showing to the owner.</summary>
    public string ImageModel => drawing.Model ?? imageModel.Model;

    public Task<TextResult> TextAsync(Guid? bookId, string purpose, TextRequest request, CancellationToken cancellationToken = default) =>
        CallAsync(bookId, "text", textModel.Provider, textModel.Model, purpose, textModel.EstimateCostUsd(request),
            () => textModel.CompleteAsync(request, cancellationToken), r => (r.Model, r.Usage), cancellationToken);

    /// <summary>What the drawing model in use can do.</summary>
    public ImageCapabilities ImageCapabilities(string? drawingService = null) => Drawer(drawingService).Capabilities;

    /// <summary>Whether the owner can choose Google to draw a book.</summary>
    public bool OffersGoogle => service.Current.OffersGoogle;

    /// <summary>The second drawing model's name, for showing to the owner.</summary>
    public string GoogleModel => google.Model;

    /// <summary>Who draws. A book of Google's never goes to the other service by itself, also when the key is gone: the call
    /// then fails and says so. Only the stand-in AI, which is free, draws every book.</summary>
    private IImageModel Drawer(string? drawingService) =>
        DrawingServices.IsGoogle(drawingService) && !service.Current.UsesFake ? google : imageModel;

    /// <summary>Whether a story book can have finer pictures.</summary>
    public bool OffersFinerPictures => options.Value.OpenAi.FinerImageModel.Length > 0;

    /// <summary>The request with the model and size it will really be drawn with: the picture test's choice, the finer
    /// ones for a book that has them, or as asked.</summary>
    public ImageRequest Drawn(ImageRequest request, bool finer, string? drawingService = null) =>
        DrawingServices.IsGoogle(drawingService)
            ? finer && OffersFinerPictures ? new DrawingChoice { LongEdge = options.Value.OpenAi.FinerImageEdge }.Apply(request) : request
        : drawing.Model is null && finer && OffersFinerPictures
            ? new DrawingChoice { Model = options.Value.OpenAi.FinerImageModel, LongEdge = options.Value.OpenAi.FinerImageEdge }.Apply(request)
            : drawing.Apply(request);

    /// <summary>Whether pictures can be drawn at half price, when they may take up to a day.</summary>
    public bool OffersHalfPrice => imageModel.OvernightPriceShare < 1m;

    /// <summary>The share of the usual price that a book's page pictures cost.</summary>
    public decimal PageShare(Book book) => book.HalfPricePictures && !DrawingServices.IsGoogle(book.DrawingService) && Book.CanWaitForPictures(book.Type) ? imageModel.OvernightPriceShare : 1m;

    /// <param name="mayWait">The picture can come later. In a book with half-price pictures it is then ordered, and
    /// <see cref="PictureWaitingException"/> says that it is not ready yet.</param>
    public async Task<ImageResult> ImageAsync(Guid? bookId, string purpose, ImageRequest request, CancellationToken cancellationToken = default, bool mayWait = false)
    {
        var book = bookId is { } id ? await db.Books.Where(b => b.Id == id).Select(b => new { b.FinerPictures, b.HalfPricePictures, b.DrawingService, b.Status, b.Type }).FirstOrDefaultAsync(cancellationToken) : null;
        var drawingService = request.Service ?? book?.DrawingService;
        var drawer = Drawer(drawingService);
        var chosen = Drawn(request, book?.FinerPictures == true, drawingService);
        if (mayWait && drawer == imageModel && book is { HalfPricePictures: true, Status: BookStatus.Generating or BookStatus.ChecksFailed } && Book.CanWaitForPictures(book.Type) && OffersHalfPrice && drawing.Model is null)
        {
            return await OvernightAsync(bookId!.Value, purpose, chosen, cancellationToken);
        }

        return await DrawNowAsync(drawer, bookId, purpose, chosen, cancellationToken);
    }

    private Task<ImageResult> DrawNowAsync(IImageModel drawer, Guid? bookId, string purpose, ImageRequest chosen, CancellationToken cancellationToken) =>
        CallAsync(bookId, "image", drawer.Provider, chosen.Model ?? drawer.Model, purpose, drawer.EstimateCostUsd(chosen),
            () => TimedAsync(drawer, chosen, cancellationToken), r => (r.Model, r.Usage), cancellationToken);

    /// <summary>A picture at half price: ordered the first time, collected when it is ready. When the service won't draw
    /// it at that price, it is drawn at the normal one and the owner is told.</summary>
    private async Task<ImageResult> OvernightAsync(Guid bookId, string purpose, ImageRequest chosen, CancellationToken cancellationToken)
    {
        var name = Purpose(purpose);
        var order = await db.PictureOrders.FirstOrDefaultAsync(o => o.BookId == bookId && o.Purpose == name && o.UsedAt == null, cancellationToken);
        if (order is { RemoteId: null, State: PictureOrderState.Waiting })
        {
            // The app stopped while it was ordering. The service may have the order, so its cost stays on record.
            order.UsedAt = clock.GetUtcNow();
            if (await db.Costs.FindAsync([order.CostId], cancellationToken) is { } unknown)
            {
                SetTimedOut(unknown, purpose, unknown.AmountUsd, 1);
            }

            await db.SaveChangesAsync(cancellationToken);
            order = null;
        }

        order ??= await OrderAsync(bookId, name, chosen, cancellationToken);
        if (order.State == PictureOrderState.Waiting)
        {
            await CheckOrderAsync(order, cancellationToken);
        }

        switch (order.State)
        {
            case PictureOrderState.Waiting:
                throw new PictureWaitingException();

            case PictureOrderState.Ready:
                var result = await imageModel.CollectAsync(order.RemoteId!, chosen, cancellationToken);
                if (await db.Costs.FindAsync([order.CostId], cancellationToken) is { } cost && cost.Purpose.EndsWith(ReservedMark, StringComparison.Ordinal))
                {
                    Settle(cost, purpose + HalfPriceMark, result.Model, result.Usage);
                    await db.SaveChangesAsync(CancellationToken.None);
                }

                // Saved together with the page that gets the picture: if the app stops before that, the picture is
                // collected again, and it is not paid for again.
                order.UsedAt = clock.GetUtcNow();
                return result with { Seconds = 0 };

            case PictureOrderState.Refused when PictureRefusal.IsRefusal(order.Problem):
                // Refused for what it shows: the same words are not sent again at the normal price.
                order.UsedAt = clock.GetUtcNow();
                await db.SaveChangesAsync(CancellationToken.None);
                throw new AiServiceException(order.Problem!) { SafetyRefused = true, Status = 400 };

            default:
                await RaiseAlertOnceAsync(AlertLevel.Warning, $"The AI service did not draw some pictures at half price ({order.Problem}). They are drawn at the normal price.", bookId, cancellationToken);
                var now = await DrawNowAsync(imageModel, bookId, purpose, chosen, cancellationToken);
                order.UsedAt = clock.GetUtcNow();
                return now;
        }
    }

    private async Task<PictureOrder> OrderAsync(Guid bookId, string purpose, ImageRequest chosen, CancellationToken cancellationToken)
    {
        var estimateUsd = imageModel.EstimateCostUsd(chosen) * imageModel.OvernightPriceShare;
        var cost = await ReserveAsync(bookId, "image", imageModel.Provider, chosen.Model ?? imageModel.Model, purpose + HalfPriceMark, estimateUsd, cancellationToken);
        var order = new PictureOrder { BookId = bookId, Purpose = purpose, CostId = cost.Id, OrderedAt = clock.GetUtcNow() };
        db.PictureOrders.Add(order);
        await db.SaveChangesAsync(cancellationToken);
        try
        {
            order.RemoteId = await imageModel.OrderAsync(chosen, cancellationToken);
        }
        catch (AiServiceException ex)
        {
            if (ex.TimedOutCalls > 0)
            {
                SetTimedOut(cost, purpose + HalfPriceMark, estimateUsd, ex.TimedOutCalls);
            }
            else
            {
                db.Costs.Remove(cost);
            }

            if (ex.Transient)
            {
                db.PictureOrders.Remove(order);
                await db.SaveChangesAsync(CancellationToken.None);
                throw;
            }

            Refuse(order, ex.Message);
        }

        await db.SaveChangesAsync(CancellationToken.None);
        return order;
    }

    /// <summary>Asks the service how an order is doing and saves the answer. A refused order costs nothing.</summary>
    public async Task CheckOrderAsync(PictureOrder order, CancellationToken cancellationToken = default)
    {
        ImageOrderCheck check;
        try
        {
            check = await imageModel.CheckOrderAsync(order.RemoteId!, cancellationToken);
        }
        catch (AiServiceException ex) when (ex.Status == 404)
        {
            // Another key was entered since: the order can't be reached any more, but it may have been charged.
            Refuse(order, "the order is not on this AI key");
            if (await db.Costs.FindAsync([order.CostId], cancellationToken) is { } lost)
            {
                SetTimedOut(lost, order.Purpose, lost.AmountUsd, 1);
            }

            await db.SaveChangesAsync(CancellationToken.None);
            return;
        }

        if (check.State == PictureOrderState.Waiting)
        {
            return;
        }

        order.State = check.State;
        if (check.State == PictureOrderState.Refused)
        {
            Refuse(order, check.Problem ?? "no reason given");
            if (await db.Costs.FindAsync([order.CostId], cancellationToken) is { } cost)
            {
                db.Costs.Remove(cost);
            }
        }

        await db.SaveChangesAsync(CancellationToken.None);
    }

    private static void Refuse(PictureOrder order, string problem)
    {
        order.State = PictureOrderState.Refused;
        order.Problem = problem.Length > PictureOrder.MaxProblemLength ? problem[..PictureOrder.MaxProblemLength] : problem;
    }

    private async Task<ImageResult> TimedAsync(IImageModel drawer, ImageRequest request, CancellationToken cancellationToken)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var result = await drawer.GenerateAsync(request, cancellationToken);
        return result with { Seconds = watch.Elapsed.TotalSeconds };
    }

    /// <summary>The room for a picture check's answer. Models that think before they answer spend part of it on that;
    /// with too little, the answer comes back empty.</summary>
    public const int VisionTokens = 4000;

    /// <summary>One picture check. When no usable answer comes, it is asked once more with twice the room; without one
    /// after that, the result says so (<see cref="VisionResult.Answered"/>) instead of blaming the picture.</summary>
    public async Task<VisionResult> VisionAsync(Guid? bookId, string purpose, VisionRequest request, CancellationToken cancellationToken = default)
    {
        request = request with { MaxOutputTokens = VisionTokens };
        var result = await AskAsync(purpose, request);
        if (result.Answered)
        {
            return result;
        }

        logger.LogWarning("The check {PromptKey} got no usable answer ({Output} answer tokens); asking once more", request.PromptKey, result.Usage.OutputTokens);
        result = await AskAsync(purpose + " (retry)", request with { MaxOutputTokens = VisionTokens * 2 });
        return result.Answered ? result : result with { Passed = false, Notes = PageCheck.NoAnswer, Issues = null };

        Task<VisionResult> AskAsync(string what, VisionRequest ask) =>
            CallAsync(bookId, "vision", visionModel.Provider, visionModel.Model, what, visionModel.EstimateCostUsd(ask),
                () => visionModel.ReviewAsync(ask, cancellationToken), r => (r.Model, r.Usage), cancellationToken);
    }

    /// <summary>Sends a stored JSON prompt (with its system part and model settings) and checks the answer against
    /// the prompt's expected answer before it is used. An answer that doesn't fit is asked for once more (a normal,
    /// guarded call) with what was wrong; if that one doesn't fit either, an <see cref="AiServiceException"/> marked as a bad answer
    /// says which part was wrong, and nothing is returned.</summary>
    /// <param name="extra">Text added after the filled-in prompt, such as the owner's note for a redo.</param>
    /// <param name="check">The caller's own check of an answer that has the expected format, such as the number of
    /// pages: problems in plain words, empty when the answer is fine.</param>
    /// <param name="webSearch">Let the model search the web first (each search has its own price).</param>
    /// <param name="checkSources">Like <paramref name="check"/>, for an answer that has to fit the web pages the model saw.</param>
    public async Task<TextResult> PromptJsonAsync(
        Guid? bookId, string purpose, BookStudio.Core.Prompts.PromptTemplate template, IReadOnlyDictionary<string, string> values,
        string? extra = null, CancellationToken cancellationToken = default, Func<string, IReadOnlyList<string>>? check = null,
        bool webSearch = false, Func<TextResult, IReadOnlyList<string>>? checkSources = null)
    {
        var prompt = template.Render(values) + (string.IsNullOrWhiteSpace(extra) ? "" : extra);
        var request = new TextRequest(template.Key, prompt, values,
            Json: true,
            MaxOutputTokens: template.MaxOutputTokens ?? DefaultJsonTokens,
            System: template.RenderSystem(values),
            Temperature: template.Temperature,
            JsonSchema: template.JsonSchema) { WebSearch = webSearch };

        var result = await TextAsync(bookId, purpose, request, cancellationToken);
        result = result with { Text = JsonAnswer.Clean(result.Text) };
        var problems = Problems(result);
        if (problems.Count == 0)
        {
            return result;
        }

        // The retry says what was wrong, so the same mistake isn't paid for twice.
        request = request with
        {
            Prompt = prompt + (result.CutOff
                ? "\n\nYour last answer stopped before it was finished. Send the whole answer again as complete JSON."
                : $"\n\nYour last answer could not be used: {string.Join("; ", problems)}. Send the whole answer again as JSON, with these problems fixed."),
        };

        // An answer cut off at the length limit is asked for again with twice the room.
        var firstCutOff = result.CutOff;
        if (firstCutOff)
        {
            request = request with { MaxOutputTokens = Math.Min(request.MaxOutputTokens * 2, MaxJsonTokens) };
        }

        logger.LogWarning("Answer to prompt {PromptKey} v{Version} didn't fit ({Problems}; cut off: {CutOff}, {Output} answer tokens); asking once more",
            template.Key, template.Version, string.Join("; ", problems), result.CutOff, result.Usage.OutputTokens);
        result = await TextAsync(bookId, purpose + " (retry)", request, cancellationToken);
        result = result with { Text = JsonAnswer.Clean(result.Text) };
        problems = Problems(result);
        if (problems.Count == 0)
        {
            return result;
        }

        if (result.CutOff)
        {
            throw new AiServiceException(
                $"The AI's answer was cut off before it finished, twice (the limit was {request.MaxOutputTokens:N0} answer tokens). A long book needs a long answer: try fewer pages, or raise this prompt's answer length in Settings → AI prompts.",
                badAnswer: true);
        }

        throw new AiServiceException($"The AI's answer didn't match the expected format, twice: {string.Join("; ", problems)}.", badAnswer: true);

        IReadOnlyList<string> Problems(TextResult answer)
        {
            var format = BookStudio.Infrastructure.Prompts.PromptLibrary.Validate(template, answer.Text);
            return format.Count > 0 ? format : [.. check?.Invoke(answer.Text) ?? [], .. checkSources?.Invoke(answer) ?? []];
        }
    }

    /// <summary>The answer length for a JSON prompt that sets none. Models that think before they answer spend
    /// part of it thinking, so a 30-page plan needs far more than the answer itself (4,000 was too little).</summary>
    public const int DefaultJsonTokens = 16000;

    /// <summary>The most a retry after a cut-off answer may ask for.</summary>
    public const int MaxJsonTokens = 32000;

    /// <summary>Marks a cost row whose call is still running (or whose app stopped during the call).</summary>
    public const string ReservedMark = " (reserved)";

    /// <summary>Marks the cost of a picture drawn at half price.</summary>
    public const string HalfPriceMark = " (half price)";

    /// <summary>Marks a cost row for tries that got no answer in time. It holds the most they could have cost.</summary>
    public const string TimedOutMark = " (timed out, may have been charged)";

    /// <summary>Ends the purpose of a call that was charged and gave no picture.</summary>
    public const string NoPictureMark = " (no picture)";

    /// <summary>One paid call: check the spending guards and reserve the estimated cost in one locked step, make the
    /// call, then replace the reservation with the actual cost. A failed call (nothing charged) removes its
    /// reservation; a call that timed out keeps it. If the app or the job stops during the call, the reservation stays, so the cost is never lost.</summary>
    private async Task<T> CallAsync<T>(
        Guid? bookId, string service, string provider, string model, string purpose, decimal estimateUsd,
        Func<Task<T>> call, Func<T, (string Model, AiUsage Usage)> describe, CancellationToken cancellationToken)
    {
        var cost = await ReserveAsync(bookId, service, provider, model, purpose, estimateUsd, cancellationToken);
        T result;
        try
        {
            result = await call();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The job was stopped during the call, so the provider may still charge for it: the reservation stays.
            throw;
        }
        catch (AiServiceException ex) when (ex.TimedOutCalls > 0)
        {
            // No answer came in time, but the provider may have finished the work and charged for it.
            SetTimedOut(cost, purpose, estimateUsd, ex.TimedOutCalls);
            await db.SaveChangesAsync(CancellationToken.None);
            throw;
        }
        catch (AiServiceException ex) when (ex.ChargedUsd > 0)
        {
            // No picture, but the service charged for reading the request.
            Settle(cost, purpose + NoPictureMark, model, new AiUsage(CostUsd: ex.ChargedUsd));
            await db.SaveChangesAsync(CancellationToken.None);
            throw;
        }
        catch
        {
            db.Costs.Remove(cost);
            await db.SaveChangesAsync(CancellationToken.None);
            throw;
        }

        var (usedModel, usage) = describe(result);
        Settle(cost, purpose, usedModel, usage);
        if (usage.TimedOutCalls > 0)
        {
            // Earlier tries got no answer in time; they are a line of their own, so this call's cost stays exact.
            var lost = new Cost { BookId = bookId, Service = service, Provider = provider, Model = usedModel, At = cost.At };
            SetTimedOut(lost, purpose, estimateUsd, usage.TimedOutCalls);
            db.Costs.Add(lost);
        }

        await db.SaveChangesAsync(CancellationToken.None);
        return result;
    }

    /// <summary>Replaces a reservation with what the call really cost.</summary>
    private void Settle(Cost cost, string purpose, string model, AiUsage usage)
    {
        cost.Model = model;
        cost.Purpose = Purpose(purpose);
        cost.InputTokens = usage.InputTokens;
        cost.OutputTokens = usage.OutputTokens;
        cost.Images = usage.Images;
        cost.AmountUsd = usage.CostUsd;
        cost.AmountInr = ToInr(usage.CostUsd);
    }

    /// <summary>Records <paramref name="calls"/> tries without an answer at the most they could have cost.</summary>
    private void SetTimedOut(Cost cost, string purpose, decimal estimateUsd, int calls)
    {
        cost.Purpose = Purpose(purpose, TimedOutMark);
        cost.AmountUsd = estimateUsd * calls;
        cost.EstimateUsd = cost.AmountUsd;
        cost.AmountInr = ToInr(cost.AmountUsd);
    }

    /// <summary>The most a call could cost, in rupees, from list prices: shown before the owner confirms a paid try.</summary>
    public decimal EstimateInr(TextRequest request) => ToInr(textModel.EstimateCostUsd(request));

    public decimal EstimateInr(ImageRequest request) => ToInr(imageModel.EstimateCostUsd(request));

    /// <summary>The most a picture could cost in US dollars, drawn by the service a book has.</summary>
    public decimal EstimateUsd(ImageRequest request, string? drawingService) => Drawer(drawingService).EstimateCostUsd(request);

    public decimal EstimateInr(VisionRequest request) => ToInr(visionModel.EstimateCostUsd(request));

    public decimal ToInr(decimal usd) => Math.Round(usd * options.Value.UsdToInr, 2);

    /// <summary>Key of the PostgreSQL advisory lock that makes "check the limits, then reserve" one step, so two
    /// jobs running at once can't both slip under a limit.</summary>
    internal const long SpendLockKey = 0x426F6F6B5370656EL;

    private async Task<Cost> ReserveAsync(Guid? bookId, string service, string provider, string model, string purpose, decimal estimateUsd, CancellationToken cancellationToken)
    {
        var limits = await settings.GetSpendLimitsAsync(cancellationToken);
        var monthStart = SpendRules.MonthStart(clock.GetUtcNow());
        Book? book = null;
        SpendVerdict verdict;
        // Asked fresh each time: the owner can delete a book while a job draws it.
        if (await db.Books.AnyAsync(b => b.Id == bookId && b.ArchivedAt != null, cancellationToken))
        {
            throw new SpendLimitException(SpendVerdict.BookArchived, Book.ArchiveReason);
        }

        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock({0})", [SpendLockKey], cancellationToken);
            var spentThisMonth = await db.Costs.Where(c => c.At >= monthStart).SumAsync(c => c.AmountInr, cancellationToken);
            decimal spentOnBook = 0;
            if (bookId is { } id)
            {
                book = await db.Books.FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
                spentOnBook = await db.Costs.Where(c => c.BookId == id).SumAsync(c => c.AmountInr, cancellationToken);
            }

            verdict = SpendRules.Check(limits, spentThisMonth, spentOnBook, book?.Type, book?.OverBudgetApproved ?? false, ToInr(estimateUsd));
            if (verdict == SpendVerdict.Allowed)
            {
                var cost = new Cost
                {
                    BookId = bookId,
                    Service = service,
                    Provider = provider,
                    Model = model,
                    Purpose = Purpose(purpose, ReservedMark),
                    AmountUsd = estimateUsd,
                    EstimateUsd = estimateUsd,
                    AmountInr = ToInr(estimateUsd),
                    At = clock.GetUtcNow(),
                };
                db.Costs.Add(cost);
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                await WarnNearMonthlyLimitAsync(limits, spentThisMonth, spentThisMonth + cost.AmountInr, cancellationToken);
                return cost;
            }
        }

        var message = verdict == SpendVerdict.MonthlyLimitReached
            ? $"Paid AI stopped: this month's AI spending reached the ₹{limits.MonthlyInr:N0} limit. Raise the limit in Settings or wait for next month."
            : $"\"{book?.Title}\" has reached its ₹{limits.BookLimitInr(book!.Type):N0} AI limit. Open the book and OK more spending to continue.";
        await RaiseAlertOnceAsync(verdict == SpendVerdict.MonthlyLimitReached ? AlertLevel.Stop : AlertLevel.Warning, message, bookId, cancellationToken);
        logger.LogWarning("Spending guard stopped a paid AI call ({Verdict}) for {Purpose}", verdict, purpose);
        throw new SpendLimitException(verdict, message);
    }

    /// <summary>Warns the owner once a month when AI spending passes <see cref="SpendRules.WarnAtShare"/> of the limit.</summary>
    private async Task WarnNearMonthlyLimitAsync(SpendLimits limits, decimal before, decimal after, CancellationToken cancellationToken)
    {
        if (!SpendRules.CrossesWarning(limits, before, after))
        {
            return;
        }

        var now = clock.GetUtcNow();
        var message = $"AI spending this month ({now:MMMM yyyy}) has passed {SpendRules.WarnAtShare:P0} of the ₹{limits.MonthlyInr:N0} limit.";
        var monthStart = SpendRules.MonthStart(now);
        if (!await db.Alerts.AnyAsync(a => a.Message == message && a.At >= monthStart, cancellationToken))
        {
            db.Alerts.Add(new Alert { Level = AlertLevel.Warning, Message = message, At = now });
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private static string Purpose(string purpose, string mark = "")
    {
        var max = 200 - mark.Length;
        return (purpose.Length > max ? purpose[..max] : purpose) + mark;
    }

    private async Task RaiseAlertOnceAsync(AlertLevel level, string message, Guid? bookId, CancellationToken cancellationToken)
    {
        var since = clock.GetUtcNow().AddHours(-12);
        var exists = await db.Alerts.AnyAsync(a => !a.Dismissed && a.Message == message && a.At >= since, cancellationToken);
        if (!exists)
        {
            db.Alerts.Add(new Alert { Level = level, Message = message, BookId = bookId, At = clock.GetUtcNow() });
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
