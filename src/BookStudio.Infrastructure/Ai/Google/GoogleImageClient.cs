using System.Net.Http.Json;
using System.Text.Json.Nodes;
using BookStudio.Core.Ai;
using BookStudio.Infrastructure.Imaging;
using ImageResult = BookStudio.Core.Ai.ImageResult;

namespace BookStudio.Infrastructure.Ai.Google;

/// <summary>Draws pictures with Google's Nano Banana models over the Gemini API (Phase 59), for books whose
/// <see cref="Core.Books.Book.DrawingService"/> is <see cref="DrawingServices.Google"/>. The key is never logged.</summary>
public sealed class GoogleImageClient(HttpClient http, AiServiceCache service) : IImageModel
{
    /// <summary>The picture shapes Google draws that the books use, as width to height.</summary>
    private static readonly (string Name, double Aspect)[] Shapes =
        [("1:1", 1), ("2:3", 2 / 3d), ("3:2", 3 / 2d), ("3:4", 3 / 4d), ("4:3", 4 / 3d), ("4:5", 4 / 5d), ("5:4", 5 / 4d), ("9:16", 9 / 16d), ("16:9", 16 / 9d)];

    /// <summary>Google's reasons for no picture that are about what the request shows.</summary>
    private static readonly string[] SafetyReasons = ["SAFETY", "IMAGE_SAFETY", "PROHIBITED_CONTENT", "IMAGE_PROHIBITED_CONTENT", "BLOCKLIST", "SPII", "RECITATION", "IMAGE_RECITATION"];

    private GoogleOptions Settings => service.Current.Google;

    public string Provider => "google";

    public string Model => Settings.ImageModel;

    public ImageCapabilities Capabilities => new(true, Settings.MaxReferences, false, 2048);

    public decimal EstimateCostUsd(ImageRequest request) =>
        ((Size(request) == "2K" ? Settings.Image2KTokens : Settings.Image1KTokens) * Settings.ImageOutputUsdPerMillion
            + (request.ReferenceCount * Settings.ReferenceTokens + request.Prompt.Length / 3 + 50) * Settings.InputUsdPerMillion
            + Settings.ThinkingTokens * Settings.TextOutputUsdPerMillion) / 1_000_000m;

    public async Task<ImageResult> GenerateAsync(ImageRequest request, CancellationToken cancellationToken = default)
    {
        var settings = Settings;
        if (!settings.HasKey)
        {
            throw new AiServiceException("No Google AI Studio key is set. Add it in Settings, under AI service.");
        }

        if (request.ReferenceCount > settings.MaxReferences)
        {
            throw new AiServiceException($"The drawing model {settings.ImageModel} takes at most {settings.MaxReferences} reference pictures, and this drawing needs {request.ReferenceCount}.");
        }

        var parts = new JsonArray(new JsonObject { ["text"] = request.Prompt });
        foreach (var png in request.References ?? [])
        {
            parts.Add(new JsonObject { ["inlineData"] = new JsonObject { ["mimeType"] = "image/png", ["data"] = Convert.ToBase64String(png) } });
        }

        var body = new JsonObject
        {
            ["contents"] = new JsonArray(new JsonObject { ["role"] = "user", ["parts"] = parts }),
            ["generationConfig"] = new JsonObject
            {
                ["responseModalities"] = new JsonArray("IMAGE"),
                ["imageConfig"] = new JsonObject { ["aspectRatio"] = Shape(request.Width, request.Height), ["imageSize"] = Size(request) },
            },
        };
        var (json, timedOut) = await new AiHttp(http, service.Current.OpenAi, "Google", settings.BaseUrl, m => m.Headers.Add("x-goog-api-key", settings.ApiKey))
            .SendAsync(() => JsonContent.Create(body), HttpMethod.Post, $"models/{Uri.EscapeDataString(settings.ImageModel)}:generateContent", cancellationToken);

        var candidate = (json["candidates"] as JsonArray)?.FirstOrDefault();
        var usage = Usage(json["usageMetadata"], request, timedOut);

        // The model may also send the tries it made while thinking; the finished picture is the last one that isn't a thought.
        var picture = (candidate?["content"]?["parts"] as JsonArray ?? [])
            .LastOrDefault(p => p?["inlineData"]?["data"] is not null && (bool?)p["thought"] != true);
        if (picture is null)
        {
            throw NoPicture(json, candidate, timedOut);
        }

        return new ImageResult(Png(Convert.FromBase64String((string)picture["inlineData"]!["data"]!)), settings.ImageModel, null, usage);
    }

