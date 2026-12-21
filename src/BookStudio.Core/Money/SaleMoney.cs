namespace BookStudio.Core.Money;

/// <summary>Turns a store's money into rupees for the Money page. US dollars use the rate in the AI settings; pounds
/// and euros are taken as a fixed step above the dollar, which is close enough for a sales overview.</summary>
public static class SaleMoney
{
    public static decimal ToInr(decimal amount, string currency, decimal usdToInr) => Math.Round(currency.ToUpperInvariant() switch
    {
        "INR" => amount,
        "USD" => amount * usdToInr,
        "GBP" => amount * usdToInr * 1.27m,
        "EUR" => amount * usdToInr * 1.08m,
        "CAD" => amount * usdToInr * 0.72m,
        "AUD" => amount * usdToInr * 0.65m,
        _ => amount * usdToInr,
    }, 2);
}
