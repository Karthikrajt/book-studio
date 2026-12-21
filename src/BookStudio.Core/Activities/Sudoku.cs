namespace BookStudio.Core.Activities;

/// <summary>A picture sudoku: 4 × 4 (boxes of 2 × 2) or 6 × 6 (boxes 3 across, 2 down). Each number 1..N stands
/// for one sticker picture. Empty cells are 0. Always exactly one answer.</summary>
public sealed class Sudoku
{
    public int Size { get; }
    public int BoxWidth { get; }
    public int BoxHeight { get; }
    public int[,] Solution { get; }
    public int[,] Puzzle { get; }

    private Sudoku(int size)
    {
        Size = size;
        (BoxWidth, BoxHeight) = size == 6 ? (3, 2) : (2, 2);
        Solution = new int[size, size];
        Puzzle = new int[size, size];
    }

    public static Sudoku Make(int size, int seed)
    {
        size = size == 6 ? 6 : 4;
        var s = new Sudoku(size);
        var random = new Random(seed);

        // A valid grid from the standard pattern, then shuffled symbols, rows within bands and columns within stacks.
        var symbols = Enumerable.Range(1, size).OrderBy(_ => random.Next()).ToArray();
        var rows = Bands(size, s.BoxHeight, random);
        var cols = Bands(size, s.BoxWidth, random);
        for (var r = 0; r < size; r++)
        {
            for (var c = 0; c < size; c++)
            {
                var (rr, cc) = (rows[r], cols[c]);
                var value = (s.BoxWidth * (rr % s.BoxHeight) + rr / s.BoxHeight + cc) % size;
                s.Solution[c, r] = symbols[value];
            }
        }

        Array.Copy(s.Solution, s.Puzzle, s.Solution.Length);
        // Take cells away while the answer stays the only one, down to a number of clues that suits the size.
        var keep = size == 4 ? 7 : 16;
        var clues = size * size;
        foreach (var cell in Enumerable.Range(0, size * size).OrderBy(_ => random.Next()))
        {
            if (clues <= keep)
            {
                break;
            }

            var (x, y) = (cell % size, cell / size);
            var old = s.Puzzle[x, y];
            s.Puzzle[x, y] = 0;
            if (s.CountSolutions(2) != 1)
            {
                s.Puzzle[x, y] = old;
            }
            else
            {
                clues--;
            }
        }

        return s;
    }

    private static int[] Bands(int size, int band, Random random)
    {
        var groups = Enumerable.Range(0, size / band).OrderBy(_ => random.Next()).ToList();
        return groups.SelectMany(g => Enumerable.Range(g * band, band).OrderBy(_ => random.Next())).ToArray();
    }

    /// <summary>How many ways the puzzle can be finished, counting no further than <paramref name="limit"/>.</summary>
    public int CountSolutions(int limit = 2)
    {
        var grid = (int[,])Puzzle.Clone();
        var count = 0;
        Search(grid, ref count, limit);
        return count;
    }

    private void Search(int[,] grid, ref int count, int limit)
    {
        for (var i = 0; i < Size * Size; i++)
        {
            var (x, y) = (i % Size, i / Size);
            if (grid[x, y] != 0)
            {
                continue;
            }

            for (var v = 1; v <= Size && count < limit; v++)
            {
                if (Allowed(grid, x, y, v))
                {
                    grid[x, y] = v;
                    Search(grid, ref count, limit);
                    grid[x, y] = 0;
                }
            }

            return;
        }

        count++;
    }

    private bool Allowed(int[,] grid, int x, int y, int v)
    {
        for (var i = 0; i < Size; i++)
        {
            if (grid[i, y] == v || grid[x, i] == v)
            {
                return false;
            }
        }

        var (bx, by) = (x / BoxWidth * BoxWidth, y / BoxHeight * BoxHeight);
        for (var dx = 0; dx < BoxWidth; dx++)
        {
            for (var dy = 0; dy < BoxHeight; dy++)
            {
                if (grid[bx + dx, by + dy] == v)
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>The proof: the answer is a correct grid, agrees with every clue, and is the only answer.</summary>
    public bool Works()
    {
        for (var x = 0; x < Size; x++)
        {
            for (var y = 0; y < Size; y++)
            {
                var v = Solution[x, y];
                Solution[x, y] = 0;
                var ok = Allowed(Solution, x, y, v);
                Solution[x, y] = v;
                if (!ok || (Puzzle[x, y] != 0 && Puzzle[x, y] != v))
                {
                    return false;
                }
            }
        }

        return CountSolutions(2) == 1;
    }
}
