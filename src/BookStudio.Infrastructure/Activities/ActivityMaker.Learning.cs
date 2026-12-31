using BookStudio.Core.Activities;

namespace BookStudio.Infrastructure.Activities;

/// <summary>The pages of a learning book (Phase 55): letters, numbers and words to trace, and letters to match with their
/// pictures. Every letter and number comes from <see cref="LetterStrokes"/>.</summary>
public static partial class ActivityMaker
{
    private static (string Puzzle, string? Answer, bool Works, string Proof) MakeLearningPage(ActivityInput input, int seed)
    {
        var spec = input.Spec;
        var words = spec.Words;
        var places = spec.Pictures ?? [];
        if (places.Count == 0 || places.Any(p => p < 0 || p >= input.Stickers.Count))
        {
            return (Empty(), null, false, "A small picture for this page is missing.");
        }

        if (words.Count == 0 || words.Any(w => w.Length == 0 || w.Any(c => !LetterStrokes.Characters.Contains(c))))
        {
            return (Empty(), null, false, "This page has a letter the app can't draw.");
        }

        var pictures = places.Select(p => input.Stickers[p]).ToList();
        switch (spec.Kind)
        {
            case ActivityKind.TraceLetter when words[0].Length == 1 && words.Count == 2:
            {
                var fits = LearningRules.Fits(words[0][0], words[1]);
                return (ActivitySvg.TraceLetter(words[0], pictures[0]), null, fits,
                    fits ? $"The letter {words[0]} with \"{words[1]}\"." : $"\"{words[1]}\" doesn't start with {words[0]}.");
            }

            case ActivityKind.TraceNumber when int.TryParse(words[0], out var number) && number is >= 1 and <= LearningRules.LastNumber:
                return (ActivitySvg.TraceNumber(number, pictures[0]), null, true, $"The number {number} with {number} picture{(number == 1 ? "" : "s")} to count.");

            case ActivityKind.TraceWords when words.Count == pictures.Count:
                return (ActivitySvg.TraceWords(words, pictures), null, true, $"{words.Count} words, each beside its picture.");

            case ActivityKind.MatchLetters when words.Count == pictures.Count && words.Distinct().Count() == words.Count && places.Distinct().Count() == places.Count:
            {
                var random = new Random(seed);
                var order = Enumerable.Range(0, words.Count).ToList();
                do
                {
                    order = [.. order.OrderBy(_ => random.Next())];
                }
                while (words.Count > 2 && order.Where((o, i) => o == i).Count() > 1);

                var (puzzle, answer) = ActivitySvg.MatchLetters(words, pictures, order);
                return (puzzle, answer, true, $"{words.Count} letters, each with one picture.");
            }

            default:
                return (Empty(), null, false, "This page doesn't have the words it needs.");
        }
    }
}
