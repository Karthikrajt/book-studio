namespace BookStudio.Core.Activities;

/// <summary>One "What comes next?" row: the stickers shown in order, then a box for the next one.</summary>
public sealed record PatternRow(IReadOnlyList<int> Shown, int Answer);

/// <summary>A group in a counting page: which sticker, and how many of it are scattered on the page.</summary>
public sealed record CountGroup(int Sticker, int Count);

/// <summary>One sticker scattered on a counting page, with its centre and size as shares of the play area (0..1).</summary>
public sealed record PlacedSticker(int Sticker, double X, double Y, double Size);

/// <summary>A counting page: the groups to count and where each sticker sits.</summary>
public sealed record CountPuzzle(IReadOnlyList<CountGroup> Groups, IReadOnlyList<PlacedSticker> Placed)
{
    /// <summary>The proof: the scattered stickers match the counts, and no two overlap.</summary>
    public bool Works()
    {
        foreach (var g in Groups)
        {
            if (Placed.Count(p => p.Sticker == g.Sticker) != g.Count)
            {
                return false;
            }
        }

        for (var i = 0; i < Placed.Count; i++)
        {
            for (var j = i + 1; j < Placed.Count; j++)
            {
                var (a, b) = (Placed[i], Placed[j]);
                if (Math.Abs(a.X - b.X) < (a.Size + b.Size) / 2 && Math.Abs(a.Y - b.Y) < (a.Size + b.Size) / 2)
                {
                    return false;
                }
            }
        }

        return Placed.Count == Groups.Sum(g => g.Count);
    }
}

/// <summary>A "match the pairs" page: the left column of stickers, and the right column in another order. With
/// <see cref="Shadows"/> the right column shows black shadows to match.</summary>
public sealed record MatchPuzzle(IReadOnlyList<int> Left, IReadOnlyList<int> Right, bool Shadows)
{
    /// <summary>For each left row, the right row with the same sticker.</summary>
    public IReadOnlyList<int> Answer => Left.Select(l => Right.ToList().IndexOf(l)).ToList();

    /// <summary>The proof: the same stickers on both sides, each once, and none straight across (so there is a line to draw).</summary>
    public bool Works() =>
        Left.Count == Right.Count && Left.Count == Left.Distinct().Count() && Left.OrderBy(x => x).SequenceEqual(Right.OrderBy(x => x))
        && Left.Select((l, i) => Right[i] != l).All(x => x);
}

/// <summary>The kinds of line a child traces, easiest first.</summary>
public enum TraceShape
{
    Straight,
    Wave,
    Zigzag,
    Bumps,
    Loops,
    Steps,
}

/// <summary>One tracing row: a dotted line of <see cref="Shape"/> from one sticker to another.</summary>
public sealed record TraceRow(TraceShape Shape, int From, int To);

/// <summary>The app-made puzzles that use the book's stickers, each from a seed so the same seed makes the same page.</summary>
public static class SmallPuzzles
{
    /// <summary>Distinct sticker numbers (0-based places on the sticker sheet), picked by the seed.</summary>
    public static List<int> PickStickers(int count, int available, int seed, IReadOnlyCollection<int>? avoid = null)
    {
        var random = new Random(seed);
        var pool = Enumerable.Range(0, Math.Max(1, available)).Where(i => avoid is null || !avoid.Contains(i)).ToList();
        if (pool.Count == 0)
        {
            pool = Enumerable.Range(0, Math.Max(1, available)).ToList();
        }

        var picked = pool.OrderBy(_ => random.Next()).Take(count).ToList();
        while (picked.Count < count)
        {
            picked.Add(pool[picked.Count % pool.Count]);
        }

        return picked;
    }

    /// <summary>"What comes next?" rows. Young children get AB and AAB patterns; older ones also ABC and AABB.</summary>
    public static List<PatternRow> Patterns(int rows, IReadOnlyList<int> stickers, int age, int seed)
    {
        var random = new Random(seed);
        string[] shapes = age <= 4 ? ["AB", "AAB", "ABB"] : ["AB", "AAB", "ABB", "ABC", "AABB", "ABAC"];
        var result = new List<PatternRow>();
        for (var r = 0; r < rows; r++)
        {
            var shape = shapes[(r + random.Next(shapes.Length)) % shapes.Length];
            var letters = shape.Distinct().ToList();
            var chosen = stickers.OrderBy(_ => random.Next()).Take(letters.Count).ToList();
            if (chosen.Count < letters.Count)
            {
                continue;
            }

            // Two whole repeats at least, so there is only one way to read the pattern.
            var shownLength = Math.Max(shape.Length * 2, 5);
            var sequence = Enumerable.Range(0, shownLength + 1).Select(i => chosen[letters.IndexOf(shape[i % shape.Length])]).ToList();
            result.Add(new PatternRow(sequence.Take(shownLength).ToList(), sequence[shownLength]));
        }

        return result;
    }

