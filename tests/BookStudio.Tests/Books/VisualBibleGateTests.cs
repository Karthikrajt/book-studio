using BookStudio.Core.Books;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Tests.Books;

/// <summary>At Gate 1 the owner can edit the look of the book (a new version and a human edit) or ask for a new one
/// (one guarded call, the page list stays). After Gate 1 the look can't change.</summary>
public sealed class VisualBibleGateTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    private static async Task<Guid> PrepareAsync(TestServices services)
    {
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();
        var id = (await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
            new NewIdea(BookType.Colouring, "Kites", "", "kites", "4-8", 10, null, null), "owner")).Id;
        await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(id, null);
        return id;
    }

    private static async Task<Book> LoadAsync(TestServices services, Guid id)
    {
        using var scope = services.Scope();
        return await services.Db(scope).Books.Include(b => b.Versions).ThenInclude(v => v.Pages).AsSplitQuery().FirstAsync(b => b.Id == id);
    }

    [Fact]
    public async Task An_edit_makes_a_new_version_and_records_the_owners_change()
    {
        await using var services = new TestServices(database);
        var id = await PrepareAsync(services);
        var before = (await LoadAsync(services, id)).CurrentVersion!;

        using (var scope = services.Scope())
        {
            var edited = before.VisualBible! with { Style = "Soft, baby-like shapes", Rules = ["Big round eyes"] };
            await services.Get<BookWorkflow>(scope).SaveVisualBibleAsync(id, edited, "owner", seconds: 42);
        }

        var book = await LoadAsync(services, id);
        var after = book.CurrentVersion!;
        Assert.Equal(before.Number + 1, after.Number);
        Assert.Equal("Soft, baby-like shapes", after.VisualBible!.Style);
        Assert.Equal(["Big round eyes"], after.VisualBible.Rules);
        Assert.Equal(before.Pages.Select(p => p.Subject), after.Pages.OrderBy(p => p.Number).Select(p => p.Subject));
        Assert.Equal(before.VisualBibleJson, book.Versions.Single(v => v.Number == before.Number).VisualBibleJson);

        using var check = services.Scope();
        var edit = await services.Db(check).HumanEdits.SingleAsync(e => e.BookId == id);
        Assert.Equal(("Visual bible", after.Id, 42, "owner"), (edit.Field, edit.BookVersionId, edit.Seconds, edit.By));
        Assert.Contains("Soft, baby-like shapes", edit.After);
        Assert.DoesNotContain("Soft, baby-like shapes", edit.Before);
    }

    [Fact]
    public async Task Saving_the_same_look_changes_nothing()
    {
        await using var services = new TestServices(database);
        var id = await PrepareAsync(services);
        var before = (await LoadAsync(services, id)).CurrentVersion!;

        using (var scope = services.Scope())
        {
            await services.Get<BookWorkflow>(scope).SaveVisualBibleAsync(id, before.VisualBible!, "owner");
        }

        Assert.Equal(before.Number, (await LoadAsync(services, id)).CurrentVersion!.Number);
    }

    [Fact]
    public async Task A_new_look_is_one_call_and_keeps_the_page_list()
    {
        await using var services = new TestServices(database);
        var id = await PrepareAsync(services);
        var before = (await LoadAsync(services, id)).CurrentVersion!;

        using (var scope = services.Scope())
        {
            await services.Get<BookWorkflow>(scope).RedoVisualBibleAsync(id, "owner", "softer");
            Assert.Contains("RedoVisualBible", services.Jobs.Names);
            await services.Get<ColouringGenerator>(scope).RedoVisualBibleAsync(id, "softer");
        }

        var book = await LoadAsync(services, id);
        Assert.Null(book.StatusNote);
        Assert.Equal(before.Number + 1, book.CurrentVersion!.Number);
        Assert.Equal(before.Pages.Select(p => p.Subject), book.CurrentVersion.Pages.OrderBy(p => p.Number).Select(p => p.Subject));
        Assert.NotNull(book.CurrentVersion.VisualBible);

        using var check = services.Scope();
        var purposes = await services.Db(check).Costs.Where(c => c.BookId == id).Select(c => c.Purpose).ToListAsync();
        Assert.Equal(2, purposes.Count(p => p == "visual bible"));
        Assert.Single(purposes, p => p == "page list");
    }

    [Fact]
    public async Task The_monthly_limit_stops_a_new_look_and_says_why()
    {
        await using var services = new TestServices(database, new()
        {
            ["Ai:FakeCostUsd"] = "1",            // ₹90 a call
            ["Spending:MonthlyLimitInr"] = "200", // page list and first look fit; a third call doesn't
            ["Spending:ColouringBookLimitInr"] = "1000",
        });
        var id = await PrepareAsync(services);
        var before = (await LoadAsync(services, id)).CurrentVersion!;

        using (var scope = services.Scope())
        {
            await services.Get<ColouringGenerator>(scope).RedoVisualBibleAsync(id, "softer");
        }

        var book = await LoadAsync(services, id);
        Assert.Equal(before.Number, book.CurrentVersion!.Number);
        Assert.StartsWith("Waiting:", book.StatusNote);
    }

    [Fact]
    public async Task The_look_cant_change_after_Gate_1_and_the_approval_names_its_version()
    {
        await using var services = new TestServices(database);
        var id = await PrepareAsync(services);
        var version = (await LoadAsync(services, id)).CurrentVersion!;

        using (var scope = services.Scope())
        {
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(id, "owner", null);
        }

        using (var scope = services.Scope())
        {
            var workflow = services.Get<BookWorkflow>(scope);
            await Assert.ThrowsAsync<InvalidOperationException>(() => workflow.SaveVisualBibleAsync(id, version.VisualBible! with { Style = "x y z" }, "owner"));
            await Assert.ThrowsAsync<InvalidOperationException>(() => workflow.RedoVisualBibleAsync(id, "owner", null));
            var approval = await services.Db(scope).Approvals.SingleAsync(a => a.BookId == id && a.Gate == 1);
            Assert.Equal(version.Number, approval.VersionNumber);
        }
    }
}
