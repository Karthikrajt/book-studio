namespace BookStudio.Core.Books;

/// <summary>The rules for "how to draw" books: each page teaches one simple drawing in numbered steps, from one AI
/// step sheet that the app cuts into panels, with a "Now you try!" box below. Younger children get fewer steps and a
/// dotted copy of the finished drawing to trace.</summary>
public static class HowToDraw
{
    /// <summary>The youngest age (from an age range such as "3-6"), or null when it can't be read.</summary>
    public static int? YoungestAge(string? ageRange)
    {
        var digits = new string((ageRange ?? "").TrimStart().TakeWhile(char.IsDigit).ToArray());
        return int.TryParse(digits, out var age) ? age : null;
    }

    /// <summary>True for books whose youngest readers are 5 or under.</summary>
    public static bool ForYoungChildren(string? ageRange) => YoungestAge(ageRange) is { } age && age <= 5;

    /// <summary>Steps per drawing: 4 for young children, 6 for older ones.</summary>
    public static int Steps(string? ageRange) => ForYoungChildren(ageRange) ? 4 : 6;

    /// <summary>The panel grid of a step sheet: two columns, as many rows as needed.</summary>
    public static (int Columns, int Rows) Grid(int steps) => (2, Math.Max(1, (steps + 1) / 2));
}
