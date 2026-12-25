using System.Text.Json;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Planning;
using BookStudio.Infrastructure.Planning;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Planning;

/// <summary>The search suggests one checked topic, never starts a book, and never pays when it needn't.</summary>
public sealed class TrendFinderTests : IAsyncLifetime
{
    private const string PageA = "https://science.example.org/eclipse";
    private const string PageB = "https://www.example.com/kids/sky";

    private readonly TestDatabase database = new();
    private readonly Search model = new();
    private TestServices services = null!;

    private static Dictionary<string, string?> Settings => new()
    {
        ["Trends:Types:0"] = "Colouring",
        ["Trends:Types:1"] = "PictureStory",
        ["Stores:1:Fees:0:Format"] = "PrintablePdf",
        ["Stores:1:Fees:0:PriceShare"] = "0.1155",
        ["Stores:1:Fees:0:PerSaleUsd"] = "0.2",
    };

    public async Task InitializeAsync()
    {
        await database.InitializeAsync();
        services = new TestServices(database, Settings, s => s.AddScoped<ITextModel>(_ => model));
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();
    }

    public async Task DisposeAsync()
    {
        await services.DisposeAsync();
        await database.DisposeAsync();
    }

    private static object Topic(string topic = "solar eclipse", string title = "Eclipse Fun", string type = "Colouring", string ages = "6-10",
        string until = "2027-08-02", string idea = "The sun, the moon and the planets", params string[] urls) => new
        {
            topic, rising = "A long eclipse is coming.", until, search = "eclipse kids book", title, type, idea, theme = "space", ageRange = ages,
            buyer = "Parents and teachers.", why = "It is close.", risk = "It ends in August.",
            pages = (urls.Length == 0 ? [PageA, PageB] : urls).Select(u => new { title = "A page", url = u, date = "" }),
        };

    private async Task<TrendRun?> Find()
    {
        using var scope = services.Scope();
        return await services.Get<TrendFinder>(scope).FindNowAsync();
    }

    [Fact]
    public async Task A_topic_is_suggested_with_its_pages_and_no_book_is_started()
    {
        model.Next(Topic());
        var run = await Find();
        Assert.Equal((TrendOutcome.Found, "solar eclipse", 0.9m), (run!.Outcome, run.Note, run.CostInr));

        using var scope = services.Scope();
        var db = services.Db(scope);
        var saved = await db.BookProposals.SingleAsync();
        Assert.Equal((ProposalSource.Trend, 22, run.ProposalId), (saved.Source, saved.PageCount, saved.Id));
        var trend = TrendTopic.FromJson(saved.TrendJson)!;
        Assert.Equal([PageA, PageB], trend.Pages.Select(p => p.Url));
        Assert.Equal(new DateOnly(2027, 8, 2), trend.Until);
        Assert.StartsWith("A guess. 2 websites", saved.Evidence);
        Assert.False(await db.Books.AnyAsync());
        Assert.True(model.Requests.Single().WebSearch);

        // The two planners keep their own lists.
        var planner = services.Get<IncomePlanner>(scope);
        Assert.Empty(await planner.WaitingAsync());
        Assert.Single(await planner.WaitingAsync(ProposalSource.Trend));
    }

    [Fact]
    public async Task A_page_the_search_never_opened_does_not_count()
    {
        model.Next(Topic(urls: [PageA, "https://made-up.net/eclipse"]));
        var run = await Find();
        Assert.Equal(TrendOutcome.Nothing, run!.Outcome);
        Assert.Contains("1 of the 2 websites", run.Note);
        Assert.Single(model.Requests);
    }

    [Fact]
    public async Task The_best_topic_that_passes_is_taken()
    {
        model.Next(Topic("Pikachu day", "Pikachu"), Topic("winter fair", "Fair", until: "2026-12-30"), Topic("little trains", "Trains", type: "PictureStory", until: ""));
        Assert.Equal("little trains", (await Find())!.Note);
        using var scope = services.Scope();
        Assert.Equal(16, (await services.Db(scope).BookProposals.SingleAsync()).PageCount);
    }

    [Fact]
    public async Task An_empty_list_is_a_day_without_a_topic()
    {
        model.Next();
        Assert.Equal(TrendOutcome.Nothing, (await Find())!.Outcome);
        Assert.Single(model.Requests);
    }

    [Theory]
    [InlineData("type")]
    [InlineData("age")]
    [InlineData("date")]
    public async Task An_answer_that_does_not_fit_is_asked_for_once_more(string fault)
    {
        var bad = fault switch { "type" => Topic(type: "Poster"), "age" => Topic(ages: "Adults"), _ => Topic(until: "next summer") };
        model.Next(bad);
        model.Next(bad);
        var run = await Find();
        Assert.Equal((TrendOutcome.Failed, 1.8m), (run!.Outcome, run.CostInr));
        Assert.Equal(2, model.Requests.Count);
    }

    [Fact]
    public async Task A_skipped_topic_does_not_come_back_and_three_waiting_stop_the_search()
    {
        model.Next(Topic());
        var first = await Find();
        using (var scope = services.Scope())
        {
            await services.Get<IncomePlanner>(scope).SkipAsync(first!.ProposalId!.Value, "owner");
        }

        model.Next(Topic("the solar eclipse of 2027", "Another title"));
        Assert.Contains("not long ago", (await Find())!.Note);
        Assert.Contains("solar eclipse", model.Requests[1].Prompt);

        foreach (var topic in new[] { "red pandas", "garden birds", "little trains" })
        {
            model.Next(Topic(topic, topic));
            Assert.Equal(TrendOutcome.Found, (await Find())!.Outcome);
        }

        Assert.Null(await Find());
        Assert.Equal(5, model.Requests.Count);
    }

    [Fact]
    public async Task The_apps_own_search_can_be_written_down_only_once_a_day()
    {
        using var scope = services.Scope();
        var db = services.Db(scope);
        var day = new DateOnly(2026, 12, 25);
        db.TrendRuns.AddRange(new TrendRun { Day = day }, new TrendRun { Day = day, ByHand = true }, new TrendRun { Day = day, ByHand = true });
        await db.SaveChangesAsync();
        db.TrendRuns.Add(new TrendRun { Day = day });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    private sealed class Search : ITextModel
    {
        private readonly Queue<string> queue = new();
        public List<TextRequest> Requests { get; } = [];
        public string Provider => "test";
        public string Model => "test";

        public void Next(params object[] topics) => queue.Enqueue(JsonSerializer.Serialize(new { topics }));

        public decimal EstimateCostUsd(TextRequest request) => 0.01m;

        public Task<TextResult> CompleteAsync(TextRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult(new TextResult(queue.Dequeue(), Model, new AiUsage(1, 1, 0, 0.01m)) { Sources = [PageA, PageB + "?utm_source=x"] });
        }
    }
}