    /// <summary>Google answered without a picture, and may have charged for reading the request.</summary>
    private AiServiceException NoPicture(JsonNode json, JsonNode? candidate, int timedOut)
    {
        var reason = (string?)json["promptFeedback"]?["blockReason"] ?? (string?)candidate?["finishReason"] ?? "";
        var said = (string?)candidate?["finishMessage"] ?? (string?)json["promptFeedback"]?["blockReasonMessage"];
        var refused = SafetyReasons.Contains(reason);
        return new AiServiceException(
            (refused ? $"Google's safety system refused this picture ({reason})." : $"Google sent no picture{(reason.Length == 0 ? "" : $" ({reason})")}.")
            + (string.IsNullOrWhiteSpace(said) ? "" : " " + AiHttp.Truncate(said, 300)))
        {
            SafetyRefused = refused,
            Status = 200,
            TimedOutCalls = timedOut,
            ChargedUsd = TokenCost(json["usageMetadata"]),
        };
    }

    /// <summary>The smallest of Google's sizes that has at least the pixels asked for, so print sharpness never drops.</summary>
    internal static string Size(ImageRequest request) => (long)request.Width * request.Height <= 1024 * 1024 ? "1K" : "2K";

    /// <summary>The nearest of Google's shapes.</summary>
    internal static string Shape(int width, int height) =>
        Shapes.MinBy(s => Math.Abs(Math.Log(width / (double)height / s.Aspect))).Name;

    /// <summary>Google may answer with a JPEG. The app keeps PNG everywhere, because checks and reference pictures are sent as PNG.</summary>
    private static byte[] Png(byte[] image)
    {
        if (image.AsSpan().StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47]))
        {
            return image;
        }

        try
        {
            var decoded = StbImageSharp.ImageResult.FromMemory(image, StbImageSharp.ColorComponents.RedGreenBlue);
            return PngWriter.WriteRgb(decoded.Width, decoded.Height, decoded.Data, 72);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IndexOutOfRangeException)
        {
            throw new AiServiceException("Google's picture could not be opened.", ex);
        }
    }

    /// <summary>The real cost from the token counts Google sends back; the list price when it sends none.</summary>
    private AiUsage Usage(JsonNode? usage, ImageRequest request, int timedOut)
    {
        var usd = TokenCost(usage);
        return new AiUsage(Count(usage, "promptTokenCount"), Count(usage, "candidatesTokenCount") + Count(usage, "thoughtsTokenCount"), 1,
            usd > 0 && Count(usage, "candidatesTokenCount") > 0 ? usd : EstimateCostUsd(request), timedOut);
    }

    private decimal TokenCost(JsonNode? usage)
    {
        var output = Count(usage, "candidatesTokenCount");
        // Without the split, all output counts as picture: the dearer of the two.
        var text = (usage?["candidatesTokensDetails"] as JsonArray ?? []).Where(d => (string?)d?["modality"] == "TEXT").Sum(d => Count(d, "tokenCount"));
        text = Math.Clamp(text, 0, output);
        return (Count(usage, "promptTokenCount") * Settings.InputUsdPerMillion
            + (text + Count(usage, "thoughtsTokenCount")) * Settings.TextOutputUsdPerMillion
            + (output - text) * Settings.ImageOutputUsdPerMillion) / 1_000_000m;
    }

    private static int Count(JsonNode? node, string name) => node?[name]?.GetValue<int>() ?? 0;
}
