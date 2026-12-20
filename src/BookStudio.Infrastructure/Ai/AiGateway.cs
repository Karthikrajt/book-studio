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
    IOptions<AiOptions> options,
    TimeProvider clock,
    ILogger<AiGateway> logger)
{
    /// <summary>The text model in use now, for showing to the owner.</summary>
    public string TextModel => textModel.Model;

    /// <summary>The drawing model in use now, for showing to the owner.</summary>
    public string ImageModel => imageModel.Model;

    public async Task<TextResult> TextAsync(Guid? bookId, string purpose, TextRequest request, CancellationToken cancellationToken = default)
    {
        await GuardAsync(bookId, textModel.EstimateCostUsd(request), purpose, cancellationToken);
        var result = await textModel.CompleteAsync(request, cancellationToken);
        await RecordAsync(bookId, "text", textModel.Provider, result.Model, purpose, result.Usage, cancellationToken);
        return result;
    }

    public async Task<ImageResult> ImageAsync(Guid? bookId, string purpose, ImageRequest request, CancellationToken cancellationToken = default)
    {
        await GuardAsync(bookId, imageModel.EstimateCostUsd(request), purpose, cancellationToken);
        var result = await imageModel.GenerateAsync(request, cancellationToken);
        await RecordAsync(bookId, "image", imageModel.Provider, result.Model, purpose, result.Usage, cancellationToken);
        return result;
    }

    public async Task<VisionResult> VisionAsync(Guid? bookId, string purpose, VisionRequest request, CancellationToken cancellationToken = default)
    {
        await GuardAsync(bookId, visionModel.EstimateCostUsd(request), purpose, cancellationToken);
        var result = await visionModel.ReviewAsync(request, cancellationToken);
        await RecordAsync(bookId, "vision", visionModel.Provider, result.Model, purpose, result.Usage, cancellationToken);
        return result;
    }

    /// <summary>The rupee amount for a dollar price.</summary>
    public decimal ToInr(decimal usd) => Math.Round(usd * options.Value.UsdToInr, 2);

    private async Task GuardAsync(Guid? bookId, decimal estimateUsd, string purpose, CancellationToken cancellationToken)
    {
        var limits = await settings.GetSpendLimitsAsync(cancellationToken);
        var monthStart = SpendRules.MonthStart(clock.GetUtcNow());
        var spentThisMonth = await db.Costs.Where(c => c.At >= monthStart).SumAsync(c => c.AmountInr, cancellationToken);

        Book? book = null;
        decimal spentOnBook = 0;
        if (bookId is { } id)
        {
            book = await db.Books.FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
            spentOnBook = await db.Costs.Where(c => c.BookId == id).SumAsync(c => c.AmountInr, cancellationToken);
        }

        var verdict = SpendRules.Check(limits, spentThisMonth, spentOnBook, book?.Type, book?.OverBudgetApproved ?? false, ToInr(estimateUsd));
        if (verdict == SpendVerdict.Allowed)
        {
            return;
        }

        var message = verdict == SpendVerdict.MonthlyLimitReached
            ? $"Paid AI stopped: this month's AI spending reached the ₹{limits.MonthlyInr:N0} limit. Raise the limit in Settings or wait for next month."
            : $"\"{book?.Title}\" has reached its ₹{limits.BookLimitInr(book!.Type):N0} AI limit. Open the book and OK more spending to continue.";
        await RaiseAlertOnceAsync(verdict == SpendVerdict.MonthlyLimitReached ? AlertLevel.Stop : AlertLevel.Warning, message, bookId, cancellationToken);
        logger.LogWarning("Spending guard stopped a paid AI call ({Verdict}) for {Purpose}", verdict, purpose);
        throw new SpendLimitException(verdict, message);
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

    private async Task RecordAsync(Guid? bookId, string service, string provider, string model, string purpose, AiUsage usage, CancellationToken cancellationToken)
    {
        db.Costs.Add(new Cost
        {
            BookId = bookId,
            Service = service,
            Provider = provider,
            Model = model,
            Purpose = purpose.Length > 200 ? purpose[..200] : purpose,
            InputTokens = usage.InputTokens,
            OutputTokens = usage.OutputTokens,
            Images = usage.Images,
            AmountUsd = usage.CostUsd,
            AmountInr = ToInr(usage.CostUsd),
            At = clock.GetUtcNow(),
        });
        await db.SaveChangesAsync(cancellationToken);
    }
}
