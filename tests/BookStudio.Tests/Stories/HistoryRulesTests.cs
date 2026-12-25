using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Ai.OpenAi;
using BookStudio.Infrastructure.Stories;
using Microsoft.Extensions.Options;

namespace BookStudio.Tests.Stories;

/// <summary>Who may be in a history book, what must be ticked first, and the web search behind the facts.</summary>
public sealed class HistoryRulesTests
{
    private const int Year = 2026;
    private static readonly HistoryOptions Options60 = new();

    private static StoryPart Part(HistorySheet? sheet, string concept = "How V. O. Chidambaram Pillai started a ship company") =>
        new() { Number = 2, Concept = concept, HistoryJson = sheet?.ToJson() };

    private static HistorySheet Sheet(int ticked, bool approved = true, int? died = 1936) => new()
    {
        People = [new HistoryPerson("V. O. Chidambaram Pillai", died, "https://a.example/p", approved)],
        Facts = [.. Enumerable.Range(1, 8).Select(i => new HistoryFact($"Fact {i}", "https://a.example/p", i <= ticked))],
    };

    [Theory]
    [InlineData(1936, true)]
    [InlineData(1965, true)]
    [InlineData(1966, false)]
    [InlineData(2015, false)]
    [InlineData(null, false)]
    public void Only_people_who_died_more_than_60_years_ago_can_be_used(int? died, bool allowed) =>
        Assert.Equal(allowed, HistoryRules.PersonProblem(new HistoryPerson("Someone", died, ""), Year, Options60) is null);

    [Theory]
    [InlineData("Mahatma Gandhi walks to the sea", "Gandhi")]
    [InlineData("A letter from NEHRU", "Nehru")]
    [InlineData("Shivaji's fort", "Shivaji")]
    [InlineData("Gandhinagar's gardens", null)]
    [InlineData("Velu Nachiyar", null)]
    public void Names_the_law_protects_are_left_out(string text, string? name) => Assert.Equal(name, HistoryRules.NeverUsed(text, Options60));

    [Fact]
    public void A_story_is_ready_only_with_approved_names_and_enough_ticked_facts()
    {
        Assert.Contains("not looked up", HistoryRules.NotReady(Part(null), Year, Options60));
        Assert.Contains("approve the name V. O.", HistoryRules.NotReady(Part(Sheet(8, approved: false)), Year, Options60));
        Assert.Contains("(4 ticked)", HistoryRules.NotReady(Part(Sheet(4)), Year, Options60));
        Assert.Contains("isn't known", HistoryRules.NotReady(Part(Sheet(8, died: null)), Year, Options60));
        Assert.Contains("died in 1980", HistoryRules.NotReady(Part(Sheet(8, died: 1980)), Year, Options60));
        Assert.Contains("no person", HistoryRules.NotReady(Part(Sheet(8) with { People = [] }), Year, Options60));
        Assert.Contains("nothing found", HistoryRules.NotReady(Part(Sheet(8) with { Problem = "nothing found" }), Year, Options60));
        Assert.Contains("the law keeps out", HistoryRules.NotReady(Part(Sheet(8), "Nehru plants a rose"), Year, Options60));
        Assert.Null(HistoryRules.NotReady(Part(Sheet(5)), Year, Options60));
    }

    [Fact]
    public void The_fact_check_holds_for_exactly_the_words_it_read()
    {
        List<PageText> pages = [new(1, "He bought two ships.")];
        var review = new StoryReview { StoryNumber = 1 };

        var passed = review.WithFacts("""{"passed":true,"problems":[]}""", pages);
        Assert.True(passed.FactsHold(pages));
        Assert.False(passed.FactsHold([new PageText(1, "He bought ten ships.")]));

        // A pass that still names a problem, an empty answer and a problem the app found are not a pass.
        Assert.False(review.WithFacts("""{"passed":true,"problems":[{"page":1,"problem":"two ships"}]}""", pages).FactsHold(pages));
        Assert.False(review.WithFacts("{}", pages).FactsHold(pages));
        Assert.False(review.WithFacts("""{"passed":true,"problems":[]}""", pages, [new FactProblem(1, "Nehru")]).FactsHold(pages));

        // Only the owner can say otherwise, and only for those words.
        var byOwner = review with { FactsByOwner = true, FactsWords = StoryReview.Fingerprint(pages) };
        Assert.True(byOwner.FactsHold(pages));
        Assert.False(byOwner.FactsHold([new PageText(1, "Other words.")]));
    }

