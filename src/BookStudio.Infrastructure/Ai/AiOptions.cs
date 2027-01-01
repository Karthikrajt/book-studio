namespace BookStudio.Infrastructure.Ai;

/// <summary>AI settings ("Ai" section). Keys come from environment variables, such as
/// <c>Ai__OpenAi__ApiKey</c> in /etc/bookstudio/bookstudio.env. Never put a key in a committed file.</summary>
public sealed class AiOptions
{
    /// <summary>"Fake" (default: no key, no cost, placeholder drawings) or "OpenAi".</summary>
    public string Provider { get; set; } = "Fake";

    /// <summary>Rupees per US dollar, used to turn provider prices into rupees.</summary>
    public decimal UsdToInr { get; set; } = 90m;

    public OpenAiOptions OpenAi { get; set; } = new();

    /// <summary>The second drawing service, for the books that the owner chose it for (Phase 59).</summary>
    public Google.GoogleOptions Google { get; set; } = new();

    /// <summary>Books can be drawn by Google: there is a key, and the stand-in AI is not in use.</summary>
    public bool OffersGoogle => !UsesFake && Google.HasKey;

    /// <summary>A cost the fake models pretend each call has, in dollars. 0 by default; tests set it.</summary>
    public decimal FakeCostUsd { get; set; }

    public bool UsesFake => !string.Equals(Provider, "OpenAi", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Settings for OpenAI or any service with the same API (set <see cref="BaseUrl"/>).</summary>
public sealed class OpenAiOptions
{
    public string ApiKey { get; set; } = "";
    public string BaseUrl { get; set; } = "https://api.openai.com/v1/";
    public string TextModel { get; set; } = "gpt-6.1-terra";
    public string VisionModel { get; set; } = "gpt-6.1-terra";
    /// <summary>gpt-image-1 and gpt-image-1-mini were shut down on 1 Dec 2026; 2.6 Flare is a current one.</summary>
    public string ImageModel { get; set; } = "gpt-image-2.6-flare";

    /// <summary>What a story book with "finer pictures" is drawn with. Empty takes that choice away.</summary>
    public string FinerImageModel { get; set; } = "gpt-image-2.6-sunburst";

    /// <summary>The longest side of a finer picture, in pixels.</summary>
    public int FinerImageEdge { get; set; } = 2048;

    /// <summary>List prices in US dollars per million tokens (from the project plan, Dec 2026). Check the provider's price page and update.</summary>
    public decimal TextInputUsdPerMillion { get; set; } = 1.00m;
    public decimal TextOutputUsdPerMillion { get; set; } = 5.00m;

    /// <summary>List price of one web search (Dec 2026: $10 per 1,000). The pages it finds are charged as input tokens.</summary>
    public decimal WebSearchUsd { get; set; } = 0.01m;

    /// <summary>The most searches one request may make.</summary>
    public int WebSearchesPerCall { get; set; } = 2;

    /// <summary>Input tokens to expect from the pages one search finds, for the spending guards.</summary>
    public int WebSearchTokens { get; set; } = 10000;

    /// <summary>Price per portrait image in US dollars, by quality. Rounded up from published estimates for
    /// gpt-image-2.6-flare (about $0.025 low, $0.043 medium, $0.053 high at 1024 × 1024), so the spending guards stop early rather than late.</summary>
    public decimal ImageLowUsd { get; set; } = 0.03m;
    public decimal ImageMediumUsd { get; set; } = 0.05m;
    public decimal ImageHighUsd { get; set; } = 0.06m;

    /// <summary>Extra price per reference picture sent with a drawing, in US dollars. A 1024 × 1024 input picture is
    /// about 1,024 image input tokens at $8 per million (Dec 2026), so about $0.008; rounded up.</summary>
    public decimal ImageReferenceUsd { get; set; } = 0.009m;

    /// <summary>What the drawing models can do and their token prices. Empty means <see cref="ImageModelFacts.Defaults"/>.</summary>
    public List<ImageModelFacts> ImageModels { get; set; } = [];

    /// <summary>The facts for the drawing model in use, or null for a model the app doesn't know.</summary>
    public ImageModelFacts? ImageFacts => FactsFor(ImageModel);

    public ImageModelFacts? FactsFor(string model) => (ImageModels.Count > 0 ? ImageModels : ImageModelFacts.Defaults)
        .Where(f => f.Prefix.Length > 0 && model.StartsWith(f.Prefix, StringComparison.OrdinalIgnoreCase))
        .MaxBy(f => f.Prefix.Length);

    public int TimeoutSeconds { get; set; } = 180;

    /// <summary>How many more times a call is tried after a short-lived error (busy, server error, time-out).
    /// Refused calls are not charged by the provider; timed-out ones may be, and are recorded. 0 turns retries off.</summary>
    public int Retries { get; set; } = 3;

    /// <summary>Seconds to wait before each retry; the last value is used again if there are more retries. Empty
    /// means <see cref="DefaultRetryDelaysSeconds"/> (kept out of the property, because configuration binding adds
    /// to an array's starting values instead of replacing them).</summary>
    public int[] RetryDelaysSeconds { get; set; } = [];

    public static readonly int[] DefaultRetryDelaysSeconds = [2, 8, 30];

    /// <summary>The longest wait before a retry, also when the service asks for a longer one (Retry-After).</summary>
    public int MaxRetryWaitSeconds { get; set; } = 60;

    /// <summary>The wait before retry number <paramref name="retry"/> (1 = first), honouring the service's own
    /// Retry-After when it sends one, and never longer than <see cref="MaxRetryWaitSeconds"/>.</summary>
    public TimeSpan RetryDelay(int retry, TimeSpan? retryAfter)
    {
        var delays = RetryDelaysSeconds.Length == 0 ? DefaultRetryDelaysSeconds : RetryDelaysSeconds;
        var seconds = delays[Math.Clamp(retry, 1, delays.Length) - 1];
        var wait = retryAfter ?? TimeSpan.FromSeconds(seconds);
        var max = TimeSpan.FromSeconds(Math.Max(0, MaxRetryWaitSeconds));
        return wait < TimeSpan.Zero ? TimeSpan.Zero : wait > max ? max : wait;
    }
}
