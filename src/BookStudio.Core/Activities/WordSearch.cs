namespace BookStudio.Core.Activities;

/// <summary>A word placed in a word search: its first letter and its direction.</summary>
public sealed record PlacedWord(string Word, int X, int Y, int Dx, int Dy);

/// <summary>A word search: a square of capital letters with the theme words hidden across, down and (for older
/// children) diagonally, never backwards.</summary>
public sealed class WordSearch
{
    public int Size { get; }
    public char[,] Grid { get; }
    public List<PlacedWord> Words { get; } = [];
    public bool Diagonals { get; }

    private WordSearch(int size, bool diagonals)
    {
        Size = size;
        Diagonals = diagonals;
        Grid = new char[size, size];
    }

    private const string Letters = "ABCDEFGHIJKLMNOPRSTUWY";

    /// <summary>A word as it goes into the grid: capital English letters only.</summary>
    public static string Clean(string word) => new(word.ToUpperInvariant().Where(c => c is >= 'A' and <= 'Z').ToArray());

    private IEnumerable<(int Dx, int Dy)> Directions()
    {
        yield return (1, 0);
        yield return (0, 1);
        if (Diagonals)
        {
            yield return (1, 1);
        }
    }

    /// <summary>Places as many of <paramref name="words"/> as fit (up to <paramref name="maxWords"/>), longest first,
    /// then fills the rest with random letters. Tries other seeds until every placed word can be found exactly once.</summary>
    public static WordSearch Make(IEnumerable<string> words, int size, int maxWords, bool diagonals, int seed)
    {
        var clean = words.Select(Clean).Where(w => w.Length >= 2 && w.Length <= size).Distinct().Take(maxWords * 2).ToList();
        WordSearch? best = null;
        for (var attempt = 0; attempt < 30; attempt++)
        {
            var puzzle = TryMake(clean, size, maxWords, diagonals, seed + attempt * 7919);
            if (puzzle.Works() && (best is null || puzzle.Words.Count > best.Words.Count))
            {
                best = puzzle;
                if (puzzle.Words.Count >= Math.Min(maxWords, clean.Count))
                {
                    break;
                }
            }
        }

        return best ?? TryMake([], size, 0, diagonals, seed);
    }

    private static WordSearch TryMake(List<string> words, int size, int maxWords, bool diagonals, int seed)
    {
        var random = new Random(seed);
        var puzzle = new WordSearch(size, diagonals);
        foreach (var word in words.OrderByDescending(w => w.Length))
        {
            if (puzzle.Words.Count >= maxWords)
            {
                break;
            }

            var directions = puzzle.Directions().ToList();
            for (var tries = 0; tries < 200; tries++)
            {
                var (dx, dy) = directions[random.Next(directions.Count)];
                var x = random.Next(size - (dx == 0 ? 0 : word.Length - 1));
                var y = random.Next(size - (dy == 0 ? 0 : word.Length - 1));
                if (puzzle.Fits(word, x, y, dx, dy))
                {
                    for (var i = 0; i < word.Length; i++)
                    {
                        puzzle.Grid[x + i * dx, y + i * dy] = word[i];
                    }

                    puzzle.Words.Add(new PlacedWord(word, x, y, dx, dy));
                    break;
                }
            }
        }

        for (var x = 0; x < size; x++)
        {
            for (var y = 0; y < size; y++)
            {
                if (puzzle.Grid[x, y] == '\0')
                {
                    puzzle.Grid[x, y] = Letters[random.Next(Letters.Length)];
                }
            }
        }

        return puzzle;
    }

    private bool Fits(string word, int x, int y, int dx, int dy)
    {
        for (var i = 0; i < word.Length; i++)
        {
            var (cx, cy) = (x + i * dx, y + i * dy);
            if (cx < 0 || cy < 0 || cx >= Size || cy >= Size)
            {
                return false;
            }

            var c = Grid[cx, cy];
            if (c != '\0' && c != word[i])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>How many times a word can be read in the grid in the puzzle's directions.</summary>
    public int Count(string word)
    {
        var count = 0;
        foreach (var (dx, dy) in Directions())
        {
            for (var x = 0; x < Size; x++)
            {
                for (var y = 0; y < Size; y++)
                {
                    var ok = true;
                    for (var i = 0; i < word.Length && ok; i++)
                    {
                        var (cx, cy) = (x + i * dx, y + i * dy);
                        ok = cx < Size && cy < Size && Grid[cx, cy] == word[i];
                    }

                    if (ok)
                    {
                        count++;
                    }
                }
            }
        }

        return count;
    }

    /// <summary>The proof: every hidden word can be found, exactly once.</summary>
    public bool Works() => Words.All(w => Count(w.Word) == 1);
}
