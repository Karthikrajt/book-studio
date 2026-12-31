using BookStudio.Core.Activities;
using BookStudio.Core.Books;

namespace BookStudio.Infrastructure.Colouring;

/// <summary>Puzzle books (Phase 56): word searches, number sudoku and mazes. Not built yet.</summary>
public sealed partial class ColouringGenerator
{
    private static Task PlanPuzzleBookAsync(Book book, string? note, CancellationToken cancellationToken) => throw NotReady(MadeBookKind.Puzzles);
}
