using BookStudio.Core.Activities;
using BookStudio.Core.Books;

namespace BookStudio.Infrastructure.Colouring;

/// <summary>Learning books (Phase 55): letters, numbers and first words to trace. Not built yet.</summary>
public sealed partial class ColouringGenerator
{
    private static Task PlanLearningBookAsync(Book book, string? note, CancellationToken cancellationToken) => throw NotReady(MadeBookKind.Learning);
}
