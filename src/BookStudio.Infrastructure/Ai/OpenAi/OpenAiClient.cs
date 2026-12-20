using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using BookStudio.Core.Ai;

namespace BookStudio.Infrastructure.Ai.OpenAi;

/// <summary>Text, image and vision calls to OpenAI, or to any service with the same API.
/// Used when the AI service in Settings (or <c>Ai:Provider</c> on the server) is "OpenAi". The key is never logged.</summary>
public sealed class OpenAiClient(HttpClient http, AiServiceCache service) : ITextModel, IImageModel, IVisionModel
{
    private OpenAiOptions Settings => service.Current.OpenAi;

    public string Provider => "openai";

    /// <summary>The text model's name (the image and vision model names are in the results).</summary>
    public string Model => Settings.TextModel;

    string IImageModel.Model => Settings.ImageModel;
    string IVisionModel.Model => Settings.VisionModel;

    public decimal EstimateCostUsd(TextRequest request) =>
        TokenCost(request.Prompt.Length / 3 + 50, request.MaxOutputTokens);

    public decimal EstimateCostUsd(ImageRequest request) => request.Quality switch
    {
        ImageQuality.Low => Settings.ImageLowUsd,
        ImageQuality.High => Settings.ImageHighUsd,
        _ => Settings.ImageMediumUsd,
    };

    public decimal EstimateCostUsd(VisionRequest request) =>
        TokenCost(request.Question.Length / 3 + 1200, 400);

    public async Task<TextResult> CompleteAsync(TextRequest request, CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["model"] = Settings.TextModel,
            ["max_completion_tokens"] = request.MaxOutputTokens,
            ["messages"] = new JsonArray(new JsonObject { ["role"] = "user", ["content"] = request.Prompt }),
        };
        if (request.Json)
        {
            body["response_format"] = new JsonObject { ["type"] = "json_object" };
        }

