namespace BookStudio.Infrastructure.Ai.Google;

/// <summary>Google's drawing service ("Ai:Google" section). The key is normally entered in Settings → AI service; the
/// environment variable <c>Ai__Google__ApiKey</c> works too. Prices are list prices in US dollars, read on
/// https://ai.google.dev/gemini-api/docs/pricing on 1 January 2027.</summary>
public sealed class GoogleOptions
{
    public string ApiKey { get; set; } = "";
    public string BaseUrl { get; set; } = "https://generativelanguage.googleapis.com/v1/";
    public string ImageModel { get; set; } = "gemini-nano-banana-2.1";

    /// <summary>Token prices per million, for the estimate before a call and for the real cost after it.</summary>
    public decimal InputUsdPerMillion { get; set; } = 1.5m;
    public decimal TextOutputUsdPerMillion { get; set; } = 7.5m;
    public decimal ImageOutputUsdPerMillion { get; set; } = 30m;

    /// <summary>Tokens of a picture of about 1024 × 1024 pixels ("1K", $0.0336) and of about 2048 × 2048 ("2K", $0.0504).</summary>
    public int Image1KTokens { get; set; } = 1120;
    public int Image2KTokens { get; set; } = 1680;

    /// <summary>Tokens to expect for one reference picture, and for the model's thinking, so that estimates err high.</summary>
    public int ReferenceTokens { get; set; } = 1120;
    public int ThinkingTokens { get; set; } = 500;

    /// <summary>The most reference pictures one request may carry.</summary>
    public int MaxReferences { get; set; } = 14;

    /// <summary>New books start with Google as the one who draws.</summary>
    public bool ForNewBooks { get; set; }

    public bool HasKey => !string.IsNullOrWhiteSpace(ApiKey);
}