    /// <summary>The proof for a pattern row: the shown stickers repeat with some period, and the answer continues it.</summary>
    public static bool PatternWorks(PatternRow row)
    {
        var shown = row.Shown;
        for (var p = 1; p <= shown.Count / 2; p++)
        {
            if (Enumerable.Range(p, shown.Count - p).All(i => shown[i] == shown[i - p]))
            {
                return p >= 2 && row.Answer == shown[shown.Count - p];
            }
        }

        return false;
    }

    /// <summary>A counting page: 2 or 3 kinds of sticker, each scattered 1..max times on a grid with a little jitter.</summary>
    public static CountPuzzle Count(IReadOnlyList<int> stickers, int age, int seed)
    {
        var random = new Random(seed);
        var kinds = Math.Min(stickers.Count, age <= 4 ? 2 : 3);
        var max = ActivityRules.MaxCount(age);
        var groups = new List<CountGroup>();
        var used = new HashSet<int>();
        for (var i = 0; i < kinds; i++)
        {
            int n;
            do
            {
                n = random.Next(2, max + 1);
            }
            while (used.Contains(n) && used.Count < max - 1);
            used.Add(n);
            groups.Add(new CountGroup(stickers[i], n));
        }

        // Slots on a grid, shuffled; each sticker in one slot, nudged a little so it looks scattered.
        var (columns, rows) = (6, 6);
        var cell = 1.0 / columns;
        var size = cell * 0.78;
        var slots = Enumerable.Range(0, columns * rows).OrderBy(_ => random.Next()).ToList();
        var placed = new List<PlacedSticker>();
        var s = 0;
        foreach (var g in groups)
        {
            for (var k = 0; k < g.Count; k++)
            {
                var slot = slots[s++];
                var jitter = (cell - size) / 2;
                var x = (slot % columns + 0.5) * cell + (random.NextDouble() * 2 - 1) * jitter * 0.9;
                var y = (slot / columns + 0.5) / rows + (random.NextDouble() * 2 - 1) * jitter * 0.9;
                placed.Add(new PlacedSticker(g.Sticker, x, y, size));
            }
        }

        return new CountPuzzle(groups, placed);
    }

    /// <summary>A matching page: <paramref name="pairs"/> stickers on the left, the same on the right in another
    /// order with none straight across. Shadows for ages 4 and up on every other page (by the seed).</summary>
    public static MatchPuzzle Match(IReadOnlyList<int> stickers, int pairs, int age, int seed)
    {
        var random = new Random(seed);
        var left = stickers.Take(pairs).ToList();
        var right = left.ToList();
        for (var tries = 0; tries < 100; tries++)
        {
            right = left.OrderBy(_ => random.Next()).ToList();
            if (left.Select((l, i) => right[i] != l).All(x => x))
            {
                break;
            }
        }

        if (left.Select((l, i) => right[i] == l).Any(x => x))
        {
            // Fall back to a rotation, which never leaves one straight across.
            right = left.Skip(1).Append(left[0]).ToList();
        }

        return new MatchPuzzle(left, right, age >= 4 && seed % 2 == 0);
    }

    /// <summary>Tracing rows from easy to harder, each from one sticker to another.</summary>
    public static List<TraceRow> Trace(int rows, IReadOnlyList<int> stickers, int age, int seed)
    {
        var random = new Random(seed);
        var shapes = (age <= 3 ? [TraceShape.Straight, TraceShape.Wave, TraceShape.Bumps, TraceShape.Zigzag]
            : Enum.GetValues<TraceShape>()).ToList();
        var start = random.Next(Math.Max(1, shapes.Count - rows + 1));
        return Enumerable.Range(0, rows).Select(i =>
        {
            var from = stickers[(2 * i) % stickers.Count];
            var to = stickers[(2 * i + 1) % stickers.Count];
            return new TraceRow(shapes[(start + i) % shapes.Count], from, to);
        }).ToList();
    }
}
