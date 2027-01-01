using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using BookStudio.Core.Ai;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Ai.Google;
using BookStudio.Infrastructure.Ai.OpenAi;
using BookStudio.Infrastructure.Imaging;
using Microsoft.Extensions.Options;

namespace BookStudio.Tests.Ai;

/// <summary>Google's drawing client, talking to a stand-in HTTP handler: no network, no key.</summary>
public sealed class GoogleImageClientTests
{
    private static readonly byte[] Png = PngWriter.WriteRgb(2, 2, new byte[12], 72);

    // A red JPEG, 16 × 24 pixels.
    private const string Jpeg = "/9j/4AAQSkZJRgABAgAAAQABAAD//gAQTGF2YzYwLjMxLjEwMgD/2wBDAAgEBAQEBAUFBQUFBQYGBgYGBgYGBgYGBgYHBwcICAgHBwcGBgcHCAgICAkJCQgICAgJCQoKCgwMCwsODg4RERT/xABNAAEBAAAAAAAAAAAAAAAAAAAABgEBAQEAAAAAAAAAAAAAAAAAAAYHEAEAAAAAAAAAAAAAAAAAAAAAEQEAAAAAAAAAAAAAAAAAAAAA/8AAEQgAGAAQAwEiAAIRAAMRAP/aAAwDAQACEQMRAD8AiwEo38AB/9k=";

