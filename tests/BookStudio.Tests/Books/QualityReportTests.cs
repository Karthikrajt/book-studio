using BookStudio.Core.Books;
using BookStudio.Infrastructure.Books;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Tests.Books;

/// <summary>Phase 8: the quality report and the owner's override of a failed check.</summary>
public sealed class QualityReportTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    private static Page Page(int n, string subject, bool drawn = true, params PageCheck[] checks) =>
        new() { Number = n, Subject = subject, ImageAssetId = drawn ? Guid.NewGuid() : null, Checks = [.. checks] };

    [Fact]
    public void A_clean_book_passes()
    {
        var pages = new[] { Page(1, "cow", checks: new PageCheck { Name = "Closed shapes", Passed = true }), Page(2, "hen", checks: new PageCheck { Name = "Closed shapes", Passed = true }) };
        var drawings = new[] { new DrawingFacts(1, "A", 2100, 2850), new DrawingFacts(2, "B", 2100, 2850) };
        Assert.Equal(QualityLevel.Pass, QualityReport.Build(pages, drawings, [new PageCheck { Name = "Interior page count", Passed = true }]).Overall);
    }

    [Fact]
    public void Missing_drawings_and_failed_print_checks_fail()
    {
        var report = QualityReport.Build([Page(1, "cow", drawn: false)], [], [new PageCheck { Name = "Cover size", Passed = false, Detail = "wrong" }]);
        Assert.Equal(QualityLevel.Failed, report.Overall);
        Assert.Contains(report.Items, i => i.Name == "Every page has a drawing" && i.Level == QualityLevel.Failed);
        Assert.Contains(report.Items, i => i.Area == "Print files" && i.Level == QualityLevel.Failed);
    }

    [Fact]
    public void Repeats_and_soft_pictures_are_warnings()
    {
        var pages = new[] { Page(1, "Cow"), Page(2, "cow ") };
        var drawings = new[] { new DrawingFacts(1, "SAME", 2100, 2850), new DrawingFacts(2, "SAME", 512, 768) };
        var report = QualityReport.Build(pages, drawings, []);
        Assert.Contains(report.Items, i => i.Name == "Same picture twice" && i.Level == QualityLevel.Warning);
        Assert.Contains(report.Items, i => i.Name == "Same subject twice" && i.Level == QualityLevel.Warning);
        Assert.Contains(report.Items, i => i.Name == "Sharpness" && i.Page == 2 && i.Level == QualityLevel.Warning);
    }

    [Fact]
    public void An_accepted_check_becomes_a_warning_and_the_page_is_not_flagged()
    {
        var check = new PageCheck { Name = "No grey shading", Passed = false, Overridden = true, OverrideNote = "soft shading is fine" };
        var page = Page(1, "cow", checks: check);
        Assert.False(page.Flagged);
        var item = Assert.Single(QualityReport.Build([page], [], []).Items, i => i.Name == "No grey shading");
        Assert.Equal(QualityLevel.Warning, item.Level);
    }

    [Fact]
    public void Safety_checks_cannot_be_accepted() =>
        Assert.False(new PageCheck { Name = "Safe subject", Passed = false }.CanOverride);

    [Fact]
    public async Task The_owner_accepts_a_failed_check_with_a_note_and_it_is_logged()
    {
        await using var services = new TestServices(database);
        var bookId = await TestBooks.DraftAsync(services);
        using (var scope = services.Scope())
        {
            var book = await TestBooks.LoadAsync(services, scope, bookId);
            var page = book.CurrentVersion!.Pages.Single(p => p.Number == 3);
            page.Checks = [.. page.Checks, new PageCheck { Name = "Enough white space", Passed = false, Detail = "Too dark" }];
            await services.Db(scope).SaveChangesAsync();
        }

        using (var scope = services.Scope())
        {
            var editor = services.Get<DraftEditor>(scope);
            await Assert.ThrowsAsync<InvalidOperationException>(() => editor.OverrideCheckAsync(bookId, 3, "Enough white space", " ", "owner", 4));
            await editor.OverrideCheckAsync(bookId, 3, "Enough white space", "Night scene, meant to be dark", "owner", 4);
        }

        using (var scope = services.Scope())
        {
            var book = await TestBooks.LoadAsync(services, scope, bookId);
            var page = book.CurrentVersion!.Pages.Single(p => p.Number == 3);
            Assert.False(page.Flagged);
            Assert.Contains(page.Checks, c => c.Overridden && c.OverrideNote == "Night scene, meant to be dark");
            Assert.Contains(await services.Db(scope).HumanEdits.Select(e => e.Field).ToListAsync(), f => f == "Check accepted: Enough white space");
            var report = await services.Get<QualityReporter>(scope).BuildAsync(book.CurrentVersion!);
            Assert.Contains(report.Items, i => i.Overridden && i.Page == 3);
            Assert.DoesNotContain(report.Items, i => i.Area == "Print files" && i.Level == QualityLevel.Failed);
        }
    }
}
