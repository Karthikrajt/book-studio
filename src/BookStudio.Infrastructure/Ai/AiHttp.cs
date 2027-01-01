using System.Text.Json;
using System.Text.Json.Nodes;
using BookStudio.Core.Ai;

namespace BookStudio.Infrastructure.Ai;

/// <summary>One call to an AI service over HTTP, tried again after short-lived errors. Shared by the clients of all services.</summary>
/// <param name="name">How the service is called in messages, such as "The AI service".</param>
/// <param name="sign">Puts the key on a request. The key is never logged and never part of a message.</param>
internal sealed class AiHttp(HttpClient http, OpenAiOptions retry, string name, string baseUrl, Action<HttpRequestMessage> sign)
{
    /// <summary>Sends one call, trying again after short-lived errors (busy, server error, time-out, no connection)
    /// as set in <see cref="OpenAiOptions.Retries"/>. Refusals that need a fix fail at once.
    /// Tries that got no answer in time are counted, because the provider may still charge for them.</summary>
    public async Task<(JsonNode Json, int TimedOut)> SendAsync(Func<HttpContent?> content, HttpMethod method, string path, CancellationToken cancellationToken)
    {
        var retries = Math.Max(0, retry.Retries);
        var timedOut = 0;
        for (var attempt = 0; ; attempt++)
        {
            var (json, error, retryAfter) = await SendOnceAsync(method, path, content(), cancellationToken);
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
                    retries == 0 ? error.Message : $"{name} was busy or unreachable after {retries + 1} tries. {error.Message}",
                    error, transient: true) { TimedOutCalls = timedOut };
            }

            await Task.Delay(retry.RetryDelay(attempt + 1, retryAfter), cancellationToken);
        }
    }

    private async Task<(JsonNode? Json, AiServiceException? Error, TimeSpan? RetryAfter)> SendOnceAsync(HttpMethod method, string path, HttpContent? content, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(method, new Uri(new Uri(baseUrl), path))
        {
            Content = content,
        };
        sign(message);
        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(message, cancellationToken);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            return (null, new AiServiceException($"{name} took longer than {retry.TimeoutSeconds} seconds to answer ({path}).", ex, transient: true) { TimedOutCalls = 1 }, null);
        }
        catch (HttpRequestException ex)
        {
            return (null, new AiServiceException($"Could not reach {(name.StartsWith("The ", StringComparison.Ordinal) ? "the" + name[3..] : name)} at {baseUrl}: {ex.Message}", ex, transient: true), null);
        }

        using (response)
        {
            var text = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                // The body holds the provider's error message; it never contains our key.
                var error = new AiServiceException(
                    $"{name} answered {(int)response.StatusCode} for {path}: {ErrorMessage(text)}",
                    transient: IsTransient((int)response.StatusCode, text)) { FormatRefused = RefusesFormat((int)response.StatusCode, text), SafetyRefused = response.StatusCode == System.Net.HttpStatusCode.BadRequest && PictureRefusal.IsRefusal(text), Status = (int)response.StatusCode };
                return (null, error, RetryAfter(response));
            }

            try
            {
                return (JsonNode.Parse(text) ?? throw new AiServiceException($"{name} returned an empty answer."), null, null);
            }
            catch (JsonException ex)
            {
                return (null, new AiServiceException($"{name}'s answer could not be read: {Truncate(text, 200)}", ex), null);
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

    internal static string Truncate(string text, int length) => text.Length <= length ? text : text[..length] + "…";
}
