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
        TokenCost((request.Prompt.Length + (request.JsonSchema?.Length ?? 0)) / 3 + 50 + (request.WebSearch ? Settings.WebSearchesPerCall * Settings.WebSearchTokens : 0), request.MaxOutputTokens)
        + (request.WebSearch ? Settings.WebSearchesPerCall * Settings.WebSearchUsd : 0);

    public ImageCapabilities Capabilities => Settings.ImageFacts?.Capabilities ?? ImageCapabilities.Unknown;

    public decimal EstimateCostUsd(ImageRequest request) => request.Quality switch
    {
        ImageQuality.Low => Settings.ImageLowUsd,
        ImageQuality.High => Settings.ImageHighUsd,
        _ => Settings.ImageMediumUsd,
    } * SizeFactor(request.Width, request.Height) + request.ReferenceCount * Settings.ImageReferenceUsd;

    /// <summary>The prices in Settings are for the standard sizes. A bigger picture costs more, about with the
    /// square root of its pixels (2048 × 2048 is listed at twice the price of 1024 × 1024).</summary>
    internal static decimal SizeFactor(int width, int height)
    {
        var pixels = (double)width * height;
        return pixels <= 1024 * 1536 ? 1m : (decimal)Math.Sqrt(pixels / (1024 * 1024));
    }

    public decimal EstimateCostUsd(VisionRequest request) =>
        TokenCost(request.Question.Length / 3 + 1200 * (1 + (request.References?.Count ?? 0)), request.MaxOutputTokens);

    public async Task<TextResult> CompleteAsync(TextRequest request, CancellationToken cancellationToken = default)
    {
        if (request.WebSearch)
        {
            return await SearchAsync(request, cancellationToken);
        }

        var body = new JsonObject
        {
            ["model"] = Settings.TextModel,
            ["max_completion_tokens"] = request.MaxOutputTokens,
            ["messages"] = string.IsNullOrWhiteSpace(request.System)
                ? new JsonArray(new JsonObject { ["role"] = "user", ["content"] = request.Prompt })
                : new JsonArray(
                    new JsonObject { ["role"] = "system", ["content"] = request.System },
                    new JsonObject { ["role"] = "user", ["content"] = request.Prompt }),
        };
        if (request.Temperature is { } temperature)
        {
            body["temperature"] = temperature;
        }

        // The prompt's own answer format is sent when the service can follow it exactly; otherwise only "JSON" is asked
        // for, as before. Either way the answer is checked again before it is used.
        var serviceAndModel = $"{Settings.BaseUrl}|{Settings.TextModel}";
        var exact = request.Json && !service.NoExactFormat.ContainsKey(serviceAndModel) ? StrictSchema.From(request.JsonSchema) : null;
        if (request.Json)
        {
            body["response_format"] = exact is null ? AnyJson() : new JsonObject
            {
                ["type"] = "json_schema",
                ["json_schema"] = new JsonObject { ["name"] = "answer", ["strict"] = true, ["schema"] = exact },
            };
        }

        JsonNode json;
        int timedOut;
        try
        {
            (json, timedOut) = await PostAsync("chat/completions", body, cancellationToken);
        }
        catch (AiServiceException ex) when (exact is not null && ex.FormatRefused)
        {
            // Refused before any work was done, so nothing was charged for it.
            service.NoExactFormat[serviceAndModel] = true;
            body["response_format"] = AnyJson();
            (json, timedOut) = await PostAsync("chat/completions", body, cancellationToken);
            timedOut += ex.TimedOutCalls;
        }

        var choice = json["choices"]?[0];
        var text = choice?["message"]?["content"]?.GetValue<string>() ?? "";
        var cutOff = choice?["finish_reason"]?.GetValue<string>() == "length";
        return new TextResult(text, Settings.TextModel, ChatUsage(json, timedOut), cutOff);
    }

    /// <summary>A text call that may search the web first: only the newer "responses" endpoint can. The pages the model
    /// saw are asked for, so the caller can refuse a source the model made up.</summary>
    private async Task<TextResult> SearchAsync(TextRequest request, CancellationToken cancellationToken)
    {
        var body = new JsonObject
        {
            ["model"] = Settings.TextModel,
            ["input"] = request.Prompt,
            ["max_output_tokens"] = request.MaxOutputTokens,
            ["tools"] = new JsonArray(new JsonObject { ["type"] = "web_search" }),
            ["tool_choice"] = "required",
            ["max_tool_calls"] = Settings.WebSearchesPerCall,
            ["include"] = new JsonArray("web_search_call.action.sources"),
        };
        if (!string.IsNullOrWhiteSpace(request.System))
        {
            body["instructions"] = request.System;
        }

        if (request.Temperature is { } temperature)
        {
            body["temperature"] = temperature;
        }

        var exact = request.Json ? StrictSchema.From(request.JsonSchema) : null;
        if (exact is not null)
        {
            body["text"] = new JsonObject
            {
                ["format"] = new JsonObject { ["type"] = "json_schema", ["name"] = "answer", ["strict"] = true, ["schema"] = exact },
            };
        }

        JsonNode json;
        int timedOut;
        try
        {
            (json, timedOut) = await PostAsync("responses", body, cancellationToken);
        }
        catch (AiServiceException ex) when (exact is not null && ex.FormatRefused)
        {
            // The prompt asks for JSON too, and the answer is checked before it is used.
            body.Remove("text");
            (json, timedOut) = await PostAsync("responses", body, cancellationToken);
            timedOut += ex.TimedOutCalls;
        }

        var output = (json["output"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        var searches = output.Where(o => (string?)o["type"] == "web_search_call").ToList();
        var parts = output.Where(o => (string?)o["type"] == "message").SelectMany(o => o["content"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        var sources = searches.SelectMany(s => (s["action"]?["sources"] as JsonArray ?? []).Select(x => x?["url"]).Append(s["action"]?["url"]))
            .Concat(parts.SelectMany(p => p["annotations"] as JsonArray ?? []).Select(a => a?["url"]))
            .Select(u => u is JsonValue v && v.TryGetValue<string>(out var url) ? url : "").Where(u => u.Length > 0).Distinct().ToList();
        var input = json["usage"]?["input_tokens"]?.GetValue<int>() ?? 0;
        var answer = json["usage"]?["output_tokens"]?.GetValue<int>() ?? 0;

        // Every search step is counted, also opening a page: the record may be a little high, never low.
        return new TextResult(
            string.Concat(parts.Where(p => (string?)p["type"] == "output_text").Select(p => (string?)p["text"])),
            Settings.TextModel,
            new AiUsage(input, answer, 0, TokenCost(input, answer) + searches.Count * Settings.WebSearchUsd, timedOut),
            (string?)json["incomplete_details"]?["reason"] == "max_output_tokens") { Sources = sources };
    }

    private static JsonObject AnyJson() => new() { ["type"] = "json_object" };

    /// <summary>OpenAI's Batch API: half the price, answered within 24 hours. Other services with the same API may not have it.</summary>
    public decimal OvernightPriceShare =>
        Uri.TryCreate(Settings.BaseUrl, UriKind.Absolute, out var address) && address.Host.Equals("api.openai.com", StringComparison.OrdinalIgnoreCase) ? 0.5m : 1m;

    /// <summary>One batch for each picture, so every page can be followed, collected and paid for on its own.</summary>
    public async Task<string> OrderAsync(ImageRequest request, CancellationToken cancellationToken = default)
    {
        var (path, body) = Drawing(request);
        var line = new JsonObject { ["custom_id"] = "picture", ["method"] = "POST", ["url"] = "/v1/" + path, ["body"] = body }.ToJsonString();
        var (file, _) = await SendAsync(() => new MultipartFormDataContent
        {
            { new StringContent("batch"), "purpose" },
            { new StringContent(line), "file", "picture.jsonl" },
        }, HttpMethod.Post, "files", cancellationToken);
        var (batch, _) = await PostAsync("batches", new JsonObject
        {
            ["input_file_id"] = (string?)file["id"],
            ["endpoint"] = "/v1/" + path,
            ["completion_window"] = "24h",
        }, cancellationToken);
        return (string?)batch["id"] ?? throw new AiServiceException("The AI service gave no number for the picture order.");
    }

    public async Task<ImageOrderCheck> CheckOrderAsync(string orderId, CancellationToken cancellationToken = default)
    {
        var (batch, _) = await SendAsync(HttpMethod.Get, "batches/" + orderId, null, cancellationToken);
        var status = (string?)batch["status"];
        if (status is not ("completed" or "failed" or "expired" or "cancelled"))
        {
            return new ImageOrderCheck(PictureOrderState.Waiting);
        }

        if (batch["output_file_id"] is not null)
        {
            return new ImageOrderCheck(PictureOrderState.Ready);
        }

        var problem = (string?)batch["errors"]?["data"]?[0]?["message"];
        if (problem is null && (string?)batch["error_file_id"] is { } errors)
        {
            var (answer, _) = await SendAsync(HttpMethod.Get, $"files/{errors}/content", null, cancellationToken);
            problem = (string?)answer["response"]?["body"]?["error"]?["message"] ?? (string?)answer["error"]?["message"];
        }

        return new ImageOrderCheck(PictureOrderState.Refused, Truncate(problem ?? (status == "expired" ? "it was not drawn within 24 hours" : $"the order {status}"), 300));
    }

    public async Task<ImageResult> CollectAsync(string orderId, ImageRequest request, CancellationToken cancellationToken = default)
    {
        var (batch, _) = await SendAsync(HttpMethod.Get, "batches/" + orderId, null, cancellationToken);
        var (answer, _) = await SendAsync(HttpMethod.Get, $"files/{(string?)batch["output_file_id"]}/content", null, cancellationToken);
        var json = answer["response"]?["body"] ?? throw new AiServiceException("The half-price picture order came back empty.");
        var picture = Picture(json, request, 0);
        return picture with { Usage = picture.Usage with { CostUsd = picture.Usage.CostUsd * OvernightPriceShare } };
    }

    public async Task<ImageResult> GenerateAsync(ImageRequest request, CancellationToken cancellationToken = default)
    {
        var (path, body) = Drawing(request);
        var (json, timedOut) = await PostAsync(path, body, cancellationToken);
        return Picture(json, request, timedOut);
    }

    private ImageResult Picture(JsonNode json, ImageRequest request, int timedOut)
    {
        var b64 = json["data"]?[0]?["b64_json"]?.GetValue<string>()
            ?? throw new AiServiceException("The image service returned no image.");
        return new ImageResult(Convert.FromBase64String(b64), request.Model ?? Settings.ImageModel, request.Seed, ImageUsage(json, request, timedOut));
    }

    /// <summary>Where a drawing is asked for, and the request itself.</summary>
    private (string Path, JsonObject Body) Drawing(ImageRequest request)
    {
        var model = request.Model ?? Settings.ImageModel;
        var capabilities = Settings.FactsFor(model)?.Capabilities ?? ImageCapabilities.Unknown;
        var body = new JsonObject
        {
            ["model"] = model,
            ["prompt"] = request.Prompt,
            ["n"] = 1,
            ["size"] = ImageSize(request.Width, request.Height, capabilities),
            ["quality"] = request.Quality.ToString().ToLowerInvariant(),
        };

        // With reference pictures the edit endpoint is used: it takes up to 16 input pictures with the prompt.
        // Without them the request is exactly as before.
        if (request.ReferenceCount > capabilities.MaxReferences)
        {
            // Sending fewer without a word would only look like character consistency.
            throw new AiServiceException(capabilities.MaxReferences == 0
                ? $"The drawing model {model} can't use reference pictures. Choose another drawing model in Settings → AI service."
                : $"The drawing model {model} takes at most {capabilities.MaxReferences} reference pictures, and this drawing needs {request.ReferenceCount}.");
        }

        var path = "images/generations";
        if (request.ReferenceCount > 0)
        {
            var images = new JsonArray();
            foreach (var png in request.References!)
            {
                images.Add(new JsonObject { ["image_url"] = "data:image/png;base64," + Convert.ToBase64String(png) });
            }

            body["images"] = images;
            path = "images/edits";
        }

        return (path, body);
    }

    public async Task<VisionResult> ReviewAsync(VisionRequest request, CancellationToken cancellationToken = default)
    {
        var prompt = request.Question + (request.Issues is { Count: > 0 } kinds
            ? $"\nAnswer as JSON: {{\"passed\": true or false, \"notes\": \"short reason\", \"issues\": [the kinds of fault, only from: {string.Join(", ", kinds)}]}}."
            : "\nAnswer as JSON: {\"passed\": true or false, \"notes\": \"short reason\"}.");
        var content = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = prompt });
        foreach (var picture in (request.References ?? []).Prepend(request.Png))
        {
            content.Add(new JsonObject
            {
                ["type"] = "image_url",
                ["image_url"] = new JsonObject { ["url"] = "data:image/png;base64," + Convert.ToBase64String(picture) },
            });
        }

        var body = new JsonObject
        {
            ["model"] = Settings.VisionModel,
            ["max_completion_tokens"] = request.MaxOutputTokens,
            ["response_format"] = new JsonObject { ["type"] = "json_object" },
            ["messages"] = new JsonArray(new JsonObject
            {
                ["role"] = "user",
                ["content"] = content,
            }),
        };
        var (json, timedOut) = await PostAsync("chat/completions", body, cancellationToken);
        var text = json["choices"]?[0]?["message"]?["content"]?.GetValue<string>() ?? "{}";
        var passed = false;
        var answered = false;
        var notes = text;
        List<string> issues = [];
        try
        {
            var answer = JsonNode.Parse(text);
            answered = answer?["passed"] is JsonValue verdict && verdict.TryGetValue(out passed);
            notes = answer?["notes"]?.GetValue<string>() ?? "";
            issues = [.. (answer?["issues"] as JsonArray ?? []).Select(i => i is JsonValue v && v.TryGetValue<string>(out var kind) ? kind.Trim().ToLowerInvariant() : "")
                .Where(i => request.Issues?.Contains(i) == true).Distinct()];
        }
        catch (JsonException)
        {
            // Not JSON, often because the answer was cut off: no verdict.
        }

        return new VisionResult(passed, notes, Settings.VisionModel, ChatUsage(json, timedOut), issues) { Answered = answered };
    }

    /// <summary>The real cost of a picture, from the token counts the service sends back. Without them, or without
    /// token prices for this model, the list price is recorded.</summary>
    private AiUsage ImageUsage(JsonNode json, ImageRequest request, int timedOut)
    {
        var usage = json["usage"];
        var input = usage?["input_tokens"]?.GetValue<int>() ?? 0;
        var output = usage?["output_tokens"]?.GetValue<int>() ?? 0;
        if (output <= 0 || Settings.FactsFor(request.Model ?? Settings.ImageModel) is not { ImageOutputUsdPerMillion: > 0 } facts)
        {
            return new AiUsage(input, output, 1, EstimateCostUsd(request), timedOut);
        }

        // Without the split, all input counts as picture input: the dearer of the two.
        var text = Math.Clamp(usage?["input_tokens_details"]?["text_tokens"]?.GetValue<int>() ?? 0, 0, input);
        var usd = (text * facts.TextInputUsdPerMillion + (input - text) * facts.ImageInputUsdPerMillion + output * facts.ImageOutputUsdPerMillion) / 1_000_000m;
        return new AiUsage(input, output, 1, usd, timedOut);
    }

    /// <summary>The size to ask for: the exact one (in steps of 16 pixels) when it is bigger than the standard sizes
    /// and the model can draw it, else the nearest standard size: portrait, landscape or square.</summary>
    internal static string ImageSize(int width, int height, ImageCapabilities? capabilities = null) =>
        capabilities is { CustomSizes: true } can && Math.Max(width, height) > 1536 && Math.Max(width, height) <= can.MaxEdge
            ? $"{width / 16 * 16}x{height / 16 * 16}"
        : height > width * 1.15 ? "1024x1536" : width > height * 1.15 ? "1536x1024" : "1024x1024";

    private AiUsage ChatUsage(JsonNode json, int timedOut)
    {
        var input = json["usage"]?["prompt_tokens"]?.GetValue<int>() ?? 0;
        var output = json["usage"]?["completion_tokens"]?.GetValue<int>() ?? 0;
        return new AiUsage(input, output, 0, TokenCost(input, output), timedOut);
    }

    private decimal TokenCost(int input, int output) =>
        (input * Settings.TextInputUsdPerMillion + output * Settings.TextOutputUsdPerMillion) / 1_000_000m;

    /// <summary>The model names the saved key can use, from the service's free model list, sorted.</summary>
    public async Task<List<string>> ListModelsAsync(CancellationToken cancellationToken = default)
    {
        var (json, _) = await SendAsync(HttpMethod.Get, "models", null, cancellationToken);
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

    private Task<(JsonNode Json, int TimedOut)> PostAsync(string path, JsonObject body, CancellationToken cancellationToken) =>
        SendAsync(HttpMethod.Post, path, body, cancellationToken);

    /// <summary>Sends one call, trying again after short-lived errors (busy, server error, time-out, no connection)
    /// as set in <see cref="OpenAiOptions.Retries"/>. Refusals that need a fix fail at once.
    /// Tries that got no answer in time are counted, because the provider may still charge for them.</summary>
    private Task<(JsonNode Json, int TimedOut)> SendAsync(HttpMethod method, string path, JsonObject? body, CancellationToken cancellationToken) =>
        SendAsync(() => body is null ? null : JsonContent.Create(body), method, path, cancellationToken);

    private async Task<(JsonNode Json, int TimedOut)> SendAsync(Func<HttpContent?> content, HttpMethod method, string path, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(Settings.ApiKey))
        {
            throw new AiServiceException("No AI key is set. Add it in Settings, under AI service.");
        }

        var settings = Settings;
        var retries = Math.Max(0, settings.Retries);
        var timedOut = 0;
        for (var attempt = 0; ; attempt++)
        {
            var (json, error, retryAfter) = await SendOnceAsync(settings, method, path, content(), cancellationToken);
            if (json is not null)
            {
                return (json, timedOut);
            }

            timedOut += error!.TimedOutCalls;
            if (!error.Transient)
            {
                throw new AiServiceException(error.Message, error) { TimedOutCalls = timedOut, FormatRefused = error.FormatRefused, SafetyRefused = error.SafetyRefused, Status = error.Status };
            }

            if (attempt >= retries)
            {
                throw new AiServiceException(
                    retries == 0 ? error.Message : $"The AI service was busy or unreachable after {retries + 1} tries. {error.Message}",
                    error, transient: true) { TimedOutCalls = timedOut };
            }

            await Task.Delay(settings.RetryDelay(attempt + 1, retryAfter), cancellationToken);
        }
    }

    private async Task<(JsonNode? Json, AiServiceException? Error, TimeSpan? RetryAfter)> SendOnceAsync(
        OpenAiOptions settings, HttpMethod method, string path, HttpContent? content, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(method, new Uri(new Uri(settings.BaseUrl), path))
        {
            Content = content,
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);
        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(message, cancellationToken);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            return (null, new AiServiceException($"The AI service took longer than {settings.TimeoutSeconds} seconds to answer ({path}).", ex, transient: true) { TimedOutCalls = 1 }, null);
        }
        catch (HttpRequestException ex)
        {
            return (null, new AiServiceException($"Could not reach the AI service at {settings.BaseUrl}: {ex.Message}", ex, transient: true), null);
        }

        using (response)
        {
            var text = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                // The body holds the provider's error message; it never contains our key.
                var error = new AiServiceException(
                    $"The AI service answered {(int)response.StatusCode} for {path}: {ErrorMessage(text)}",
                    transient: IsTransient((int)response.StatusCode, text)) { FormatRefused = RefusesFormat((int)response.StatusCode, text), SafetyRefused = response.StatusCode == System.Net.HttpStatusCode.BadRequest && PictureRefusal.IsRefusal(text), Status = (int)response.StatusCode };
                return (null, error, RetryAfter(response));
            }

            try
            {
                return (JsonNode.Parse(text) ?? throw new AiServiceException("The AI service returned an empty answer."), null, null);
            }
            catch (JsonException ex)
            {
                return (null, new AiServiceException($"The AI service's answer could not be read: {Truncate(text, 200)}", ex), null);
            }
        }
    }

    /// <summary>True for answers worth trying again: busy (429, except a used-up quota, which needs the owner),
    /// a time-out (408) or a server error (500, 502, 503, 504).</summary>
    internal static bool IsTransient(int status, string body) => status switch
    {
        429 => !body.Contains("insufficient_quota", StringComparison.OrdinalIgnoreCase),
        408 or 500 or 502 or 503 or 504 => true,
        _ => false,
    };

    /// <summary>True when the service says it can't use the exact answer format that was sent.</summary>
    internal static bool RefusesFormat(int status, string body) => status is 400 or 404 or 422 or 501
        && (body.Contains("response_format", StringComparison.OrdinalIgnoreCase) || body.Contains("text.format", StringComparison.OrdinalIgnoreCase) || body.Contains("json_schema", StringComparison.OrdinalIgnoreCase));

    private static TimeSpan? RetryAfter(HttpResponseMessage response)
    {
        var header = response.Headers.RetryAfter;
        if (header?.Delta is { } delta)
        {
            return delta;
        }

        return header?.Date is { } date ? date - DateTimeOffset.UtcNow : null;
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
