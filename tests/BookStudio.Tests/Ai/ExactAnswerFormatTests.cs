using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using BookStudio.Core.Ai;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Ai.OpenAi;
using BookStudio.Infrastructure.Prompts;
using Microsoft.Extensions.Options;

namespace BookStudio.Tests.Ai;

/// <summary>The prompt's stored answer format is sent to services that can follow it; the others work as before.</summary>
public sealed class ExactAnswerFormatTests
{
    private const string Schema = """{"type":"object","required":["pages"],"properties":{"title":{"type":["string","null"]},"side":{"type":"string","enum":["Top","Bottom"]},"pages":{"type":"array","minItems":1,"items":{"type":["object","string"],"required":["text"],"properties":{"text":{"type":"string","minLength":1}}}}}}""";
    private const string Good = """{"choices":[{"message":{"content":"{}"}}],"usage":{"prompt_tokens":10,"completion_tokens":5}}""";

    [Fact]
    public async Task The_format_is_sent_strictly()
    {
        var handler = new Handler(_ => (HttpStatusCode.OK, Good));
        await Client(handler).CompleteAsync(Request(Schema));

        var format = Format(Assert.Single(handler.Bodies));
        Assert.Equal("json_schema", (string?)format["type"]);
        Assert.True((bool)format["json_schema"]!["strict"]!);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{"type":"object","additionalProperties":false,"required":["title","side","pages"],"properties":{"title":{"type":["string","null"]},"side":{"type":["string","null"],"enum":["Top","Bottom",null]},"pages":{"type":"array","items":{"type":"object","additionalProperties":false,"required":["text"],"properties":{"text":{"type":"string"}}}}}}"""),
            format["json_schema"]!["schema"]));
    }

    [Fact]
    public async Task A_service_that_refuses_the_format_is_asked_the_old_way_and_remembered()
    {
        var handler = new Handler(body => body.Contains("json_schema", StringComparison.Ordinal)
            ? (HttpStatusCode.BadRequest, """{"error":{"message":"Invalid parameter: 'response_format' of type 'json_schema' is not supported with this model."}}""")
            : (HttpStatusCode.OK, Good));
        var client = Client(handler);

        Assert.Equal("{}", (await client.CompleteAsync(Request(Schema))).Text);
        await client.CompleteAsync(Request(Schema));

        Assert.Equal(["json_schema", "json_object", "json_object"], handler.Bodies.Select(b => (string?)Format(b)["type"]));
    }

    [Fact]
    public async Task Another_refusal_is_not_tried_again()
    {
        var handler = new Handler(_ => (HttpStatusCode.BadRequest, """{"error":{"message":"The model does not exist."}}"""));
        await Assert.ThrowsAsync<AiServiceException>(() => Client(handler).CompleteAsync(Request(Schema)));
        Assert.Single(handler.Bodies);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("oops")]
    [InlineData("""{"type":"object"}""")]
    [InlineData("""{"type":"object","properties":{"a":{}}}""")]
    [InlineData("""{"type":"array","items":{"type":"string"}}""")]
    public async Task A_missing_or_loose_format_asks_for_any_json(string? schema)
    {
        var handler = new Handler(_ => (HttpStatusCode.OK, Good));
        await Client(handler).CompleteAsync(Request(schema));
        Assert.Equal("json_object", (string?)Format(Assert.Single(handler.Bodies))["type"]);
    }

    [Fact]
    public void Every_built_in_format_can_be_sent_strictly()
    {
        var formats = PromptLibrary.LoadDefaults().Where(p => p.Schema is not null).ToList();
        Assert.NotEmpty(formats);
        Assert.All(formats, p => Assert.NotNull(StrictSchema.From(p.Schema!.ToJsonString())));
    }

    private static TextRequest Request(string? schema) => new("k", "Hello", new Dictionary<string, string>(), JsonSchema: schema);

    private static JsonNode Format(string body) => JsonNode.Parse(body)!["response_format"]!;

    private static OpenAiClient Client(Handler handler) =>
        new(new HttpClient(handler), new AiServiceCache(Options.Create(new AiOptions { Provider = "OpenAi", OpenAi = new OpenAiOptions { ApiKey = "test-key" } })));

    private sealed class Handler(Func<string, (HttpStatusCode Status, string Body)> answer) : HttpMessageHandler
    {
        public List<string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var sent = await request.Content!.ReadAsStringAsync(cancellationToken);
            Bodies.Add(sent);
            var (status, body) = answer(sent);
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }
}