        var json = await PostAsync("chat/completions", body, cancellationToken);
        var text = json["choices"]?[0]?["message"]?["content"]?.GetValue<string>() ?? "";
        return new TextResult(text, Settings.TextModel, ChatUsage(json));
    }

    public async Task<ImageResult> GenerateAsync(ImageRequest request, CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["model"] = Settings.ImageModel,
            ["prompt"] = request.Prompt,
            ["n"] = 1,
            ["size"] = ImageSize(request.Width, request.Height),
            ["quality"] = request.Quality.ToString().ToLowerInvariant(),
        };
        var json = await PostAsync("images/generations", body, cancellationToken);
        var b64 = json["data"]?[0]?["b64_json"]?.GetValue<string>()
            ?? throw new AiServiceException("The image service returned no image.");
        return new ImageResult(Convert.FromBase64String(b64), Settings.ImageModel, request.Seed,
            new AiUsage(0, 0, 1, EstimateCostUsd(request)));
    }

    public async Task<VisionResult> ReviewAsync(VisionRequest request, CancellationToken cancellationToken = default)
    {
        var prompt = request.Question + "\nAnswer as JSON: {\"passed\": true or false, \"notes\": \"short reason\"}.";
        var body = new JsonObject
        {
            ["model"] = Settings.VisionModel,
            ["max_completion_tokens"] = 400,
            ["response_format"] = new JsonObject { ["type"] = "json_object" },
            ["messages"] = new JsonArray(new JsonObject
            {
                ["role"] = "user",
                ["content"] = new JsonArray(
                    new JsonObject { ["type"] = "text", ["text"] = prompt },
                    new JsonObject
                    {
                        ["type"] = "image_url",
                        ["image_url"] = new JsonObject { ["url"] = "data:image/png;base64," + Convert.ToBase64String(request.Png) },
                    }),
            }),
        };
        var json = await PostAsync("chat/completions", body, cancellationToken);
        var text = json["choices"]?[0]?["message"]?["content"]?.GetValue<string>() ?? "{}";
        var passed = false;
        var notes = text;
        try
        {
            var answer = JsonNode.Parse(text);
            passed = answer?["passed"]?.GetValue<bool>() ?? false;
            notes = answer?["notes"]?.GetValue<string>() ?? "";
        }
        catch (JsonException)
        {
            // Not JSON: treat as failed and keep the text as the reason.
        }

        return new VisionResult(passed, notes, Settings.VisionModel, ChatUsage(json));
    }

    /// <summary>The nearest size the image API accepts: portrait, landscape or square.</summary>
    internal static string ImageSize(int width, int height) =>
        height > width * 1.15 ? "1024x1536" : width > height * 1.15 ? "1536x1024" : "1024x1024";

    private AiUsage ChatUsage(JsonNode json)
    {
        var input = json["usage"]?["prompt_tokens"]?.GetValue<int>() ?? 0;
        var output = json["usage"]?["completion_tokens"]?.GetValue<int>() ?? 0;
        return new AiUsage(input, output, 0, TokenCost(input, output));
    }

    private decimal TokenCost(int input, int output) =>
        (input * Settings.TextInputUsdPerMillion + output * Settings.TextOutputUsdPerMillion) / 1_000_000m;

    /// <summary>The model names the saved key can use, from the service's free model list, sorted.</summary>
    public async Task<List<string>> ListModelsAsync(CancellationToken cancellationToken = default)
    {
        var json = await SendAsync(HttpMethod.Get, "models", null, cancellationToken);
        return (json["data"]?.AsArray() ?? [])
            .Select(m => m?["id"]?.GetValue<string>())
            .OfType<string>()
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Splits a model list into likely text models and likely drawing models, for the Settings pickers.</summary>
    public static (List<string> Text, List<string> Image) SplitModels(IEnumerable<string> ids)
    {
        string[] notText = ["image", "dall-e", "tts", "whisper", "transcribe", "embedding", "moderation", "realtime", "audio", "search", "sora", "davinci", "babbage", "codex"];
        var list = ids.ToList();
        var image = list.Where(id => id.Contains("image", StringComparison.OrdinalIgnoreCase) || id.StartsWith("dall-e", StringComparison.OrdinalIgnoreCase)).ToList();
        var text = list.Where(id => id.StartsWith("gpt", StringComparison.OrdinalIgnoreCase) || id.StartsWith('o'))
            .Where(id => !notText.Any(n => id.Contains(n, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        return (text, image);
    }

    private Task<JsonNode> PostAsync(string path, JsonObject body, CancellationToken cancellationToken) =>
        SendAsync(HttpMethod.Post, path, body, cancellationToken);

    private async Task<JsonNode> SendAsync(HttpMethod method, string path, JsonObject? body, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(Settings.ApiKey))
        {
            throw new AiServiceException("No AI key is set. Add it in Settings, under AI service.");
        }

        using var message = new HttpRequestMessage(method, new Uri(new Uri(Settings.BaseUrl), path))
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Settings.ApiKey);
        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(message, cancellationToken);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AiServiceException($"The AI service took longer than {Settings.TimeoutSeconds} seconds to answer ({path}).", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new AiServiceException($"Could not reach the AI service at {Settings.BaseUrl}: {ex.Message}", ex);
        }

        using (response)
        {
            var text = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                // The body holds the provider's error message; it never contains our key.
                throw new AiServiceException($"The AI service answered {(int)response.StatusCode} for {path}: {ErrorMessage(text)}");
            }

            try
            {
                return JsonNode.Parse(text) ?? throw new AiServiceException("The AI service returned an empty answer.");
            }
            catch (JsonException ex)
            {
                throw new AiServiceException($"The AI service's answer could not be read: {Truncate(text, 200)}", ex);
            }
        }
    }

    /// <summary>The provider's own error message when the body is OpenAI-style JSON, otherwise the start of the body.</summary>
    internal static string ErrorMessage(string body)
    {
        try
        {
            if (JsonNode.Parse(body)?["error"]?["message"]?.GetValue<string>() is { Length: > 0 } message)
            {
                return Truncate(message, 400);
            }
        }
        catch (JsonException)
        {
            // Not JSON: fall through to the raw text.
        }

        return Truncate(body, 400);
    }

    private static string Truncate(string text, int length) => text.Length <= length ? text : text[..length] + "…";
}
