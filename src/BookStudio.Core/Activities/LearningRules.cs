using BookStudio.Core.Books;

namespace BookStudio.Core.Activities;

/// <summary>The parts of a learning book the owner ticks.</summary>
[Flags]
public enum LearningParts
{
    None = 0,
    Letters = 1,
    Numbers = 2,
    Words = 4,
    All = Letters | Numbers | Words,
}

/// <summary>One page of a learning book as the app plans it.</summary>
public sealed record LearningPage(string Name, string Instruction, ActivitySpec Spec);

/// <summary>Learning books (Phase 55): trace A to Z, the numbers 1 to 20 and first words. The app fixes every page; the AI
/// only suggests the words.</summary>
public static class LearningRules
{
    public const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    public const int LastNumber = 20;
    public const int WordsPerPage = 3;
    public const int LettersPerGame = 5;
    public const int LetterGames = 6;
    public const int WarmUps = 4;
    public const int CountingPages = 6;
    public const int MinWord = 2;
    public const int MaxWord = 8;

    /// <summary>The ages the book can be for; the first is the usual one.</summary>
    public static IReadOnlyList<string> Ages { get; } = ["3-5", "3-6", "5-7"];

    /// <summary>The words of a whole book: one for each letter, then ten more. Three sheets of small pictures.</summary>
    public const int AllWords = 36;

    /// <summary>The app's own words, used where the AI's word breaks a rule. The first 26 go with the alphabet.</summary>
    public static IReadOnlyList<string> OwnWords { get; } =
    [
        "apple", "bee", "cat", "duck", "egg", "fish", "goat", "hat", "igloo", "jug", "kite", "lion", "moon",
        "nest", "owl", "pig", "quilt", "ring", "sun", "tent", "umbrella", "van", "wheel", "fox", "yak", "zebra",
        "ball", "boat", "cup", "leaf", "star", "frog", "bird", "book", "key", "sock",
    ];

    /// <summary>More of the app's own words, for when one above is already in the book.</summary>
    private static readonly string[] SpareWords = ["tree", "bell", "drum", "cake", "door", "hen", "pen", "shell", "bus", "cow", "nut", "bed"];

    /// <summary>The parts kept in the book, or none when it isn't a learning book.</summary>
    public static LearningParts Parts(string? storyKind)
    {
        if (MadeBook.Of(BookType.Activity, storyKind) != MadeBookKind.Learning)
        {
            return LearningParts.None;
        }

        return MadeBook.Choices(storyKind).Aggregate(LearningParts.None, (parts, c) => parts | c switch
        {
            "letters" => LearningParts.Letters,
            "numbers" => LearningParts.Numbers,
            "words" => LearningParts.Words,
            _ => LearningParts.None,
        });
    }

    /// <summary>The text for <see cref="Book.StoryKind"/>. At least one part must be ticked.</summary>
    public static string Text(LearningParts parts) => (parts & LearningParts.All) == LearningParts.None
        ? throw new ArgumentException("Choose at least one part of the learning book.", nameof(parts))
        : MadeBook.Text(MadeBookKind.Learning, new[] { LearningParts.Letters, LearningParts.Numbers, LearningParts.Words }
            .Where(p => parts.HasFlag(p)).Select(p => p.ToString().ToLowerInvariant()));

    /// <summary>How many small pictures the book needs: whole sheets of <see cref="ActivityRules.Stickers"/>.</summary>
    public static int Pictures(LearningParts parts) => (parts & (LearningParts.Letters | LearningParts.Words)) != 0 ? AllWords : ActivityRules.Stickers;

    /// <summary>What the AI is asked for: one line for each word, with the rule of its place.</summary>
    public static string WordPlan(LearningParts parts)
    {
        var alphabet = Pictures(parts) == AllWords;
        return string.Join('\n', Enumerable.Range(0, Pictures(parts)).Select(i => $"{i + 1}: " + (!alphabet || i >= Alphabet.Length ? "any word on the theme"
            : Alphabet[i] == 'X' ? "starts or ends with x" : $"starts with {char.ToLowerInvariant(Alphabet[i])}")));
    }

    /// <summary>What a page is about, in a few words. No two pages of a book have the same.</summary>
    public static string Subject(LearningPage page, int number) => page.Spec.Kind switch
    {
        ActivityKind.TraceLetter => $"{(char.IsUpper(page.Spec.Words[0][0]) ? "Big" : "Small")} letter {page.Spec.Words[0]} with {page.Spec.Words[1]}",
        ActivityKind.TraceNumber => $"Number {page.Spec.Words[0]}",
        ActivityKind.TraceWords => $"Words {string.Join(", ", page.Spec.Words)}",
        ActivityKind.MatchLetters => $"Match the letters {string.Join(", ", page.Spec.Words)}",
        _ => $"{page.Name}, page {number}",
    };

    /// <summary>The number of pages to write on.</summary>
    public static int PageCount(LearningParts parts) => WarmUps
        + (parts.HasFlag(LearningParts.Letters) ? Alphabet.Length * 2 + LetterGames : 0)
        + (parts.HasFlag(LearningParts.Numbers) ? LastNumber + CountingPages : 0)
        + (parts.HasFlag(LearningParts.Words) ? AllWords / WordsPerPage : 0);

    /// <summary>The pages of the printed book, with the front pages, the answers and the certificate.</summary>
    public static int PrintedPages(LearningParts parts) => PrintSpec.InteriorPages(PageCount(parts), blankBacks: false,
        ActivityRules.AnswerPages((parts.HasFlag(LearningParts.Letters) ? LetterGames : 0) + (parts.HasFlag(LearningParts.Numbers) ? CountingPages : 0)));

