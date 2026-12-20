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
            $"Keep the bottom-left corner clear for the round brand logo and the bottom-right corner clear for a round \"Ages {ageRange}\" badge " +
            "(each about a sixth of the width): only grass, water or plain ground there, no characters or animals. Keep the bottom 6% simple ground.";
        if (withLogo)
        {
            text += " The last reference picture is the brand logo: match the cover's colours and mood to it and to the theme, but do not draw the logo, its badge or any words; the app prints the real logo and all the words on top.";
        }

        return text;
    }
}
