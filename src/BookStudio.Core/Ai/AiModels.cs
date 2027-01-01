namespace BookStudio.Core.Ai;

/// <summary>What a paid AI call used and cost, as the provider reports it (or as estimated from list prices).</summary>
/// <param name="TimedOutCalls">Earlier tries of the same call that got no answer in time. The provider may have charged
/// for them, and their cost is not in <paramref name="CostUsd"/>.</param>
public sealed record AiUsage(int InputTokens = 0, int OutputTokens = 0, int Images = 0, decimal CostUsd = 0m, int TimedOutCalls = 0);

/// <summary>A request to a text model.</summary>
/// <param name="PromptKey">The stored prompt template this came from, such as "colouring.page-list".</param>
/// <param name="Prompt">The full prompt, already filled in.</param>
/// <param name="Variables">The values filled into the template. Fakes use them to give sensible answers.</param>
/// <param name="Json">Ask for a JSON object back.</param>
/// <param name="MaxOutputTokens">Upper limit on the answer's length.</param>
/// <param name="System">Standing instructions sent as a separate system message. Null sends none.</param>
/// <param name="Temperature">How free the model is. Null leaves the provider's default.</param>
/// <param name="JsonSchema">The prompt's stored answer format, sent along when the service can follow it exactly.</param>
public sealed record TextRequest(
    string PromptKey,
    string Prompt,
    IReadOnlyDictionary<string, string> Variables,
    bool Json = true,
    int MaxOutputTokens = 4000,
    string? System = null,
    decimal? Temperature = null,
    string? JsonSchema = null)
{
    /// <summary>Let the model search the web before it answers. The pages it saw come back in <see cref="TextResult.Sources"/>.</summary>
    public bool WebSearch { get; init; }
}

/// <param name="CutOff">The answer stopped because it reached <see cref="TextRequest.MaxOutputTokens"/> (some models
/// spend part of that limit thinking before they write), so it is unfinished.</param>
public sealed record TextResult(string Text, string Model, AiUsage Usage, bool CutOff = false)
{
    /// <summary>The web pages the model saw, after a <see cref="TextRequest.WebSearch"/>.</summary>
    public IReadOnlyList<string> Sources { get; init; } = [];
}

public enum ImageQuality
{
    Low,
    Medium,
    High,
}

/// <summary>A request to an image model. <paramref name="References"/> are pictures (PNG) the model is shown with the
/// prompt, such as a character's approved reference pictures; null or empty draws from the words alone.</summary>
public sealed record ImageRequest(
    string PromptKey,
    string Prompt,
    int Width,
    int Height,
    ImageQuality Quality = ImageQuality.Medium,
    long? Seed = null,
    IReadOnlyList<byte[]>? References = null)
{
    /// <summary>The number of reference pictures sent with the prompt (approved character pictures).</summary>
    public int ReferenceCount => References?.Count ?? 0;

    /// <summary>Another model than the one in Settings, for this picture only. Null uses the one in Settings.</summary>
    public string? Model { get; init; }

    /// <summary>Who draws this picture (see <see cref="DrawingServices"/>). Null is the one the book has.</summary>
    public string? Service { get; init; }
}

/// <summary>A generated image as PNG bytes.</summary>
public sealed record ImageResult(byte[] Png, string Model, long? Seed, AiUsage Usage)
{
    /// <summary>How long the drawing took, waits and retries included. Filled in by the gateway.</summary>
    public double Seconds { get; init; }
}

/// <summary>A question about an image, such as "Is this pure black line art for young children?".</summary>
/// <param name="Png">The picture to judge. It is always the first one sent.</param>
/// <param name="References">Approved pictures to compare it with, sent after it. Null sends none.</param>
/// <param name="Issues">The kinds of fault the answer may name. Null asks for none.</param>
public sealed record VisionRequest(string PromptKey, string Question, byte[] Png, IReadOnlyList<byte[]>? References = null, IReadOnlyList<string>? Issues = null)
{
    /// <summary>Upper limit on the answer, thinking included. The default is a usual answer, for estimates; the gateway
    /// gives a real call more room.</summary>
    public int MaxOutputTokens { get; init; } = 400;
}

/// <summary>The vision model's answer: whether the image passes, with its reasons.</summary>
/// <param name="Issues">Which kinds of fault it found, from the request's list.</param>
public sealed record VisionResult(bool Passed, string Notes, string Model, AiUsage Usage, IReadOnlyList<string>? Issues = null)
{
    /// <summary>False when the model sent no usable answer. That says nothing about the picture.</summary>
    public bool Answered { get; init; } = true;
}

/// <summary>Writes text: ideas, page lists, stories, listings. Real clients live in Infrastructure; tests use fakes.</summary>
public interface ITextModel
{
    string Provider { get; }
    string Model { get; }

    /// <summary>The most this request could cost, from list prices, checked against the spending guards first.</summary>
    decimal EstimateCostUsd(TextRequest request);

    Task<TextResult> CompleteAsync(TextRequest request, CancellationToken cancellationToken = default);
}

/// <summary>Draws images: line art, illustrations, covers.</summary>
public interface IImageModel
{
    string Provider { get; }
    string Model { get; }

    /// <summary>What the model in use can do.</summary>
    ImageCapabilities Capabilities => ImageCapabilities.Unknown;

    decimal EstimateCostUsd(ImageRequest request);

    Task<ImageResult> GenerateAsync(ImageRequest request, CancellationToken cancellationToken = default);

    /// <summary>The share of the usual price that a picture costs when it may take up to a day. 1 means the service
    /// has no such offer.</summary>
    decimal OvernightPriceShare => 1m;

    /// <summary>Orders a picture at that price and gives back the service's id for the order.</summary>
    Task<string> OrderAsync(ImageRequest request, CancellationToken cancellationToken = default) =>
        throw new AiServiceException("This drawing service has no half-price pictures.");

    /// <summary>How an order is doing, and the service's reason when it was refused.</summary>
    Task<ImageOrderCheck> CheckOrderAsync(string orderId, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ImageOrderCheck(PictureOrderState.Refused, "This drawing service doesn't know the order."));

    /// <summary>The picture of an order that is ready, at what it really cost. Can be called again for the same order.</summary>
    Task<ImageResult> CollectAsync(string orderId, ImageRequest request, CancellationToken cancellationToken = default) =>
        throw new AiServiceException("This drawing service has no half-price pictures.");
}

/// <summary>The answer to <see cref="IImageModel.CheckOrderAsync"/>.</summary>
public sealed record ImageOrderCheck(PictureOrderState State, string? Problem = null);

/// <summary>Looks at an image and answers a check question.</summary>
public interface IVisionModel
{
    string Provider { get; }
    string Model { get; }

    decimal EstimateCostUsd(VisionRequest request);

    Task<VisionResult> ReviewAsync(VisionRequest request, CancellationToken cancellationToken = default);
}
