namespace BookStudio.Core.Activities;

/// <summary>A square-celled maze with one path between any two cells (a "perfect" maze), entered at the top-left
/// cell and left at the bottom-right one.</summary>
public sealed class Maze
{
    public int Columns { get; }
    public int Rows { get; }

    /// <summary>True when there is no wall between cell (x, y) and the cell to its right.</summary>
    public bool[,] OpenRight { get; }

    /// <summary>True when there is no wall between cell (x, y) and the cell below it.</summary>
    public bool[,] OpenDown { get; }

    private Maze(int columns, int rows)
    {
        Columns = columns;
        Rows = rows;
        OpenRight = new bool[columns, rows];
        OpenDown = new bool[columns, rows];
    }

    /// <summary>Makes a maze by a random depth-first walk (long, winding paths children enjoy).</summary>
    public static Maze Make(int columns, int rows, int seed)
    {
        columns = Math.Clamp(columns, 2, 60);
        rows = Math.Clamp(rows, 2, 60);
        var maze = new Maze(columns, rows);
        var random = new Random(seed);
        var seen = new bool[columns, rows];
        var stack = new Stack<(int X, int Y)>();
        stack.Push((0, 0));
        seen[0, 0] = true;
        while (stack.Count > 0)
        {
            var (x, y) = stack.Peek();
            var next = Neighbours(x, y, columns, rows).Where(n => !seen[n.X, n.Y]).ToList();
            if (next.Count == 0)
            {
                stack.Pop();
                continue;
            }

            var (nx, ny) = next[random.Next(next.Count)];
            maze.Open(x, y, nx, ny);
            seen[nx, ny] = true;
            stack.Push((nx, ny));
        }

        return maze;
    }

    private void Open(int x, int y, int nx, int ny)
    {
        if (nx == x + 1) OpenRight[x, y] = true;
        else if (nx == x - 1) OpenRight[nx, y] = true;
        else if (ny == y + 1) OpenDown[x, y] = true;
        else OpenDown[x, ny] = true;
    }

    private static IEnumerable<(int X, int Y)> Neighbours(int x, int y, int columns, int rows)
    {
        if (x > 0) yield return (x - 1, y);
        if (x < columns - 1) yield return (x + 1, y);
        if (y > 0) yield return (x, y - 1);
        if (y < rows - 1) yield return (x, y + 1);
    }

    /// <summary>True when cells (x, y) and (nx, ny) are side by side with no wall between them.</summary>
    public bool Connected(int x, int y, int nx, int ny) =>
        (nx == x + 1 && ny == y && OpenRight[x, y]) || (nx == x - 1 && ny == y && OpenRight[nx, y])
        || (ny == y + 1 && nx == x && OpenDown[x, y]) || (ny == y - 1 && nx == x && OpenDown[x, ny]);

    /// <summary>The path from the entrance (top-left) to the exit (bottom-right), cell by cell.</summary>
    public List<(int X, int Y)> Solve()
    {
        var from = new (int X, int Y)?[Columns, Rows];
        var seen = new bool[Columns, Rows];
        var queue = new Queue<(int X, int Y)>();
        queue.Enqueue((0, 0));
        seen[0, 0] = true;
        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            foreach (var (nx, ny) in Neighbours(x, y, Columns, Rows))
            {
                if (!seen[nx, ny] && Connected(x, y, nx, ny))
                {
                    seen[nx, ny] = true;
                    from[nx, ny] = (x, y);
                    queue.Enqueue((nx, ny));
                }
            }
        }

        if (!seen[Columns - 1, Rows - 1])
        {
            return [];
        }

        var path = new List<(int X, int Y)>();
        (int X, int Y)? at = (Columns - 1, Rows - 1);
        while (at is { } cell)
        {
            path.Add(cell);
            at = from[cell.X, cell.Y];
        }

        path.Reverse();
        return path;
    }

    /// <summary>The proof: every cell can be reached and there are no loops (openings = cells − 1), so exactly one
    /// path leads from the entrance to the exit.</summary>
    public bool HasOnePath()
    {
        var openings = 0;
        for (var x = 0; x < Columns; x++)
        {
            for (var y = 0; y < Rows; y++)
            {
                openings += (OpenRight[x, y] ? 1 : 0) + (OpenDown[x, y] ? 1 : 0);
            }
        }

        if (openings != Columns * Rows - 1)
        {
            return false;
        }

        // Every cell reachable from the entrance.
        var seen = new bool[Columns, Rows];
        var stack = new Stack<(int X, int Y)>();
        stack.Push((0, 0));
        seen[0, 0] = true;
        var count = 1;
        while (stack.Count > 0)
        {
            var (x, y) = stack.Pop();
            foreach (var (nx, ny) in Neighbours(x, y, Columns, Rows))
            {
                if (!seen[nx, ny] && Connected(x, y, nx, ny))
                {
                    seen[nx, ny] = true;
                    count++;
                    stack.Push((nx, ny));
                }
            }
        }

        return count == Columns * Rows;
    }
}
