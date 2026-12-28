using BookStudio.Infrastructure.Imaging;
using StbImageSharp;

namespace BookStudio.Infrastructure.Things;

/// <summary>The app's own page of a flag: in colour for the small example, and only its outlines for the page to colour.</summary>
public static class FlagPicture
{
    /// <summary>The flag's page in colour. The square one, for a book with coloured examples, leaves out the hills below.</summary>
    public static byte[] For(string code, bool square)
    {
        var page = ThingFile.FlagPage(code);
        var (width, _) = ColourPicture.Size(page);
        return square ? ColourPicture.Cut(page, 0, 0, width, width, Core.Books.PrintSpec.Dpi) : page;
    }

    /// <summary>Black outlines on white. Only pure black is an outline: the black of a flag is dark grey in these pictures.</summary>
    public static byte[] Lines(byte[] picture)
    {
        var image = ImageResult.FromMemory(picture, ColorComponents.RedGreenBlue);
        var lines = new GreyBitmap(image.Width, image.Height);
        for (var i = 0; i < lines.Pixels.Length; i++)
        {
            lines.Pixels[i] = Math.Max(image.Data[i * 3], Math.Max(image.Data[i * 3 + 1], image.Data[i * 3 + 2])) < 26 ? (byte)0 : (byte)255;
        }

        return lines.ToPng(Core.Books.PrintSpec.Dpi);
    }
}
