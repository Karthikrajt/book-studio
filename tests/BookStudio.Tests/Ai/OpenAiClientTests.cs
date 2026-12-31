using System.Net;
using System.Text;
using BookStudio.Core.Ai;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Ai.OpenAi;
using Microsoft.Extensions.Configuration;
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

    private static OpenAiClient Client(Handler handler, string key = "test-key", string imageModel = "gpt-image-2.6-flare") =>
        new(new HttpClient(handler), new AiServiceCache(Options.Create(new AiOptions { Provider = "OpenAi", OpenAi = new OpenAiOptions { ApiKey = key, ImageModel = imageModel } })));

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
    public async Task A_check_sends_the_approved_pictures_after_the_page_and_reads_only_known_faults()
    {
        var handler = new Handler("""{"choices":[{"message":{"content":"{\"passed\":false,\"notes\":\"Blue shirt\",\"issues\":[\"Character\",\"weather\",3]}"}}],"usage":{"prompt_tokens":10,"completion_tokens":5}}""");
        var client = Client(handler);
        var request = new VisionRequest("k", "Same?", [1], References: [[2], [3]], Issues: ["character", "scene"]);
        var result = await client.ReviewAsync(request);

        Assert.False(result.Passed);
        Assert.Equal(["character"], result.Issues);
        var content = System.Text.Json.Nodes.JsonNode.Parse(handler.LastBody!)!["messages"]![0]!["content"]!.AsArray();
        Assert.Equal(["AQ==", "Ag==", "Aw=="], content.Skip(1).Select(c => c!["image_url"]!["url"]!.GetValue<string>().Split(',')[1]));
        Assert.Contains("only from: character, scene", content[0]!["text"]!.GetValue<string>());
        Assert.Equal(2 * 1200 * 1.00m / 1_000_000m, client.EstimateCostUsd(request) - client.EstimateCostUsd(request with { References = null }));
    }

    [Fact]
    public async Task An_answer_stopped_at_the_length_limit_is_marked_cut_off()
    {
        var handler = new Handler("""{"choices":[{"message":{"content":""},"finish_reason":"length"}],"usage":{"prompt_tokens":10,"completion_tokens":16000}}""");
        var result = await Client(handler).CompleteAsync(new TextRequest("k", "Hello", new Dictionary<string, string>()));
        Assert.True(result.CutOff);

        var done = new Handler("""{"choices":[{"message":{"content":"{}"},"finish_reason":"stop"}],"usage":{"prompt_tokens":1,"completion_tokens":1}}""");
        Assert.False((await Client(done).CompleteAsync(new TextRequest("k", "Hello", new Dictionary<string, string>()))).CutOff);
    }

    [Fact]
    public async Task System_part_and_temperature_are_sent_only_when_the_prompt_has_them()
    {
        const string answer = """{"choices":[{"message":{"content":"{}"}}],"usage":{"prompt_tokens":1,"completion_tokens":1}}""";
        var plain = new Handler(answer);
        await Client(plain).CompleteAsync(new TextRequest("k", "Hello", new Dictionary<string, string>()));
        var body = System.Text.Json.Nodes.JsonNode.Parse(plain.LastBody!)!;
        Assert.Single(body["messages"]!.AsArray());
        Assert.Null(body["temperature"]);

        var structured = new Handler(answer);
        await Client(structured).CompleteAsync(new TextRequest("k", "Hello", new Dictionary<string, string>(), System: "You plan children's books.", Temperature: 0.4m));
        body = System.Text.Json.Nodes.JsonNode.Parse(structured.LastBody!)!;
        var messages = body["messages"]!.AsArray();
        Assert.Equal(2, messages.Count);
        Assert.Equal("system", messages[0]!["role"]!.GetValue<string>());
        Assert.Equal("You plan children's books.", messages[0]!["content"]!.GetValue<string>());
        Assert.Equal("user", messages[1]!["role"]!.GetValue<string>());
        Assert.Equal(0.4m, body["temperature"]!.GetValue<decimal>());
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
    public async Task A_drawing_without_references_goes_to_generations_unchanged()
    {
        var handler = new Handler($$"""{"data":[{"b64_json":"{{Convert.ToBase64String([1])}}"}]}""");
        await ((IImageModel)Client(handler)).GenerateAsync(new ImageRequest("k", "a cow", 1024, 1536));

        Assert.EndsWith("/v1/images/generations", handler.Last!.RequestUri!.AbsolutePath);
        var body = System.Text.Json.Nodes.JsonNode.Parse(handler.LastBody!)!.AsObject();
        Assert.Equal(["model", "prompt", "n", "size", "quality"], body.Select(p => p.Key));
    }

    [Fact]
    public async Task A_drawing_with_references_goes_to_edits_with_the_pictures()
    {
        var handler = new Handler($$"""{"data":[{"b64_json":"{{Convert.ToBase64String([9])}}"}]}""");
        var request = new ImageRequest("k", "Dishu flies a kite", 1024, 1536, References: [[1, 2], [3, 4]]);
        var result = await ((IImageModel)Client(handler)).GenerateAsync(request);

        Assert.Equal([9], result.Png);
        Assert.EndsWith("/v1/images/edits", handler.Last!.RequestUri!.AbsolutePath);
        var body = System.Text.Json.Nodes.JsonNode.Parse(handler.LastBody!)!;
        var images = body["images"]!.AsArray();
        Assert.Equal(2, images.Count);
        Assert.Equal("data:image/png;base64," + Convert.ToBase64String([1, 2]), images[0]!["image_url"]!.GetValue<string>());
        Assert.Equal("Dishu flies a kite", body["prompt"]!.GetValue<string>());
        Assert.Equal("1024x1536", body["size"]!.GetValue<string>());
    }

    [Fact]
    public void Each_reference_picture_adds_its_input_cost_to_the_estimate()
    {
        var client = (IImageModel)Client(new Handler("{}"));
        var plain = client.EstimateCostUsd(new ImageRequest("k", "a cow", 1024, 1536));
        var two = client.EstimateCostUsd(new ImageRequest("k", "a cow", 1024, 1536, References: [[1], [2]]));

        Assert.Equal(2 * new OpenAiOptions().ImageReferenceUsd, two - plain);
        Assert.True(new OpenAiOptions().ImageReferenceUsd > 0);
    }

    [Fact]
    public async Task A_picture_costs_what_the_services_own_usage_figures_say()
    {
        var handler = new Handler($$$"""{"data":[{"b64_json":"{{{Convert.ToBase64String([1])}}}"}],"usage":{"input_tokens":2100,"input_tokens_details":{"text_tokens":100,"image_tokens":2000},"output_tokens":1000}}""");
        var usage = (await ((IImageModel)Client(handler)).GenerateAsync(new ImageRequest("k", "a cow", 1024, 1024))).Usage;

        // 100 × $5 + 2,000 × $8 + 1,000 × $30, per million.
        Assert.Equal(0.0465m, usage.CostUsd);
        Assert.Equal((2100, 1000, 1), (usage.InputTokens, usage.OutputTokens, usage.Images));
    }

    [Fact]
    public async Task Without_usage_figures_or_token_prices_the_list_price_is_recorded()
    {
        var image = $$"""{"b64_json":"{{Convert.ToBase64String([1])}}"}""";
        var request = new ImageRequest("k", "a cow", 1024, 1024);
        var none = await ((IImageModel)Client(new Handler($$"""{"data":[{{image}}]}"""))).GenerateAsync(request);
        Assert.Equal(new OpenAiOptions().ImageMediumUsd, none.Usage.CostUsd);

        var unknown = await ((IImageModel)Client(new Handler($$$"""{"data":[{{{image}}}],"usage":{"input_tokens":5,"output_tokens":9}}"""), imageModel: "other-painter")).GenerateAsync(request);
        Assert.Equal(new OpenAiOptions().ImageMediumUsd, unknown.Usage.CostUsd);
    }

    [Fact]
    public void A_bigger_picture_is_estimated_at_no_less_than_its_list_price()
    {
        var client = (IImageModel)Client(new Handler("{}"));
        decimal Cost(int w, int h, ImageQuality q) => client.EstimateCostUsd(new ImageRequest("k", "a cow", w, h, q));

        Assert.Equal(new OpenAiOptions().ImageMediumUsd, Cost(1024, 1536, ImageQuality.Medium));
        Assert.InRange(Cost(2048, 2048, ImageQuality.Medium), 0.0883m, 0.11m);
        Assert.InRange(Cost(2048, 2048, ImageQuality.High), 0.107m, 0.13m);
    }

    [Fact]
    public async Task Sizes_and_reference_pictures_follow_what_the_model_can_do()
    {
        var can = ((IImageModel)Client(new Handler("{}"))).Capabilities;
        Assert.True(can is { Known: true, MaxReferences: 16, CustomSizes: true });
        Assert.Equal("1024x1536", OpenAiClient.ImageSize(1024, 1536, can));
        Assert.Equal("2048x2048", OpenAiClient.ImageSize(2050, 2050, can));
        Assert.Equal("1024x1024", OpenAiClient.ImageSize(2048, 2048, ImageCapabilities.Unknown));
        Assert.False(((IImageModel)Client(new Handler("{}"), imageModel: "other-painter")).Capabilities.Known);

        // A model without reference pictures says so, instead of quietly drawing without them.
        var handler = new Handler("{}");
        var error = await Assert.ThrowsAsync<AiServiceException>(() => ((IImageModel)Client(handler, imageModel: "dall-e-3")).GenerateAsync(new ImageRequest("k", "Dishu", 1024, 1024, References: [[1]])));
        Assert.Contains("can't use reference pictures", error.Message);
        Assert.Null(handler.Last);
    }

    [Fact]
    public async Task One_picture_can_use_another_model_and_a_bigger_size()
    {
        var handler = new Handler("""{"data":[{"b64_json":"AQID"}]}""");
        var request = new DrawingChoice { Model = "gpt-image-2.6-sunburst", LongEdge = 2048 }.Apply(new ImageRequest("k", "A kite", 1536, 1024));
        var result = await ((IImageModel)Client(handler)).GenerateAsync(request);
        Assert.Equal("gpt-image-2.6-sunburst", result.Model);
        Assert.Contains("\"model\":\"gpt-image-2.6-sunburst\"", handler.LastBody);
        Assert.Contains("\"size\":\"2048x1360\"", handler.LastBody);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("{\\\"notes\\\":\\\"cut", false)]
    [InlineData("{\\\"notes\\\":\\\"Fine\\\"}", false)]
    [InlineData("{\\\"passed\\\":false,\\\"notes\\\":\\\"Blue shirt\\\"}", true)]
    public async Task A_picture_check_without_a_verdict_is_no_answer(string content, bool answered)
    {
        var handler = new Handler("{\"choices\":[{\"message\":{\"content\":\"" + content + "\"}}]}");
        var result = await Client(handler).ReviewAsync(new VisionRequest("k", "Fine?", [1]) { MaxOutputTokens = 4000 });
        Assert.Equal(answered, result.Answered);
        Assert.False(result.Passed);
        Assert.Contains("\"max_completion_tokens\":4000", handler.LastBody);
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

    /// <summary>Answers each request with the next response in the list, and counts the requests.</summary>
    private sealed class Sequence(params Func<HttpResponseMessage>[] answers) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var answer = answers[Math.Min(Calls, answers.Length - 1)];
            Calls++;
            return Task.FromResult(answer());
        }
    }

    private static Func<HttpResponseMessage> Answer(HttpStatusCode status, string body = """{"error":{"message":"Busy, try again"}}""") =>
        () => new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static readonly Func<HttpResponseMessage> Ok =
        Answer(HttpStatusCode.OK, """{"choices":[{"message":{"content":"{}"}}],"usage":{"prompt_tokens":10,"completion_tokens":5}}""");

    private static Func<HttpResponseMessage> Throws(Exception ex) => () => throw ex;

    /// <summary>A client with no waits between retries, so tests stay fast.</summary>
    private static OpenAiClient Retrying(HttpMessageHandler handler, int retries = 3) =>
        new(new HttpClient(handler), new AiServiceCache(Options.Create(new AiOptions
        {
            Provider = "OpenAi",
            OpenAi = new OpenAiOptions { ApiKey = "test-key", Retries = retries, RetryDelaysSeconds = [0], MaxRetryWaitSeconds = 0 },
        })));

    private static Task<TextResult> Ask(OpenAiClient client) =>
        client.CompleteAsync(new TextRequest("k", "Hello", new Dictionary<string, string>()));

    [Fact]
    public async Task A_busy_answer_is_tried_again_and_then_works()
    {
        var handler = new Sequence(Answer(HttpStatusCode.TooManyRequests), Answer(HttpStatusCode.TooManyRequests), Ok);
        var result = await Ask(Retrying(handler));

        Assert.Equal("{}", result.Text);
        Assert.Equal(3, handler.Calls);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.GatewayTimeout)]
    [InlineData(HttpStatusCode.RequestTimeout)]
    public async Task Server_errors_are_tried_again(HttpStatusCode status)
    {
        var handler = new Sequence(Answer(status), Ok);
        await Ask(Retrying(handler));
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public async Task A_time_out_or_lost_connection_is_tried_again()
    {
        var handler = new Sequence(Throws(new TaskCanceledException("timed out")), Throws(new HttpRequestException("reset")), Ok);
        await Ask(Retrying(handler));
        Assert.Equal(3, handler.Calls);
    }

    [Fact]
    public async Task Time_outs_are_counted_because_they_may_be_charged()
    {
        var timeOut = Throws(new TaskCanceledException("timed out"));
        var result = await Ask(Retrying(new Sequence(timeOut, Answer(HttpStatusCode.ServiceUnavailable), Ok)));
        Assert.Equal(1, result.Usage.TimedOutCalls);

        var failed = await Assert.ThrowsAsync<AiServiceException>(() => Ask(Retrying(new Sequence(timeOut), retries: 1)));
        Assert.Equal(2, failed.TimedOutCalls);
        Assert.True(failed.Transient);

        var refused = await Assert.ThrowsAsync<AiServiceException>(() => Ask(Retrying(new Sequence(timeOut, Answer(HttpStatusCode.Unauthorized)))));
        Assert.Equal(1, refused.TimedOutCalls);
        Assert.False(refused.Transient);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, """{"error":{"message":"Incorrect API key"}}""")]
    [InlineData(HttpStatusCode.NotFound, """{"error":{"message":"The model does not exist"}}""")]
    [InlineData(HttpStatusCode.BadRequest, """{"error":{"message":"Your request was rejected by the safety system"}}""")]
    [InlineData(HttpStatusCode.TooManyRequests, """{"error":{"message":"You exceeded your current quota","code":"insufficient_quota"}}""")]
    public async Task Refusals_that_need_a_fix_are_not_tried_again(HttpStatusCode status, string body)
    {
        var handler = new Sequence(Answer(status, body), Ok);
        var error = await Assert.ThrowsAsync<AiServiceException>(() => Ask(Retrying(handler)));

        Assert.Equal(1, handler.Calls);
        Assert.False(error.Transient);
        Assert.Contains(((int)status).ToString(), error.Message);
        // Only a content refusal asks the owner for other words.
        Assert.Equal(status == HttpStatusCode.BadRequest, error.SafetyRefused);
    }

    [Fact]
    public async Task After_the_last_retry_the_error_says_the_service_was_busy()
    {
        var handler = new Sequence(Answer(HttpStatusCode.ServiceUnavailable));
        var error = await Assert.ThrowsAsync<AiServiceException>(() => Ask(Retrying(handler, retries: 3)));

        Assert.Equal(4, handler.Calls);
        Assert.True(error.Transient);
        Assert.StartsWith("The AI service was busy or unreachable after 4 tries.", error.Message);
        Assert.Contains("Busy, try again", error.Message);
    }

    [Fact]
    public async Task Retries_can_be_turned_off()
    {
        var handler = new Sequence(Answer(HttpStatusCode.ServiceUnavailable), Ok);
        await Assert.ThrowsAsync<AiServiceException>(() => Ask(Retrying(handler, retries: 0)));
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public void Retry_settings_from_the_server_file_replace_the_defaults()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["OpenAi:RetryDelaysSeconds:0"] = "1", ["OpenAi:RetryDelaysSeconds:1"] = "5" })
            .Build();
        var options = new AiOptions();
        configuration.Bind(options);

        Assert.Equal([1, 5], options.OpenAi.RetryDelaysSeconds);
        Assert.Equal(TimeSpan.FromSeconds(5), options.OpenAi.RetryDelay(3, null));
    }

    [Theory]
    [InlineData(1, null, 2)]
    [InlineData(2, null, 8)]
    [InlineData(3, null, 30)]
    [InlineData(4, null, 30)]
    [InlineData(1, 20, 20)]
    [InlineData(1, 600, 60)]
    public void Waits_grow_and_honour_retry_after_up_to_the_cap(int retry, int? retryAfterSeconds, int expectedSeconds)
    {
        var options = new OpenAiOptions();
        var wait = options.RetryDelay(retry, retryAfterSeconds is { } s ? TimeSpan.FromSeconds(s) : null);
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), wait);
    }

    /// <summary>Answers by address, and keeps what was sent.</summary>
    private sealed class Routes(Dictionary<string, string> answers) : HttpMessageHandler
    {
        public Dictionary<string, string> Sent { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            Sent[path] = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            return answers.TryGetValue(path, out var body)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") }
                : new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("{}") };
        }
    }

    private static IImageModel Client(Routes routes, string address = "https://api.openai.com/v1/") =>
        new OpenAiClient(new HttpClient(routes), new AiServiceCache(Options.Create(new AiOptions { Provider = "OpenAi", OpenAi = new OpenAiOptions { ApiKey = "k", BaseUrl = address } })));

    [Fact]
    public async Task A_half_price_picture_is_ordered_with_its_reference_pictures()
    {
        var routes = new Routes(new() { ["/v1/files"] = """{"id":"file-in"}""", ["/v1/batches"] = """{"id":"batch_7","status":"validating"}""" });
        Assert.Equal("batch_7", await Client(routes).OrderAsync(new ImageRequest("k", "a cow", 1024, 1024, References: [[1]])));

        var file = routes.Sent["/v1/files"];
        Assert.Contains("batch", file);
        Assert.Contains("\"url\":\"/v1/images/edits\"", file);
        Assert.Contains("data:image/png;base64,AQ==", file);
        var batch = System.Text.Json.Nodes.JsonNode.Parse(routes.Sent["/v1/batches"])!;
        Assert.Equal(("file-in", "/v1/images/edits", "24h"), ((string?)batch["input_file_id"], (string?)batch["endpoint"], (string?)batch["completion_window"]));
    }

    [Theory]
    [InlineData("""{"status":"in_progress"}""", PictureOrderState.Waiting, null)]
    [InlineData("""{"status":"completed","output_file_id":"file-out"}""", PictureOrderState.Ready, null)]
    [InlineData("""{"status":"failed","errors":{"data":[{"message":"No batch for this model"}]}}""", PictureOrderState.Refused, "No batch for this model")]
    [InlineData("""{"status":"completed","output_file_id":null,"error_file_id":"file-err"}""", PictureOrderState.Refused, "Not allowed")]
    [InlineData("""{"status":"expired"}""", PictureOrderState.Refused, "it was not drawn within 24 hours")]
    public async Task An_order_is_waiting_ready_or_refused(string batch, PictureOrderState state, string? problem)
    {
        var routes = new Routes(new()
        {
            ["/v1/batches/b1"] = batch,
            ["/v1/files/file-err/content"] = """{"custom_id":"picture","response":{"status_code":400,"body":{"error":{"message":"Not allowed"}}}}""" + "\n",
        });
        Assert.Equal(new ImageOrderCheck(state, problem), await Client(routes).CheckOrderAsync("b1"));
        Assert.Equal(404, (await Assert.ThrowsAsync<AiServiceException>(() => Client(routes).CheckOrderAsync("other"))).Status);
    }

    [Fact]
    public async Task A_collected_picture_costs_half()
    {
        var routes = new Routes(new()
        {
            ["/v1/batches/b1"] = """{"status":"completed","output_file_id":"file-out"}""",
            ["/v1/files/file-out/content"] = """{"custom_id":"picture","response":{"status_code":200,"body":{"data":[{"b64_json":"AQID"}],"usage":{"input_tokens":100,"output_tokens":1000,"input_tokens_details":{"text_tokens":100}}}}}""",
        });
        var result = await Client(routes).CollectAsync("b1", new ImageRequest("k", "a cow", 1024, 1024));
        Assert.Equal([1, 2, 3], result.Png);
        Assert.Equal((100 * 5m + 1000 * 30m) / 1_000_000m / 2, result.Usage.CostUsd);
    }

    [Fact]
    public void Only_openai_itself_offers_half_price()
    {
        Assert.Equal(0.5m, Client(new Routes([])).OvernightPriceShare);
        Assert.Equal(1m, Client(new Routes([]), "https://ai.example.com/v1/").OvernightPriceShare);
    }
}
