using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Money;
using BookStudio.Infrastructure.Ai;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Ai;

public sealed class AiGatewayTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    private static TextRequest Request => new("test", "hello", new Dictionary<string, string>());

    [Fact]
    public async Task Every_paid_call_writes_a_cost_row()
    {
        // The fake models pretend each call costs $0.10 = ₹9.
        await using var services = new TestServices(database, new() { ["Ai:FakeCostUsd"] = "0.10" });
        using var scope = services.Scope();
        var db = services.Db(scope);
        var book = new Book { Title = "Cows", Type = BookType.Colouring };
        db.Books.Add(book);
        await db.SaveChangesAsync();

        await services.Get<AiGateway>(scope).TextAsync(book.Id, "page list", Request);
        await services.Get<AiGateway>(scope).ImageAsync(book.Id, "page 1", new ImageRequest("test", "a cow", 512, 768));

        var costs = await db.Costs.Where(c => c.BookId == book.Id).ToListAsync();
        Assert.Equal(2, costs.Count);
        Assert.All(costs, c => Assert.Equal(9m, c.AmountInr));
        Assert.Contains(costs, c => c.Service == "image" && c.Images == 1);
    }

    [Fact]
    public async Task Paid_generation_stops_at_the_monthly_limit_and_alerts_the_owner()
    {
        await using var services = new TestServices(database, new()
        {
            ["Ai:FakeCostUsd"] = "1",            // ₹90 a call
            ["Spending:MonthlyLimitInr"] = "200",
        });
        using var scope = services.Scope();
        var gateway = services.Get<AiGateway>(scope);

        await gateway.TextAsync(null, "one", Request);
        await gateway.TextAsync(null, "two", Request);
        var stop = await Assert.ThrowsAsync<SpendLimitException>(() => gateway.TextAsync(null, "three", Request));

        Assert.Equal(SpendVerdict.MonthlyLimitReached, stop.Verdict);
        var db = services.Db(scope);
        Assert.Equal(2, await db.Costs.CountAsync());
        Assert.Single(await db.Alerts.Where(a => a.Level == AlertLevel.Stop).ToListAsync());
    }

    [Fact]
    public async Task Book_waits_at_its_own_limit_until_the_owner_oks_it()
    {
        await using var services = new TestServices(database, new()
        {
            ["Ai:FakeCostUsd"] = "1",
            ["Spending:ColouringBookLimitInr"] = "150",
        });
        using var scope = services.Scope();
        var db = services.Db(scope);
        var book = new Book { Title = "Cows", Type = BookType.Colouring };
        db.Books.Add(book);
        await db.SaveChangesAsync();
        var gateway = services.Get<AiGateway>(scope);

        await gateway.TextAsync(book.Id, "one", Request);
        var stop = await Assert.ThrowsAsync<SpendLimitException>(() => gateway.TextAsync(book.Id, "two", Request));
        Assert.Equal(SpendVerdict.BookLimitReached, stop.Verdict);

        book.OverBudgetApproved = true;
        await db.SaveChangesAsync();
        await gateway.TextAsync(book.Id, "two", Request);
        Assert.Equal(2, await db.Costs.CountAsync(c => c.BookId == book.Id));
    }

    /// <summary>A text model that waits at a gate, so tests can hold calls in flight.</summary>
    private sealed class GatedTextModel(Gate gate) : ITextModel
    {
        public string Provider => "fake";

        public string Model => "gated";

        public decimal EstimateCostUsd(TextRequest request) => 1m;

        public async Task<TextResult> CompleteAsync(TextRequest request, CancellationToken cancellationToken = default)
        {
            gate.Entered.Release();
            await gate.Open.Task.WaitAsync(cancellationToken);
            if (gate.Fail)
            {
                throw new AiServiceException("Refused");
            }

            return new TextResult("{}", Model, new AiUsage(10, 5, 0, 0.5m));
        }
    }

    private sealed class Gate
    {
        public SemaphoreSlim Entered { get; } = new(0);
        public TaskCompletionSource Open { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool Fail { get; init; }
    }

    private TestServices Gated(Gate gate, string monthlyLimit) => new(database, new() { ["Spending:MonthlyLimitInr"] = monthlyLimit },
        s => s.AddScoped<ITextModel>(_ => new GatedTextModel(gate)));

    [Fact]
    public async Task A_running_call_holds_its_estimated_cost_and_then_records_the_actual_cost()
    {
        var gate = new Gate();
        await using var services = Gated(gate, "1000");
        using var scope = services.Scope();
        var call = services.Get<AiGateway>(scope).TextAsync(null, "page list", Request);
        await gate.Entered.WaitAsync();

        using (var look = services.Scope())
        {
            var reserved = await services.Db(look).Costs.SingleAsync();
            Assert.Equal(90m, reserved.AmountInr);                       // $1 estimate
            Assert.Equal("page list" + AiGateway.ReservedMark, reserved.Purpose);
        }

        gate.Open.SetResult();
        await call;
        using (var look = services.Scope())
        {
            var settled = await services.Db(look).Costs.SingleAsync();
            Assert.Equal(45m, settled.AmountInr);                        // $0.50 actual
            Assert.Equal("page list", settled.Purpose);
            Assert.Equal(10, settled.InputTokens);
        }
    }

    [Fact]
    public async Task Two_calls_at_once_cannot_both_slip_under_the_monthly_limit()
    {
        var gate = new Gate();
        await using var services = Gated(gate, "100");                    // room for one ₹90 estimate
        using var one = services.Scope();
        using var two = services.Scope();

        var first = Task.Run(() => services.Get<AiGateway>(one).TextAsync(null, "one", Request));
        var second = Task.Run(() => services.Get<AiGateway>(two).TextAsync(null, "two", Request));
        var stopped = await Task.WhenAny(first, second);                  // the call that was refused ends first
        await Assert.ThrowsAsync<SpendLimitException>(() => stopped);

        gate.Open.SetResult();
        await (stopped == first ? second : first);
        using var look = services.Scope();
        Assert.Equal(1, await services.Db(look).Costs.CountAsync());
    }

    [Fact]
    public async Task A_call_stopped_half_way_keeps_its_reservation_because_it_may_still_be_charged()
    {
        var gate = new Gate();
        await using var services = Gated(gate, "1000");
        using var scope = services.Scope();
        using var stop = new CancellationTokenSource();
        var call = services.Get<AiGateway>(scope).TextAsync(null, "page list", Request, stop.Token);
        await gate.Entered.WaitAsync();
        await stop.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
        using var look = services.Scope();
        var cost = await services.Db(look).Costs.SingleAsync();
        Assert.Equal(90m, cost.AmountInr);
        Assert.EndsWith(AiGateway.ReservedMark, cost.Purpose);
    }

    /// <summary>A text model whose first tries got no answer in time; the last one answers, or fails too.</summary>
    private sealed class SlowTextModel(int timedOut, bool answers) : ITextModel
    {
        public string Provider => "fake";

        public string Model => "slow";

        public decimal EstimateCostUsd(TextRequest request) => 1m;

        public Task<TextResult> CompleteAsync(TextRequest request, CancellationToken cancellationToken = default) => answers
            ? Task.FromResult(new TextResult("{}", Model, new AiUsage(10, 5, 0, 0.5m, timedOut)))
            : throw new AiServiceException("No answer in time", transient: true) { TimedOutCalls = timedOut };
    }

    [Fact]
    public async Task Tries_that_timed_out_stay_on_record_when_the_call_fails()
    {
        await using var services = new TestServices(database, configure: s => s.AddScoped<ITextModel>(_ => new SlowTextModel(2, answers: false)));
        using var scope = services.Scope();

        await Assert.ThrowsAsync<AiServiceException>(() => services.Get<AiGateway>(scope).TextAsync(null, "story", Request));

        using var look = services.Scope();
        var cost = await services.Db(look).Costs.SingleAsync();
        Assert.Equal(180m, cost.AmountInr);                              // 2 tries at the $1 estimate
        Assert.Equal("story" + AiGateway.TimedOutMark, cost.Purpose);
    }

    [Fact]
    public async Task Tries_that_timed_out_are_a_line_of_their_own_when_a_later_try_answers()
    {
        await using var services = new TestServices(database, configure: s => s.AddScoped<ITextModel>(_ => new SlowTextModel(1, answers: true)));
        using var scope = services.Scope();

        await services.Get<AiGateway>(scope).TextAsync(null, "story", Request);

        using var look = services.Scope();
        var costs = await services.Db(look).Costs.ToListAsync();
        Assert.Equal(2, costs.Count);
        Assert.Equal(45m, costs.Single(c => c.Purpose == "story").AmountInr);
        Assert.Equal(90m, costs.Single(c => c.Purpose == "story" + AiGateway.TimedOutMark).AmountInr);
    }

    [Fact]
    public async Task A_failed_call_releases_its_reservation()
    {
        var gate = new Gate { Fail = true };
        await using var services = Gated(gate, "1000");
        using var scope = services.Scope();
        gate.Open.SetResult();

        await Assert.ThrowsAsync<AiServiceException>(() => services.Get<AiGateway>(scope).TextAsync(null, "page list", Request));
        using var look = services.Scope();
        Assert.Equal(0, await services.Db(look).Costs.CountAsync());
    }
}
