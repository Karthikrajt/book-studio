using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Planning;

namespace BookStudio.Web.Components.Shared;

/// <summary>One number with the words below it, for <see cref="KeyFacts"/>.</summary>
/// <param name="Warn">The owner should look at this one before approving.</param>
public sealed record KeyFact(string Number, string Words, bool Warn = false)
{
    /// <summary>The AI cost beside what this book may cost.</summary>
    public static KeyFact Cost(decimal estimateInr, decimal limitInr) =>
        new(Ui.Rupees(estimateInr), $"AI cost, of {Ui.Rupees(limitInr)} allowed", estimateInr > limitInr);

    /// <summary>What the owner keeps from one copy: of the paperback when that is known, else of the first product that is.
    /// An unknown is never guessed.</summary>
    public static KeyFact Keep(IReadOnlyList<ProductProfit> products)
    {
        var best = products.Where(p => p.Profit is not null).OrderByDescending(p => p.Format == BookFormat.Paperback).FirstOrDefault();
        if (best?.Profit is not { } profit)
        {
            return new("?", "you keep a copy: not known yet");
        }

        var copy = best.Format switch
        {
            BookFormat.Paperback => "paperback",
            BookFormat.Ebook => "ebook",
            _ => "printable PDF",
        };
        return profit.KeepInr <= 0 ? new("-" + Ui.Rupees(-profit.KeepInr), $"you lose per {copy}", true) : new(Ui.Rupees(profit.KeepInr), $"you keep per {copy}");
    }
}
