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
    public ImageCapabilities ImageCapabilities => imageModel.Capabilities;

    /// <summary>Whether a story book can have finer pictures.</summary>
    public bool OffersFinerPictures => options.Value.OpenAi.FinerImageModel.Length > 0;

    /// <summary>The request with the model and size it will really be drawn with: the picture test's choice, the finer
    /// ones for a book that has them, or as asked.</summary>
    public ImageRequest Drawn(ImageRequest request, bool finer) =>
        drawing.Model is null && finer && OffersFinerPictures
            ? new DrawingChoice { Model = options.Value.OpenAi.FinerImageModel, LongEdge = options.Value.OpenAi.FinerImageEdge }.Apply(request)
            : drawing.Apply(request);

    public async Task<ImageResult> ImageAsync(Guid? bookId, string purpose, ImageRequest request, CancellationToken cancellationToken = default)
    {
        var finer = bookId is { } id && await db.Books.Where(b => b.Id == id).Select(b => b.FinerPictures).FirstOrDefaultAsync(cancellationToken);
        var chosen = Drawn(request, finer);
        return await CallAsync(bookId, "image", imageModel.Provider, chosen.Model ?? imageModel.Model, purpose, imageModel.EstimateCostUsd(chosen),
            () => TimedAsync(chosen, cancellationToken), r => (r.Model, r.Usage), cancellationToken);
    }

    private async Task<ImageResult> TimedAsync(ImageRequest request, CancellationToken cancellationToken)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var result = await imageModel.GenerateAsync(request, cancellationToken);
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

    /// <summary>Marks a cost row for tries that got no answer in time. It holds the most they could have cost.</summary>
    public const string TimedOutMark = " (timed out, may have been charged)";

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
        catch
        {
            db.Costs.Remove(cost);
            await db.SaveChangesAsync(CancellationToken.None);
            throw;
        }

        var (usedModel, usage) = describe(result);
        cost.Model = usedModel;
        cost.Purpose = Purpose(purpose);
        cost.InputTokens = usage.InputTokens;
        cost.OutputTokens = usage.OutputTokens;
        cost.Images = usage.Images;
        cost.AmountUsd = usage.CostUsd;
        cost.AmountInr = ToInr(usage.CostUsd);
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
