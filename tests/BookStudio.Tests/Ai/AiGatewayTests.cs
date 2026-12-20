using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Money;
using BookStudio.Infrastructure.Ai;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;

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
}
