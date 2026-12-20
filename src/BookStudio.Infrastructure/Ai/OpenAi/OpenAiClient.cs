using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using BookStudio.Core.Ai;
using Microsoft.Extensions.Options;

namespace BookStudio.Infrastructure.Ai.OpenAi;

/// <summary>Text, image and vision calls to OpenAI, or to any service with the same API.
/// Used when <c>Ai:Provider</c> is "OpenAi" and <c>Ai:OpenAi:ApiKey</c> is set. The key is never logged.</summary>
public sealed class OpenAiClient(HttpClient http, IOptions<AiOptions> options) : ITextModel, IImageModel, IVisionModel
{
    private OpenAiOptions Settings => options.Value.OpenAi;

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
            ?? throw new InvalidOperationException("The image service returned no image.");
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

    private async Task<JsonNode> PostAsync(string path, JsonObject body, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(Settings.ApiKey))
        {
            throw new InvalidOperationException("Ai:OpenAi:ApiKey is not set. Add Ai__OpenAi__ApiKey to the server's env file.");
        }

        using var message = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(Settings.BaseUrl), path))
        {
            Content = JsonContent.Create(body),
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Settings.ApiKey);
        using var response = await http.SendAsync(message, cancellationToken);
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            // The body holds the provider's error message; it never contains our key.
            throw new HttpRequestException($"AI service answered {(int)response.StatusCode}: {Truncate(text, 500)}");
        }

        return JsonNode.Parse(text) ?? throw new InvalidOperationException("The AI service returned an empty answer.");
    }

    private static string Truncate(string text, int length) => text.Length <= length ? text : text[..length] + "…";
}
