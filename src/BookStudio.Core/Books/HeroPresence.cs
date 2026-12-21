namespace BookStudio.Core.Books;

/// <summary>Where the brand's heroes (Dishu and Ruva) appear inside a book. The cover always has them.</summary>
public enum HeroPresence
{
    /// <summary>On every page: everyday-life books such as a day out, a festival or home.</summary>
    EveryPage = 0,

    /// <summary>On the first page, the last page and about one page in five; the rest show only the theme.</summary>
    SomePages = 1,

    /// <summary>Only on the cover; every inside page shows only the theme.</summary>
    CoverOnly = 2,

    /// <summary>Not in the book at all, not even on the cover: a comic with its own characters (Phase 22).</summary>
    None = 3,
}

/// <summary>The rules for <see cref="HeroPresence"/>: the suggestion for a theme, which pages get the heroes, and
/// the words that tell the page planner and the drawing model.</summary>
public static class HeroPresenceRules
{
    /// <summary>Themes about things rather than the children's own day: the heroes visit, the theme is the star.</summary>
    private static readonly string[] ThemeWords =
    [
        "nature", "animal", "jungle", "forest", "wild", "zoo", "farm", "ocean", "sea", "fish", "bird", "insect", "bug",
        "butterfl", "flower", "plant", "tree", "garden", "fruit", "vegetable", "dinosaur", "dino", "space", "planet",
        "vehicle", "car", "truck", "train", "plane", "boat", "robot", "pattern", "mandala", "alphabet", "number", "shape",
        "unicorn", "dragon", "mermaid", "pet", "dog", "cat", "monument", "landmark", "food",
    ];

    /// <summary>The suggestion for a new book, from its theme and idea: theme books get the heroes on a few pages,
    /// books about the children's own day get them everywhere. <paramref name="fallback"/> (Settings) when unsure.</summary>
    public static HeroPresence Suggest(string? theme, string? idea, HeroPresence fallback = HeroPresence.SomePages)
    {
        var text = $"{theme} {idea}".ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(text))
        {
            return fallback;
        }

        if (text.Contains("dishu", StringComparison.Ordinal) || text.Contains("ruva", StringComparison.Ordinal) || text.Contains("brothers", StringComparison.Ordinal))
        {
            return HeroPresence.EveryPage;
        }

        return ThemeWords.Any(w => text.Contains(w, StringComparison.Ordinal)) ? HeroPresence.SomePages : fallback;
    }

    public static string Label(HeroPresence presence) => presence switch
    {
        HeroPresence.EveryPage => "Every page",
        HeroPresence.SomePages => "Cover and a few pages",
        HeroPresence.CoverOnly => "Cover only",
        HeroPresence.None => "Own characters (no Dishu and Ruva)",
        _ => presence.ToString(),
    };

    public static string Hint(HeroPresence presence) => presence switch
    {
        HeroPresence.EveryPage => "For books about the boys' own day: a trip, a festival, home or school.",
        HeroPresence.SomePages => "For theme books (nature, animals, vehicles): the boys open and close the book and visit about one page in five; the rest is the theme itself.",
        HeroPresence.CoverOnly => "The boys welcome the reader on the cover; every inside page is the theme.",
        HeroPresence.None => "The story has its own original characters; Dishu and Ruva are not in the book.",
        _ => "",
    };

    /// <summary>How many inside pages get the heroes with <see cref="HeroPresence.SomePages"/>: the first, the
    /// last, and about one in five, at least 2.</summary>
    public static int SomePagesCount(int pages) => pages <= 2 ? pages : Math.Max(2, (int)Math.Round(pages / 5.0));

    /// <summary>Which pages (in order) get the heroes. The planner's own choices are kept for
    /// <see cref="HeroPresence.SomePages"/> when they are sensible (the first and last page, and roughly the
    /// right number); otherwise the first, the last and evenly spaced pages in between.</summary>
    public static IReadOnlyList<bool> Assign(HeroPresence presence, int pages, IReadOnlyList<bool?>? planned = null)
    {
        if (pages <= 0)
        {
            return [];
        }

        switch (presence)
        {
            case HeroPresence.EveryPage:
                return Enumerable.Repeat(true, pages).ToList();
            case HeroPresence.CoverOnly:
            case HeroPresence.None:
                return Enumerable.Repeat(false, pages).ToList();
        }

        var want = SomePagesCount(pages);
        if (planned is { } p && p.Count == pages && p.All(x => x.HasValue) && p[0] == true && p[^1] == true)
        {
            var count = p.Count(x => x == true);
            if (count >= Math.Max(2, want - 2) && count <= want + 2)
            {
                return p.Select(x => x!.Value).ToList();
            }
        }

        return Spread(pages, want);
    }

    /// <summary>The first page, the last page and evenly spaced pages in between, <paramref name="count"/> in all.</summary>
    public static IReadOnlyList<bool> Spread(int pages, int count)
    {
        var result = new bool[pages];
        count = Math.Clamp(count, 0, pages);
        if (count == 0)
        {
            return result;
        }

        if (count == 1)
        {
            result[0] = true;
            return result;
        }

        for (var i = 0; i < count; i++)
        {
            result[(int)Math.Round(i * (pages - 1) / (double)(count - 1))] = true;
        }

        return result;
    }

    /// <summary>For the page planner: where to put the heroes.</summary>
    public static string PlanText(HeroPresence presence, int pages) => presence switch
    {
        HeroPresence.EveryPage => "put them in every page, and set withHeroes true on every page",
        HeroPresence.SomePages =>
            $"put them in the first page (welcoming the child into the theme), the last page (saying goodbye) and a few pages in between, {SomePagesCount(pages)} pages in all, and set withHeroes true on those pages only; " +
            "every other page shows only the theme itself (animals, plants, vehicles or things, big and clear) with no people at all and withHeroes false, and its subject, name and fact must not mention the heroes",
        HeroPresence.CoverOnly =>
            "do not put them or any other people in the pages: every page shows only the theme itself (animals, plants, vehicles or things, big and clear), with withHeroes false on every page; still name them in the blurb",
        _ => "",
    };

    /// <summary>For the drawing of a page without the heroes.</summary>
    public const string NoPeopleLine =
        "This page shows only the theme: draw no people, children or human figures at all, even if a person is named in the subject.";

    /// <summary>For the picture check of a page without the heroes.</summary>
    public const string NoPeopleRule = "no people or human figures in it";
}
