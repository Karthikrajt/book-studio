using System.Text.Json;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Money;
using BookStudio.Core.Planning;
using BookStudio.Infrastructure.Planning;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Planning;

/// <summary>The planner suggests, checks what the AI says, and starts a book only when the owner chooses one.</summary>
public sealed class IncomePlannerTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();
    private readonly Answers model = new();
    private TestServices services = null!;

    private static Dictionary<string, string?> Settings => new()
    {
        ["Planner:Types:0"] = "Colouring",
        ["Planner:Types:1"] = "PictureStory",
        ["Planner:Occasions:0:Name"] = "Easter",
        ["Planner:Occasions:0:Dates:0"] = "2027-03-28",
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

    private static object Book(string title, string type = "Colouring", string ages = "4-8", string occasion = "", int pages = 30, string idea = "Friendly farm animals") =>
        new { title, type, idea, theme = "farm animals", ageRange = ages, pageCount = pages, series = "Farm Friends", buyer = "Parents of young children.", occasion, why = "It sells all year.", risk = "Many similar books." };

    private async Task<T> With<T>(Func<IncomePlanner, Task<T>> act)
    {
        using var scope = services.Scope();
        return await act(services.Get<IncomePlanner>(scope));
    }

    private async Task<List<BookProposal>> Saved()
    {
        using var scope = services.Scope();
        return await services.Db(scope).BookProposals.OrderBy(p => p.Title).ToListAsync();
    }

    [Fact]
    public async Task A_plan_is_saved_with_the_apps_own_evidence_and_sums()
    {
        model.Next(Book("A Farm"), Book("Easter Eggs", occasion: "easter"));
        Assert.Equal(2, await With(p => p.PlanAsync()));

        var saved = await Saved();
        Assert.StartsWith("A guess. You have no recent sales", saved[0].Evidence);
        Assert.Equal(("Easter", new DateOnly(2027, 3, 28)), (saved[1].Occasion, saved[1].OccasionDate));

        var view = (await With(p => p.WaitingAsync()))[0];
        Assert.Equal(2, view.Products.Count);
        Assert.Contains("Easter (28 March 2027)", model.Prompts[0]);

        // A suggestion is not a book.
        using var scope = services.Scope();
        Assert.False(await services.Db(scope).Books.AnyAsync());
    }

    [Fact]
    public async Task Two_waiting_suggestions_stop_the_monday_plan_without_a_paid_call()
    {
        model.Next(Book("A"), Book("B"));
        await With(async p => { await p.RunWeeklyAsync(); return 0; });
        await With(async p => { await p.RunWeeklyAsync(); return 0; });
        Assert.Single(model.Prompts);
    }

    [Fact]
    public async Task Switched_off_mondays_do_nothing()
    {
        await With(async p => { await p.SetWeeklyAsync(false); await p.RunWeeklyAsync(); return 0; });
        Assert.Empty(model.Prompts);
        Assert.False(await With(p => p.IsWeeklyOnAsync()));
    }

    [Theory]
    [InlineData("type")]
    [InlineData("age")]
    [InlineData("occasion")]
    [InlineData("brand")]
    [InlineData("unsafe")]
    [InlineData("same")]
    [InlineData("many")]
    public async Task An_answer_that_breaks_a_rule_is_asked_for_again_and_never_saved(string fault)
    {
        object[] bad = fault switch
        {
            "type" => [Book("A", type: "Comic"), Book("B")],
            "age" => [Book("A", ages: "Adults"), Book("B")],
            "occasion" => [Book("A", occasion: "Halloween"), Book("B")],
            "brand" => [Book("A", idea: "Colour with Pikachu"), Book("B")],
            "unsafe" => [Book("A scary night"), Book("B")],
            "same" => [Book("A"), Book("a")],
            _ => [Book("A"), Book("B"), Book("C")],
        };
        model.Next(bad);
        model.Next(bad);
        await Assert.ThrowsAsync<AiServiceException>(() => With(p => p.PlanAsync()));
        Assert.Equal(2, model.Prompts.Count);
        Assert.Contains("could not be used", model.Prompts[1]);
        Assert.Empty(await Saved());
    }

    [Fact]
    public async Task A_failed_monday_tells_the_owner()
    {
        model.Next(Book("A", type: "Poster"));
        model.Next(Book("A", type: "Poster"));
        await With(async p => { await p.RunWeeklyAsync(); return 0; });
        using var scope = services.Scope();
        Assert.Contains("could not be made", (await services.Db(scope).Alerts.SingleAsync()).Message);
    }

    [Fact]
    public async Task Make_starts_one_idea_at_gate_1_however_often_it_is_pressed()
    {
        model.Next(Book("A Farm"), Book("B", type: "PictureStory", pages: 90));
        await With(p => p.PlanAsync());
        var saved = await Saved();
        Assert.Equal(StoryRules.MaxStoryPages, saved[1].PageCount);

        var results = await Task.WhenAll(Enumerable.Range(0, 3).Select(async _ =>
        {
            try
            {
                return await With(p => p.MakeAsync(saved[0].Id, "owner"));
            }
            catch (InvalidOperationException)
            {
                return Guid.Empty;
            }
        }));

        using var scope = services.Scope();
        var book = await services.Db(scope).Books.Include(b => b.Approvals).SingleAsync();
        Assert.Equal(BookStatus.Idea, book.Status);
        Assert.Empty(book.Approvals);
        Assert.Equal("A Farm", book.Title);
        Assert.Equal(book.Id, Assert.Single(results, r => r != Guid.Empty));
        var proposal = await services.Db(scope).BookProposals.SingleAsync(p => p.Id == saved[0].Id);
        Assert.Equal((ProposalStatus.Made, (Guid?)book.Id, "owner"), (proposal.Status, proposal.BookId, proposal.DecidedBy));
    }

    [Fact]
    public async Task A_skipped_title_is_not_suggested_again()
    {
        model.Next(Book("A"), Book("B"));
        await With(p => p.PlanAsync());
        var first = (await Saved())[0];
        await With(async p => { await p.SkipAsync(first.Id, "owner"); return 0; });
        await Assert.ThrowsAsync<InvalidOperationException>(() => With(p => p.MakeAsync(first.Id, "owner")));

        model.Next(Book("A"));
        model.Next(Book("C"));
        Assert.Equal(1, await With(p => p.PlanAsync()));
        Assert.Contains("turned down", model.Prompts[2]);
        Assert.Equal(["A", "B", "C"], (await Saved()).Select(p => p.Title));
    }

    [Fact]
    public async Task Sales_become_evidence_and_advice()
    {
        Guid sells, still;
        using (var scope = services.Scope())
        {
            var db = services.Db(scope);
            var a = new Book { Title = "Seller" };
            var b = new Book { Title = "Quiet" };
            foreach (var book in new[] { a, b })
            {
                book.Approvals.AddRange(Enumerable.Range(1, 3).Select(g => new Approval { Gate = g, Decision = ApprovalDecision.Approved, By = "owner" }));
                foreach (var next in new[] { BookStatus.IdeaApproved, BookStatus.Generating, BookStatus.DraftReady, BookStatus.DraftApproved, BookStatus.ListingReady, BookStatus.ListingApproved, BookStatus.Queued, BookStatus.Publishing, BookStatus.InStoreReview, BookStatus.Live })
                {
                    book.MoveTo(next);
                }

                db.Books.Add(book);
            }

            await db.SaveChangesAsync();
            await db.Books.ExecuteUpdateAsync(s => s.SetProperty(x => x.StatusChangedAt, services.Clock.GetUtcNow().AddDays(-120)));
            var today = DateOnly.FromDateTime(services.Clock.GetUtcNow().UtcDateTime);
            db.Sales.Add(new Sale { BookId = a.Id, Date = today.AddDays(-5), Units = 6 });
            db.Sales.Add(new Sale { BookId = a.Id, Date = today.AddDays(-100), Units = 2 });
            await db.SaveChangesAsync();
            (sells, still) = (a.Id, b.Id);
        }

        var results = await With(p => p.ResultsAsync());
        Assert.Equal((sells, 6, 8, BookAdvice.MakeAnother), (results[0].BookId, results[0].UnitsInPeriod, results[0].UnitsInAll, results[0].Advice));
        Assert.Equal((still, BookAdvice.Rework), (results[1].BookId, results[1].Advice));

        model.Next(Book("Next"), Book("A Tale", type: "PictureStory"));
        await With(p => p.PlanAsync());
        Assert.Contains("Seller (Colouring): 6 sold in the last 90 days", model.Prompts[0]);
        var saved = await Saved();
        Assert.StartsWith("A guess", saved[0].Evidence);
        Assert.Equal("Your sales: 6 copies of this kind of book (colouring book) in the last 90 days.", saved[1].Evidence);
    }

    /// <summary>Answers in order; remembers each prompt.</summary>
    private sealed class Answers : ITextModel
    {
        private readonly Queue<string> queue = new();
        public List<string> Prompts { get; } = [];
        public string Provider => "test";
        public string Model => "test";

        public void Next(params object[] books) => queue.Enqueue(JsonSerializer.Serialize(new { books }));

        public decimal EstimateCostUsd(TextRequest request) => 0.01m;

        public Task<TextResult> CompleteAsync(TextRequest request, CancellationToken cancellationToken = default)
        {
            Prompts.Add(request.Prompt);
            return Task.FromResult(new TextResult(queue.Dequeue(), Model, new AiUsage(1, 1, 0, 0.01m)));
        }
    }
}
