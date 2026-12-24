using System.Text.Json;
using BookStudio.Core.Books;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Books;

/// <summary>The blind comparison of the picture test (Phase 25, step 8): the owner says which picture is better before
/// the app says which set it came from. The answers are kept in the settings table.</summary>
public sealed class PictureTestResults(BookStudioDbContext db, PictureTest test, AppSettings settings)
{
    private const string AnswersKey = "PictureTest:Answers";

    /// <summary>The books that are finished in both sets, for "before" and "after" and for the two drawing models.</summary>
    public async Task<List<PictureTestComparison>> ComparisonsAsync(CancellationToken cancellationToken = default)
    {
        var sets = new Dictionary<string, List<Book>>();
        foreach (var set in new[] { PictureTest.Before, PictureTest.After, PictureTest.Finer })
        {
            sets[set] = [.. (await test.BooksAsync(set, cancellationToken)).Where(PictureTest.IsDone)];
        }

        var list = new List<PictureTestComparison>();
        foreach (var (first, second) in new[] { (PictureTest.Before, PictureTest.After), (PictureTest.After, PictureTest.Finer) })
        {
            foreach (var script in PictureTest.ScriptsOf(second))
            {
                if (sets[first].FirstOrDefault(b => b.CreatedBy == PictureTest.MarkerFor(first, script.Key)) is { } a
                    && sets[second].FirstOrDefault(b => b.CreatedBy == PictureTest.MarkerFor(second, script.Key)) is { } b)
                {
                    // The last digit of the newer book's random id decides the side, so it never changes.
                    list.Add(new(first, second, script, a, b, FirstOnLeft: (b.Id.ToByteArray()[15] & 1) == 0));
                }
            }
        }

        return list;
    }

    public async Task<Dictionary<string, string>> AnswersAsync(CancellationToken cancellationToken = default) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(await settings.GetAsync(AnswersKey, "{}", cancellationToken)) ?? [];

    /// <summary>Keeps one answer: a set's letter, or <see cref="PictureTestComparison.Same"/>.</summary>
    public async Task AnswerAsync(PictureTestComparison comparison, int question, string answer, CancellationToken cancellationToken = default)
    {
        if (!comparison.Questions.Contains(question) || (answer != comparison.First && answer != comparison.Second && answer != PictureTestComparison.Same))
        {
            throw new InvalidOperationException("That answer does not belong to this question.");
        }

        var answers = await AnswersAsync(cancellationToken);
        answers[comparison.Key(question)] = answer;
        await settings.SetAsync(AnswersKey, JsonSerializer.Serialize(answers), cancellationToken);
        await settings.SaveAsync(cancellationToken);
    }

    /// <summary>Cost, time and checks of a set's given books.</summary>
    public async Task<PictureTestFacts> FactsAsync(string set, IReadOnlyCollection<Book> books, CancellationToken cancellationToken = default)
    {
        var ids = books.Select(b => b.Id).ToList();
        var paid = await db.Costs.Where(c => c.BookId != null && ids.Contains(c.BookId.Value)).SumAsync(c => c.AmountInr, cancellationToken);
        var pictures = await db.Assets.AsNoTracking().Where(a => a.BookId != null && ids.Contains(a.BookId.Value)).ToListAsync(cancellationToken);
        var seconds = pictures.Select(a => a.Generation?.Seconds ?? 0).Where(s => s > 0).ToList();
        var pages = books.SelectMany(b => b.CurrentVersion?.Pages ?? []).Where(p => p.Checks.Count > 0).ToList();
        return new(set, pictures.Count, paid, seconds.Count == 0 ? 0 : seconds.Average(), pages.Count(p => !p.Flagged), pages.Count);
    }
}