    [Theory]
    [InlineData("https://www.Example.org/a/?utm_source=openai", "http://example.org/a", true)]
    [InlineData("https://example.org/a?id=1", "https://example.org/a?id=2", false)]
    [InlineData("https://example.org/a", "https://example.org/b", false)]
    public void The_same_page_is_known_by_its_address(string one, string other, bool same) =>
        Assert.Equal(same, string.Equals(HistoryResearcher.PageKey(one), HistoryResearcher.PageKey(other), StringComparison.OrdinalIgnoreCase));

    [Fact]
    public void A_source_that_is_no_web_page_is_refused()
    {
        Assert.Null(HistoryResearcher.PageKey("javascript:alert(1)"));
        Assert.Null(HistoryResearcher.PageKey("a book"));
    }

    private const string Found = """
        {"output":[
          {"type":"web_search_call","action":{"type":"search","sources":[{"type":"url","url":"https://a.example/one"}]}},
          {"type":"web_search_call","action":{"type":"open_page","url":"https://a.example/two"}},
          {"type":"message","content":[{"type":"output_text","text":"{\"ok\":true}","annotations":[{"type":"url_citation","url":"https://a.example/three"}]}]}],
         "usage":{"input_tokens":10000,"output_tokens":1000}}
        """;

    private static TextRequest Search => new("history.facts", "Find facts", new Dictionary<string, string>(),
        JsonSchema: """{"type":"object","properties":{"ok":{"type":"boolean"}},"required":["ok"]}""") { WebSearch = true };

    private static OpenAiClient Client(Handler handler) =>
        new(new HttpClient(handler), new AiServiceCache(Options.Create(new AiOptions { Provider = "OpenAi", OpenAi = new OpenAiOptions { ApiKey = "test-key" } })));

    [Fact]
    public async Task A_web_search_returns_the_pages_it_saw_and_its_whole_price()
    {
        var handler = new Handler(_ => (HttpStatusCode.OK, Found));
        var client = Client(handler);
        var result = await client.CompleteAsync(Search);

        var (path, sent) = Assert.Single(handler.Sent);
        Assert.EndsWith("/responses", path);
        var body = JsonNode.Parse(sent)!;
        Assert.Equal("web_search", (string?)body["tools"]![0]!["type"]);
        Assert.Equal(2, (int?)body["max_tool_calls"]);
        Assert.Equal("""{"ok":true}""", result.Text);
        Assert.Equal(["https://a.example/one", "https://a.example/two", "https://a.example/three"], result.Sources);

        // Two search steps on top of the tokens, and never more than the estimate the spending guard uses.
        var tokensOnly = new OpenAiOptions();
        Assert.True(result.Usage.CostUsd > 2 * tokensOnly.WebSearchUsd);
        Assert.True(client.EstimateCostUsd(Search) >= result.Usage.CostUsd);
    }

    [Fact]
    public async Task A_refused_answer_format_is_asked_again_without_it()
    {
        var handler = new Handler(sent => sent.Contains("json_schema") ? (HttpStatusCode.BadRequest, """{"error":{"message":"Invalid parameter: text.format"}}""") : (HttpStatusCode.OK, Found));
        var result = await Client(handler).CompleteAsync(Search);
        Assert.Equal(2, handler.Sent.Count);
        Assert.Equal("""{"ok":true}""", result.Text);
    }

    private sealed class Handler(Func<string, (HttpStatusCode Status, string Body)> answer) : HttpMessageHandler
    {
        public List<(string Path, string Body)> Sent { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var sent = await request.Content!.ReadAsStringAsync(cancellationToken);
            Sent.Add((request.RequestUri!.AbsolutePath, sent));
            var (status, body) = answer(sent);
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }
}
