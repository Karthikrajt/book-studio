using System.Net;
using System.Text;
using BookStudio.Core.Ai;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Ai.OpenAi;
using Microsoft.Extensions.Options;

namespace BookStudio.Tests.Ai;

/// <summary>The real client, talking to a stand-in HTTP handler: no network, no key.</summary>
public sealed class OpenAiClientTests
{
    private sealed class Handler(string body, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public HttpRequestMessage? Last { get; private set; }
        public string? LastBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Last = request;
            LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private static OpenAiClient Client(Handler handler, string key = "test-key") =>
        new(new HttpClient(handler), new AiServiceCache(Options.Create(new AiOptions { Provider = "OpenAi", OpenAi = new OpenAiOptions { ApiKey = key } })));

    [Fact]
    public async Task Text_call_sends_the_prompt_and_reads_usage()
    {
        var handler = new Handler("""{"choices":[{"message":{"content":"{\"ok\":true}"}}],"usage":{"prompt_tokens":1000,"completion_tokens":500}}""");
        var result = await Client(handler).CompleteAsync(new TextRequest("k", "Hello", new Dictionary<string, string>()));

        Assert.Equal("{\"ok\":true}", result.Text);
        Assert.Equal(1000, result.Usage.InputTokens);
        Assert.Equal((1000 * 1.00m + 500 * 5.00m) / 1_000_000m, result.Usage.CostUsd);
        Assert.Equal("Bearer", handler.Last!.Headers.Authorization!.Scheme);
        Assert.EndsWith("/v1/chat/completions", handler.Last.RequestUri!.AbsolutePath);
        Assert.Contains("json_object", handler.LastBody);
    }

    [Fact]
    public async Task Image_call_returns_the_png_bytes()
    {
        var png = Convert.ToBase64String([1, 2, 3]);
        var handler = new Handler($$"""{"data":[{"b64_json":"{{png}}"}]}""");
        var result = await ((IImageModel)Client(handler)).GenerateAsync(new ImageRequest("k", "a cow", 1024, 1536));

        Assert.Equal([1, 2, 3], result.Png);
        Assert.Contains("1024x1536", handler.LastBody);
        Assert.Equal(1, result.Usage.Images);
    }

    [Fact]
    public async Task Missing_key_fails_before_any_request()
    {
        var handler = new Handler("{}");
        await Assert.ThrowsAsync<AiServiceException>(() =>
            Client(handler, key: "").CompleteAsync(new TextRequest("k", "Hello", new Dictionary<string, string>())));
        Assert.Null(handler.Last);
    }

    [Fact]
    public async Task A_refused_call_gives_the_providers_own_reason_without_the_key()
    {
        var handler = new Handler("""{"error":{"message":"Your organization must be verified to use the model gpt-image-1-mini.","type":"invalid_request_error"}}""", HttpStatusCode.Forbidden);
        var problem = await Assert.ThrowsAsync<AiServiceException>(() =>
            ((IImageModel)Client(handler, key: "sk-secret-1234")).GenerateAsync(new ImageRequest("k", "a cow", 1024, 1024)));

        Assert.Contains("403", problem.Message);
        Assert.Contains("must be verified", problem.Message);
        Assert.DoesNotContain("invalid_request_error", problem.Message);
        Assert.DoesNotContain("sk-secret", problem.Message);
    }

    [Fact]
    public async Task Model_list_is_read_and_split_into_text_and_drawing_models()
    {
        var handler = new Handler("""{"data":[{"id":"gpt-image-2.6-flare"},{"id":"gpt-6.1-terra"},{"id":"text-embedding-3-small"},{"id":"dall-e-3"},{"id":"gpt-image-2.6-sunburst"},{"id":"whisper-1"}]}""");
        var ids = await Client(handler).ListModelsAsync();

        Assert.Equal(HttpMethod.Get, handler.Last!.Method);
        Assert.EndsWith("/v1/models", handler.Last.RequestUri!.AbsolutePath);
        var (text, image) = OpenAiClient.SplitModels(ids);
        Assert.Equal(["gpt-6.1-terra"], text);
        Assert.Equal(["dall-e-3", "gpt-image-2.6-flare", "gpt-image-2.6-sunburst"], image);
    }

    [Fact]
    public void The_default_drawing_model_is_a_current_one() =>
        Assert.Equal("gpt-image-2.6-flare", new OpenAiOptions().ImageModel);

    [Fact]
    public void An_error_body_that_is_not_json_is_shown_as_text() =>
        Assert.Equal("Bad gateway", OpenAiClient.ErrorMessage("Bad gateway"));

    [Theory]
    [InlineData(1024, 1536, "1024x1536")]
    [InlineData(1536, 1024, "1536x1024")]
    [InlineData(1000, 1050, "1024x1024")]
    public void Picks_the_nearest_supported_size(int w, int h, string expected) =>
        Assert.Equal(expected, OpenAiClient.ImageSize(w, h));
}
