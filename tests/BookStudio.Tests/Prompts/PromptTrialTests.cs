using BookStudio.Infrastructure.Ai;
using BookStudio.Core.Prompts;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Tests.Prompts;

/// <summary>"Try it" in Settings runs a prompt like any paid call: behind the spending guard, with a cost row that
/// belongs to no book, and without changing the saved prompt.</summary>
public sealed class PromptTrialTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    private static PromptTemplate Draft(PromptTemplate saved, string text) => new()
    {
        Key = saved.Key,
        Version = saved.Version,
        Text = text,
        OutputFormat = saved.OutputFormat,
        SampleValues = saved.SampleValues,
        JsonSchema = saved.JsonSchema,
        SystemText = saved.SystemText,
        Active = false,
    };

    [Fact]
    public async Task A_try_uses_the_unsaved_wording_and_writes_a_cost_row_with_no_book()
    {
        await using var services = new TestServices(database, new() { ["Ai:FakeCostUsd"] = "0.01" });
        using var scope = services.Scope();
        var library = services.Get<PromptLibrary>(scope);
        await library.SeedAsync();
        var saved = (await library.ListActiveAsync()).Single(p => p.Key == "colouring.page-list");

        var draft = Draft(saved, saved.Text + " Keep every subject very simple.");
        var trial = services.Get<PromptTrial>(scope);
        var estimate = await trial.EstimateInrAsync(draft);
        var result = await trial.RunAsync(draft);

        Assert.True(estimate > 0);
        Assert.Contains("Keep every subject very simple.", result.Prompt);
        Assert.Empty(result.Problems);
        Assert.NotNull(result.Answer);

        var cost = await services.Db(scope).Costs.SingleAsync();
        Assert.Null(cost.BookId);
        Assert.Equal("prompt test: colouring.page-list", cost.Purpose);
        Assert.Equal(cost.AmountInr, result.CostInr);

        var active = (await library.ListActiveAsync()).Single(p => p.Key == "colouring.page-list");
        Assert.Equal(saved.Version, active.Version);
        Assert.Equal(saved.Text, active.Text);
    }

    [Fact]
    public async Task A_try_is_stopped_by_the_monthly_limit()
    {
        await using var services = new TestServices(database, new()
        {
            ["Ai:FakeCostUsd"] = "1",            // ₹90 a call
            ["Spending:MonthlyLimitInr"] = "50",
        });
        using var scope = services.Scope();
        var library = services.Get<PromptLibrary>(scope);
        await library.SeedAsync();
        var saved = (await library.ListActiveAsync()).Single(p => p.Key == "colouring.page-list");

        await Assert.ThrowsAsync<InvalidOperationException>(() => services.Get<PromptTrial>(scope).RunAsync(saved));
        Assert.Empty(await services.Db(scope).Costs.Where(c => !c.Purpose.EndsWith(AiGateway.ReservedMark)).ToListAsync());
    }

    [Fact]
    public async Task A_picture_prompt_saves_its_picture_for_the_owner_to_see()
    {
        await using var services = new TestServices(database);
        using var scope = services.Scope();
        var library = services.Get<PromptLibrary>(scope);
        await library.SeedAsync();
        var picture = (await library.ListActiveAsync()).First(p => p.OutputFormat == PromptOutputFormats.Image);

        var result = await services.Get<PromptTrial>(scope).RunAsync(picture);

        Assert.NotNull(result.PicturePath);
        Assert.StartsWith("prompt-tests/", result.PicturePath);
        Assert.True(File.Exists(Path.Combine(services.FilesRoot, result.PicturePath)));
    }

    [Fact]
    public async Task A_prompt_that_is_only_part_of_another_cannot_be_tried()
    {
        var piece = new PromptTemplate { Key = "colouring.redraw-note", Text = "Fix: {problem}", OutputFormat = PromptOutputFormats.Text };
        Assert.False(PromptTrial.CanTry(piece));
        await using var services = new TestServices(database);
        using var scope = services.Scope();
        await Assert.ThrowsAsync<InvalidOperationException>(() => services.Get<PromptTrial>(scope).RunAsync(piece));
    }

    [Fact]
    public void Samples_fill_every_placeholder_even_without_a_sample()
    {
        var template = new PromptTemplate { Key = "x", Text = "A {theme} book in {{Language}}", SampleValues = """{"theme":"kites"}""" };
        var samples = PromptTrial.Samples(template);
        Assert.Equal("kites", samples["theme"]);
        Assert.Equal("", samples["Language"]);
    }
}
