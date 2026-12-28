namespace BookStudio.Core.Books;

/// <summary>Tells the image model where the printed cover puts its words and logo, so it paints open background
/// there and keeps the characters clear of them. The app still prints the real logo and every word on top: the
/// model never draws them (constitution IV: exact text by code).</summary>
public static class CoverLayoutPrompt
{
    /// <summary>Share of the picture's height, from the top, that the brand header, series ribbon and title sign cover.</summary>
    public const int HeaderShare = 42;

    /// <summary>Characters' heads must stay below this share of the height.</summary>
    public const int HeadsBelowShare = 48;

    /// <summary>Starts the layout text when the AI paints the words, so a cover picture's stored prompt shows
    /// whether its words are painted in.</summary>
    public const string PaintedWordsMarker = "Paint these words on the cover";

    /// <summary>The picture rule when the app prints every word.</summary>
    public const string NoText = "No text, letters, numbers, logos, signatures or frames.";

    /// <summary>The picture rule when the AI paints the words listed in the layout.</summary>
    public const string OnlyListedWords = "No logos, signatures, frames or numbers, and no words other than the ones listed in the cover layout.";

    /// <summary>True when a cover picture was asked to have the words painted in.</summary>
    public static bool HasPaintedWords(string? prompt) => prompt?.Contains(PaintedWordsMarker, StringComparison.Ordinal) == true;

    /// <summary>The words the AI paints, in order: brand, series (or tagline), title, subtitle.</summary>
    public static IReadOnlyList<string> PaintedWords(string brand, string? ribbon, string title, string? subtitle) =>
        new[] { brand, ribbon, title, subtitle }.Where(w => !string.IsNullOrWhiteSpace(w)).Select(w => w!.Trim()).ToList();

    /// <summary>The cover layout when the AI paints the words, as in the owner's sample covers: brand at the top,
    /// a sunshine ribbon, the title on a wooden sign; the app prints the logo bottom-left and the ages badge
    /// bottom-right.</summary>
    public static string ForPaintedWords(string brand, string? ribbon, string title, string? subtitle, string ageRange, bool withLogo, bool withAuthor = false, int cutBelow = 0)
    {
        var grownUp = GrownUps.Are(ageRange);
        var (lettering, sign, style) = grownUp
            ? ("elegant bold", "ornate framed panel", "a refined, decorative lettering style for grown-ups")
            : ("big bold rounded", "large wooden sign", "a fun children's-book lettering style");
        var parts = new List<string>();
        var name = brand.Trim();
        if (name.Length > 0)
        {
            var space = name.LastIndexOf(' ');
            parts.Add(space > 0
                ? $"at the very top the brand name \"{name}\" in {lettering} navy-blue letters with a white outline, with the last word \"{name[(space + 1)..]}\" in white on a red ribbon"
                : $"at the very top the brand name \"{name}\" in {lettering} navy-blue letters with a white outline");
        }

        if (!string.IsNullOrWhiteSpace(ribbon))
        {
            parts.Add($"under it a small sunshine-yellow ribbon with \"{ribbon.Trim()}\" in navy");
        }

        var t = title.Trim();
        var firstSpace = t.IndexOf(' ');
        parts.Add(firstSpace > 0
            ? $"then {(grownUp ? "an" : "a")} {sign} with the title \"{t}\" in {lettering} letters, \"{t[..firstSpace]}\" in navy blue and \"{t[(firstSpace + 1)..]}\" in red"
            : $"then {(grownUp ? "an" : "a")} {sign} with the title \"{t}\" in {lettering} navy-blue letters");
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            parts.Add($"with the smaller line \"{subtitle.Trim()}\" in navy on the {(grownUp ? "panel" : "sign")} under the title");
        }

        var text =
            $"{PaintedWordsMarker}, spelled exactly as written here, letter for letter, in {style}: {string.Join("; ", parts)}. " +
            $"These words fill only the top {HeaderShare}% of the picture and stay at least 5% away from the top, left and right edges. " +
            "Paint no other words, letters or numbers anywhere. " +
            $"Put every character and animal in the lower part, with their heads below the {HeadsBelowShare}% line from the top, so no word covers a face. " +
            $"Keep the bottom-left corner clear for the round brand logo and the bottom-right corner clear for a round \"{BadgeText(ageRange)}\" badge " +
            "(each about a sixth of the width): only grass, water or plain ground there, no characters, animals or words. The app prints the logo and the badge. " +
            "Everything a character holds or carries is completely inside the picture, away from the left and right edges.";
        if (withAuthor)
        {
            text += " Between those two corners the app prints the author's name on a small label: no hands, faces or animals there.";
        }

        if (cutBelow > 0)
        {
            text += $" The lowest {cutBelow}% of the picture is cut away in print, so paint only simple ground there; the corners and the label meant above are just over that strip.";
        }

        if (withLogo)
        {
            text += " The last reference picture is the brand logo: match the cover's colours and lettering style to it, but do not draw the logo or its badge.";
        }

        return text;
    }

    /// <summary>The cover check's rule about words.</summary>
    public static string TextRule(IReadOnlyList<string>? paintedWords) =>
        paintedWords is null || paintedWords.Count == 0
            ? "no text or letters"
            : "the only words on it are these, each spelled right, letter for letter: " + string.Join("; ", paintedWords.Select(w => $"\"{w}\"")) +
              " (any misspelt, missing, doubled or extra word, letter or number fails; capital letters, the style of apostrophes, quotes and dashes, and where a line breaks do not matter), with every letter complete: none is cut off by the edge of the picture or hidden";

    public static string For(string brand, string? series, string title, string? subtitle, string ageRange, bool withLogo)
    {
        var header = new List<string>();
        if (!string.IsNullOrWhiteSpace(brand))
        {
            header.Add($"the brand name \"{brand.Trim()}\" at the very top");
        }

        if (!string.IsNullOrWhiteSpace(series))
        {
            header.Add($"a ribbon \"{series.Trim()}\"");
        }

        header.Add($"a large title sign \"{title.Trim()}\"" + (string.IsNullOrWhiteSpace(subtitle) ? "" : $" with \"{subtitle.Trim()}\" under it"));
        var text =
            $"Cover layout: the top {HeaderShare}% of the picture will be covered by the printed header: {string.Join(", ", header)}. " +
            $"Paint only open background in that top {HeaderShare}% (sky, clouds, treetops or soft scenery that suits the theme): no heads, faces, characters or animals there. " +
            $"Put every character and animal completely in the lower part of the picture, with their heads below the {HeadsBelowShare}% line from the top, " +
            $"Keep the bottom-left corner clear for the round brand logo and the bottom-right corner clear for a round \"{BadgeText(ageRange)}\" badge " +
            "(each about a sixth of the width): only grass, water or plain ground there, no characters or animals. Keep the bottom 6% simple ground.";
        if (withLogo)
        {
            text += " The last reference picture is the brand logo: match the cover's colours and mood to it and to the theme, but do not draw the logo, its badge or any words; the app prints the real logo and all the words on top.";
        }

        return text;
    }

    private static string BadgeText(string ageRange) => GrownUps.Badge(ageRange) is var (top, bottom) ? $"{top} {bottom}" : "";
}
