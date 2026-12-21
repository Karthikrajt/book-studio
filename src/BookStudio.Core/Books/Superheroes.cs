namespace BookStudio.Core.Books;

/// <summary>Superhero books: Dishu and Ruva as the brand's own, original superheroes "Super Dishu" and "Captain
/// Ruva". Their outfits are made for this brand and must never look like a known superhero's (constitution:
/// no known characters). The words below are the starting text; the owner changes them in Settings.</summary>
public static class Superheroes
{
    /// <summary>The series superhero books join, so they share a look and the outfit reference pictures.</summary>
    public const string SeriesName = "Super Dishu & Captain Ruva";

    /// <summary>Starting outfit words, added to the heroes' looks in a superhero book.</summary>
    public const string DefaultLook =
        "In this book the brothers are the kind superheroes Super Dishu and Captain Ruva, with the same faces and hair. " +
        "Super Dishu wears a teal suit, a short orange cape, an orange eye mask and a round yellow badge with a small grey elephant on his chest. " +
        "Captain Ruva wears a sunny yellow suit, a short sky-blue cape, round blue goggles pushed up on his curls and a round white badge with a small blue car on his chest. " +
        "Both wear soft orange boots. No other symbols or letters on their suits.";

    /// <summary>Starting rules for the page planner in a superhero book.</summary>
    public const string DefaultRules =
        "This is a superhero book: Super Dishu and Captain Ruva use their gentle powers (flying, being super strong, super fast and super kind) only to help: " +
        "rescuing a kitten from a tree, fixing a bridge, carrying shopping for a grandmother, cleaning a park, finding a lost toy, sharing and cheering friends up. " +
        "No fighting, no villains, no monsters, no weapons, no punching, no explosions and nothing scary; problems are solved by helping and being kind.";

    /// <summary>For the picture checks of a superhero book.</summary>
    public const string CheckRule =
        "no costume or symbol that looks like a known superhero's (no spider-web pattern, bat symbol, letter-S shield, star shield, lightning bolt or metal armour)";

    /// <summary>The two outfit characters added to Settings → Characters on the owner's tap, as drafts in
    /// <see cref="SeriesName"/>: their reference pictures are made only when the owner asks.</summary>
    public static readonly (string Name, string Description)[] Starters =
    [
        ("Super Dishu", "Dishu as a superhero: an Indian boy of about 6 with short thick dark-brown hair in loose waves swept up at the front and big brown eyes, " +
            "in a teal suit, a short orange cape, an orange eye mask, soft orange boots and a round yellow badge with a small grey elephant on his chest. Cheerful and kind."),
        ("Captain Ruva", "Ruva as a superhero: an Indian boy of about 4, smaller, with a round mop of tight little curls and big brown eyes, " +
            "in a sunny yellow suit, a short sky-blue cape, round blue goggles pushed up on his curls, soft orange boots and a round white badge with a small blue car on his chest. Cheerful and kind."),
    ];

    private static readonly string[] Words = ["superhero", "super hero", "super-hero", "superpower", "super power", "super dishu", "captain ruva"];

    /// <summary>True when an idea or theme asks for a superhero book.</summary>
    public static bool IsSuggested(string? theme, string? idea)
    {
        var text = $"{theme} {idea}".ToLowerInvariant();
        return Words.Any(w => text.Contains(w, StringComparison.Ordinal));
    }
}
