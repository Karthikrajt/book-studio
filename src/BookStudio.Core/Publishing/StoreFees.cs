namespace BookStudio.Core.Publishing;

/// <summary>What a store keeps from one sale of a format, loaded from configuration so it changes without code.</summary>
public sealed class StoreFees
{
    public BookFormat Format { get; set; }

    /// <summary>The seller's share of the price, by price: the row with the highest <see cref="RoyaltyStep.FromPrice"/>
    /// at or below the price is used. No rows means the seller gets the whole price, less the fees below.</summary>
    public List<RoyaltyStep> Royalties { get; set; } = [];

    /// <summary>Fees that are a share of the price, added together (0.115 is 11.5%).</summary>
    public decimal PriceShare { get; set; }

    /// <summary>Fixed fees per sale in US dollars.</summary>
    public decimal PerSaleUsd { get; set; }

    /// <summary>Fixed fees per sale in rupees.</summary>
    public decimal PerSaleInr { get; set; }

    /// <summary>Printing cost by ink and page count. Empty for downloads.</summary>
    public List<PrintingCost> Printing { get; set; } = [];
}

/// <summary>The seller's share of the price from a price upwards.</summary>
public sealed class RoyaltyStep
{
    public decimal FromPrice { get; set; }
    public decimal Share { get; set; }
}

/// <summary>What printing one copy costs, for books in a range of page counts.</summary>
public sealed class PrintingCost
{
    public bool Colour { get; set; }

    /// <summary>KDP's cheaper colour printing, for longer books. Used only by books made for it.</summary>
    public bool StandardColour { get; set; }
    public int MinPages { get; set; }
    public int MaxPages { get; set; }
    public decimal BaseUsd { get; set; }
    public decimal PerPageUsd { get; set; }
}

/// <summary>What the seller keeps from one copy, before tax and before the book's AI cost.</summary>
/// <param name="KeepInr">Can be negative, when printing costs more than the royalty.</param>
public sealed record SaleProfit(decimal PriceUsd, decimal PrintingUsd, decimal KeepUsd, decimal KeepInr)
{
    /// <summary>How many copies pay back <paramref name="costInr"/>, or null when a copy earns nothing.</summary>
    public int? CopiesToPayBack(decimal costInr) =>
        KeepInr <= 0 ? null : (int)Math.Ceiling(Math.Max(0, costInr) / KeepInr);

    /// <summary>The sum for one copy, or null when the store's fees for this format, or the page count of a printed
    /// book, aren't known. An unknown is never guessed.</summary>
    /// <param name="interiorPages">Printed pages. Not used for downloads.</param>
    /// <param name="standardColour">Printed in KDP's standard colour instead of premium.</param>
    public static SaleProfit? For(StoreRule rule, BookFormat format, decimal priceUsd, int? interiorPages, bool colour, decimal usdToInr, bool standardColour = false)
    {
        if (rule.Fees.FirstOrDefault(f => f.Format == format) is not { } fees || priceUsd <= 0 || usdToInr <= 0)
        {
            return null;
        }

        var printing = 0m;
        if (format == BookFormat.Paperback)
        {
            if (interiorPages is not { } pages
                || fees.Printing.FirstOrDefault(p => p.Colour == colour && p.StandardColour == standardColour && pages >= p.MinPages && pages <= p.MaxPages) is not { } cost)
            {
                return null;
            }

            printing = cost.BaseUsd + cost.PerPageUsd * pages;
        }

        var share = 1m;
        if (fees.Royalties.Count > 0)
        {
            if (fees.Royalties.Where(r => r.FromPrice <= priceUsd).MaxBy(r => r.FromPrice) is not { } step)
            {
                return null;
            }

            share = step.Share;
        }

        var keep = priceUsd * (share - fees.PriceShare) - fees.PerSaleUsd - fees.PerSaleInr / usdToInr - printing;
        return new SaleProfit(priceUsd, printing, Math.Round(keep, 2), Math.Round(keep * usdToInr, 2));
    }
}
