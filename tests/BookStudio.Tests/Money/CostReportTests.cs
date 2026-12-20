using BookStudio.Core.Ai;
using BookStudio.Core.Common;
using BookStudio.Core.Money;
using BookStudio.Infrastructure.Ai;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Tests.Money;

/// <summary>Phase 10: estimate against actual, the cost report and the 80% warning.</summary>
public sealed class CostReportTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    private static TextRequest Request => new("test", "hello", new Dictionary<string, string>());

    [Theory]
    [InlineData("line art page 4", "line art page")]
    [InlineData("line art page 12 (your redraw)", "line art page (your redraw)")]
    [InlineData("vision check page 3 (reserved)", "vision check page")]
    [InlineData("character Dishu v2: front", "character picture")]
    [InlineData("character Dishu v2: front check", "character check")]
    [InlineData("prompt test: colouring.page", "prompt test")]
    public void Purposes_are_grouped_into_steps(string purpose, string step) => Assert.Equal(step, CostReport.Operation(purpose));

    [Fact]
    public void The_report_groups_costs_and_counts_redraws_and_published_books()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        Cost Row(string purpose, string model, decimal inr, decimal? estimate = null) =>
            new() { BookId = a, Purpose = purpose, Provider = "openai", Model = model, AmountInr = inr, AmountUsd = inr / 90, EstimateUsd = estimate };
        var costs = new List<Cost>
        {
            Row("line art page 1", "img", 4.5m, 0.06m),
            Row("line art page 2", "img", 4.5m, 0.06m),
            Row("line art page 2 (automatic redraw)", "img", 4.5m, 0.06m),
            Row("page list", "txt", 1m),
        };

        var report = CostReport.Build(costs, [a], new Dictionary<Guid, decimal> { [a] = 120m, [b] = 40m });

        Assert.Equal(2, report.ByOperation.Single(l => l.Name == "line art page").Calls);
        Assert.Equal(4.5m, report.RedrawInr);
        Assert.Equal(14.5m, report.TotalInr);
        Assert.Equal(2, report.ByModel.Count);
        Assert.Equal(120m, report.PerPublishedBookInr);
    }

    [Fact]
    public void The_warning_fires_once_when_crossing_80_percent()
    {
        var limits = new SpendLimits(MonthlyInr: 1000);
        Assert.False(SpendRules.CrossesWarning(limits, 100, 700));
        Assert.True(SpendRules.CrossesWarning(limits, 700, 850));
        Assert.False(SpendRules.CrossesWarning(limits, 850, 900));
    }

    [Fact]
    public async Task The_estimate_is_kept_and_the_owner_is_warned_near_the_limit()
    {
        await using var services = new TestServices(database, new()
        {
            ["Ai:FakeCostUsd"] = "1",            // ₹90 a call
            ["Spending:MonthlyLimitInr"] = "200",
        });
        using var scope = services.Scope();
        var gateway = services.Get<AiGateway>(scope);

        await gateway.TextAsync(null, "one", Request);
        var db = services.Db(scope);
        Assert.Empty(await db.Alerts.Where(a => a.Level == AlertLevel.Warning).ToListAsync());
        await gateway.TextAsync(null, "two", Request);

        Assert.All(await db.Costs.ToListAsync(), c => Assert.NotNull(c.EstimateUsd));
        Assert.Single(await db.Alerts.Where(a => a.Level == AlertLevel.Warning && a.Message.Contains("80")).ToListAsync());
    }
}
