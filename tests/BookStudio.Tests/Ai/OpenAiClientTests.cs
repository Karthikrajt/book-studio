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
    private sealed class Handler(string body) : HttpMessageHandler
    {
        public HttpRequestMessage? Last { get; private set; }
        public string? LastBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Last = request;
            LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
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
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Client(handler, key: "").CompleteAsync(new TextRequest("k", "Hello", new Dictionary<string, string>())));
        Assert.Null(handler.Last);
    }

    [Theory]
    [InlineData(1024, 1536, "1024x1536")]
    [InlineData(1536, 1024, "1536x1024")]
    [InlineData(1000, 1050, "1024x1024")]
    public void Picks_the_nearest_supported_size(int w, int h, string expected) =>
        Assert.Equal(expected, OpenAiClient.ImageSize(w, h));
}
