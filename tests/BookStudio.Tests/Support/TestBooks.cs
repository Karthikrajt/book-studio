using BookStudio.Core.Books;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Prompts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Support;

/// <summary>Books at a given step, made with the fake AI, for tests of later phases.</summary>
public static class TestBooks
{
    /// <summary>A 10-page colouring book waiting at Gate 2.</summary>
    public static async Task<Guid> DraftAsync(TestServices services, int pages = 10)
    {
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SeedAsync();
        }

        Guid bookId;
        using (var scope = services.Scope())
        {
            bookId = (await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
                new NewIdea(BookType.Colouring, "Farm animals for toddlers", "", "farm animals", "3-6", pages, "Farm Friends", null), "owner")).Id;
            await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(bookId, null);
        }

        using (var scope = services.Scope())
        {
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(bookId, "owner", null);
            await services.Get<ColouringGenerator>(scope).GenerateAsync(bookId);
        }

        services.Clock.Advance(TimeSpan.FromMinutes(1));
        return bookId;
    }

    public static Task<Book> LoadAsync(TestServices services, IServiceScope scope, Guid id) =>
        services.Db(scope).Books
            .Include(b => b.Versions).ThenInclude(v => v.Pages).ThenInclude(p => p.Image)
            .Include(b => b.Listings).Include(b => b.Approvals)
            .AsSplitQuery().SingleAsync(b => b.Id == id);
}