    /// <summary>True when a word can stand for its letter: it starts with it. Only x may be at the end ("fox").</summary>
    public static bool Fits(char letter, string word) =>
        word.StartsWith(char.ToLowerInvariant(letter)) || (char.ToLowerInvariant(letter) == 'x' && word.EndsWith('x'));

    private static bool Usable(string word) => word.Length is >= MinWord and <= MaxWord && word.All(c => c is >= 'a' and <= 'z');

    /// <summary>The book's words: the AI's <paramref name="suggested"/> words in their places, and the app's own word wherever one is missing,
    /// has other letters than a to z, is too long, doesn't fit its letter, comes twice or isn't <paramref name="safe"/>.</summary>
    public static List<string> Words(LearningParts parts, IReadOnlyList<string> suggested, Func<string, bool> safe)
    {
        var count = Pictures(parts);
        var alphabet = count == AllWords;
        var given = Enumerable.Range(0, count).Select(i =>
        {
            var word = i < suggested.Count ? suggested[i].Trim().ToLowerInvariant() : "";
            return Usable(word) && (!alphabet || i >= Alphabet.Length || Fits(Alphabet[i], word)) && safe(word) ? word : null;
        }).ToList();
        var used = new HashSet<string>();
        for (var i = 0; i < count; i++)
        {
            if (given[i] is { } word && !used.Add(word))
            {
                given[i] = null;
            }
        }

        // Letters first. A letter's own word may stand elsewhere already ("fox" for F, needed for X): that place then gets another one.
        while (given.IndexOf(null) is >= 0 and var i)
        {
            var letter = alphabet && i < Alphabet.Length;
            var own = letter ? OwnWords[i] : OwnWords.Skip(i).Concat(SpareWords).Concat(OwnWords).First(w => !used.Contains(w));
            if (letter && given.IndexOf(own) is >= 0 and var taken)
            {
                given[taken] = null;
            }

            given[i] = own;
            used.Add(own);
        }

        return given.Select(w => w!).ToList();
    }

    /// <summary>Every page of the book, in order. <paramref name="words"/> come from <see cref="Words"/>, and each word's place is also
    /// the place of its picture.</summary>
    public static List<LearningPage> Plan(LearningParts parts, IReadOnlyList<string> words, int seed)
    {
        var pages = new List<LearningPage>();
        void Add(string name, string instruction, ActivityKind kind, IEnumerable<string>? pageWords = null, IEnumerable<int>? pictures = null) =>
            pages.Add(new LearningPage(name, instruction, new ActivitySpec
            {
                Kind = kind,
                Seed = Math.Abs(unchecked(seed * 31 + pages.Count * 7919)) & 0x7FFFFFFF,
                Words = pageWords?.ToList() ?? [],
                Pictures = pictures?.ToList(),
            }));

        for (var i = 0; i < WarmUps; i++)
        {
            Add("Warm up your hand", "Start at the dot and follow the dotted lines.", ActivityKind.Trace);
        }

        if (parts.HasFlag(LearningParts.Letters))
        {
            for (var i = 0; i < Alphabet.Length; i++)
            {
                var (big, small) = (Alphabet[i], char.ToLowerInvariant(Alphabet[i]));
                var link = words[i][0] == small ? "is for" : "is in";
                Add($"{big} {link} {char.ToUpperInvariant(words[i][0])}{words[i][1..]}", $"Trace the big {big}. Start at 1 and follow the arrows.", ActivityKind.TraceLetter, [big.ToString(), words[i]], [i]);
                Add($"{small} {link} {words[i]}", $"Trace the small {small}. Start at 1 and follow the arrows.", ActivityKind.TraceLetter, [small.ToString(), words[i]], [i]);
            }

            for (var game = 0; game < LetterGames; game++)
            {
                var chosen = Enumerable.Range(game * LettersPerGame, LettersPerGame).Select(i => i % Alphabet.Length).ToList();
                var x = chosen.Any(i => words[i][0] != char.ToLowerInvariant(Alphabet[i])) ? " X is at the end of its word." : "";
                Add("Letter match", "Draw a line from each letter to its picture." + x, ActivityKind.MatchLetters, chosen.Select(i => Alphabet[i].ToString()), chosen);
            }
        }

        if (parts.HasFlag(LearningParts.Numbers))
        {
            for (var n = 1; n <= LastNumber; n++)
            {
                Add($"{n} {NumberWords[n - 1]}", $"Trace the number {n}. Then count the pictures.", ActivityKind.TraceNumber, [n.ToString(System.Globalization.CultureInfo.InvariantCulture)], [(n - 1 + Math.Abs(seed % words.Count)) % words.Count]);
            }

            for (var i = 0; i < CountingPages; i++)
            {
                Add("Count and write", "Count each picture and write the number in its box.", ActivityKind.CountAndWrite);
            }
        }

        if (parts.HasFlag(LearningParts.Words))
        {
            for (var i = 0; i < AllWords; i += WordsPerPage)
            {
                var places = Enumerable.Range(i, WordsPerPage).ToList();
                Add("Read and trace", "Trace each word. Then write it on the empty line.", ActivityKind.TraceWords, places.Select(p => words[p]), places);
            }
        }

        return pages;
    }

    private static readonly string[] NumberWords =
    [
        "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten",
        "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen", "twenty",
    ];
}