    internal sealed class Handler(params (HttpStatusCode Status, string Body)[] answers) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];
        public List<string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var (status, body) = answers[Math.Min(Requests.Count, answers.Length - 1)];
            Requests.Add(request);
            Bodies.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    internal static string Picture(string data, string mime = "image/png", int input = 1000, int output = 1680, int thoughts = 200) => $$"""
        {"candidates":[{"finishReason":"STOP","content":{"parts":[
          {"thought":true,"inlineData":{"mimeType":"image/png","data":"AAAA"} },
          {"text":"Here it is"},
          {"inlineData":{"mimeType":"{{mime}}","data":"{{data}}"} }] } }],
         "usageMetadata":{"promptTokenCount":{{input}},"candidatesTokenCount":{{output}},"thoughtsTokenCount":{{thoughts}},"candidatesTokensDetails":[{"modality":"IMAGE","tokenCount":{{output}} }] } }
        """;

    private static GoogleImageClient Client(HttpMessageHandler handler, string key = "google-key-1234") =>
        new(new HttpClient(handler), new AiServiceCache(Options.Create(new AiOptions
        {
            Provider = "OpenAi",
            OpenAi = new OpenAiOptions { Retries = 1, RetryDelaysSeconds = [0], MaxRetryWaitSeconds = 0 },
            Google = new GoogleOptions { ApiKey = key },
        })));

    private static ImageRequest Request(int width = 1024, int height = 1536, int references = 0) =>
        new("k", "a cow", width, height, References: [.. Enumerable.Repeat(Png, references)]);

    [Fact]
    public async Task Sends_the_prompt_the_references_and_the_size_and_counts_the_real_cost()
    {
        var handler = new Handler((HttpStatusCode.OK, Picture(Convert.ToBase64String(Png))));
        var result = await Client(handler).GenerateAsync(Request(references: 2));

        var sent = handler.Requests.Single();
        Assert.Equal("https://generativelanguage.googleapis.com/v1/models/gemini-nano-banana-2.1:generateContent", sent.RequestUri!.ToString());
        Assert.Equal("google-key-1234", sent.Headers.GetValues("x-goog-api-key").Single());
        var body = JsonNode.Parse(handler.Bodies.Single())!;
        var parts = body["contents"]![0]!["parts"]!.AsArray();
        Assert.Equal("a cow", (string?)parts[0]!["text"]);
        Assert.Equal(3, parts.Count);
        Assert.Equal(Convert.ToBase64String(Png), (string?)parts[2]!["inlineData"]!["data"]);
        Assert.Equal("2:3", (string?)body["generationConfig"]!["imageConfig"]!["aspectRatio"]);
        Assert.Equal("2K", (string?)body["generationConfig"]!["imageConfig"]!["imageSize"]);

        // The finished picture, not the try made while thinking. 1,000 × $1.50 + 200 × $7.50 + 1,680 × $30, per million.
        Assert.Equal(Png, result.Png);
        Assert.Equal("gemini-nano-banana-2.1", result.Model);
        Assert.Equal(0.0015m + 0.0015m + 0.0504m, result.Usage.CostUsd);
    }

    [Theory]
    [InlineData(1024, 1024, "1:1", "1K")]
    [InlineData(1024, 1536, "2:3", "2K")]
    [InlineData(1536, 1024, "3:2", "2K")]
    [InlineData(2048, 2048, "1:1", "2K")]
    public void Never_draws_fewer_pixels_than_asked_for(int width, int height, string shape, string size)
    {
        Assert.Equal(shape, GoogleImageClient.Shape(width, height));
        Assert.Equal(size, GoogleImageClient.Size(Request(width, height)));
    }

    [Fact]
    public void The_estimate_is_at_least_the_list_price_and_grows_with_references()
    {
        var client = Client(new Handler());
        var plain = client.EstimateCostUsd(Request());
        Assert.InRange(plain, 0.0504m, 0.06m);
        Assert.InRange(client.EstimateCostUsd(Request(1024, 1024)), 0.0336m, 0.04m);
        Assert.Equal(0.00336m, client.EstimateCostUsd(Request(references: 2)) - plain);
    }

    [Fact]
    public async Task A_jpeg_answer_becomes_a_png()
    {
        var result = await Client(new Handler((HttpStatusCode.OK, Picture(Jpeg, "image/jpeg")))).GenerateAsync(Request());
        Assert.Equal(Png[..4], result.Png[..4]);
        var size = GreyBitmap.FromImageBytes(result.Png);
        Assert.Equal((16, 24), (size.Width, size.Height));
    }

    [Theory]
    [InlineData("""{"promptFeedback":{"blockReason":"PROHIBITED_CONTENT"},"usageMetadata":{"promptTokenCount":1000}}""", true)]
    [InlineData("""{"candidates":[{"finishReason":"IMAGE_SAFETY"}],"usageMetadata":{"promptTokenCount":1000}}""", true)]
    [InlineData("""{"candidates":[{"finishReason":"NO_IMAGE","content":{"parts":[{"text":"Sorry"}]}}],"usageMetadata":{"promptTokenCount":1000}}""", false)]
    public async Task An_answer_without_a_picture_says_why_and_what_it_cost(string answer, bool refused)
    {
        var handler = new Handler((HttpStatusCode.OK, answer));
        var problem = await Assert.ThrowsAsync<AiServiceException>(() => Client(handler).GenerateAsync(Request()));

        Assert.Equal(refused, problem.SafetyRefused);
        Assert.Equal(refused, PictureRefusal.IsRefusal(problem.Message));
        Assert.False(problem.Transient);
        Assert.Equal(0.0015m, problem.ChargedUsd);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task A_busy_service_is_tried_again_and_a_wrong_key_is_not()
    {
        var busy = new Handler((HttpStatusCode.ServiceUnavailable, """{"error":{"message":"Busy"}}"""), (HttpStatusCode.OK, Picture(Convert.ToBase64String(Png))));
        await Client(busy).GenerateAsync(Request());
        Assert.Equal(2, busy.Requests.Count);

        var wrong = new Handler((HttpStatusCode.BadRequest, """{"error":{"message":"API key not valid. Please pass a valid API key."}}"""));
        var problem = await Assert.ThrowsAsync<AiServiceException>(() => Client(wrong).GenerateAsync(Request()));
        Assert.Single(wrong.Requests);
        Assert.Contains("Google answered 400", problem.Message);
        Assert.Contains("API key not valid", problem.Message);
        Assert.DoesNotContain("google-key-1234", problem.Message);
    }

    [Fact]
    public async Task Nothing_is_sent_without_a_key_or_with_too_many_references()
    {
        var handler = new Handler((HttpStatusCode.OK, "{}"));
        Assert.Contains("Settings", (await Assert.ThrowsAsync<AiServiceException>(() => Client(handler, key: "").GenerateAsync(Request()))).Message);
        Assert.Contains("at most 14", (await Assert.ThrowsAsync<AiServiceException>(() => Client(handler).GenerateAsync(Request(references: 15)))).Message);
        Assert.Empty(handler.Requests);
    }
}
