using BookStudio.Core.Books;
using StbImageSharp;

namespace BookStudio.Infrastructure.Imaging;

/// <summary>Plain technical checks of a colour picture, made by the app itself: free, and the same answer every time.
/// They are kept apart from the AI's opinion of what the picture shows (Phase 25).</summary>
public static class PictureInspector
{
    /// <summary>The file opens, is big enough and is not empty.</summary>
    public const string FileCheck = "Picture file";

    /// <summary>A story page's picture reaches the edges of the page.</summary>
    public const string EdgesCheck = "Fills the page";

    public static readonly IReadOnlyList<string> Names = [FileCheck, EdgesCheck];

    /// <param name="fillsPage">False for a comic page, which has white margins on purpose.</param>
    public static List<PageCheck> Check(byte[] picture, int minWidth, int minHeight, bool fillsPage)
    {
        ImageResult image;
        try
        {
            image = ImageResult.FromMemory(picture, ColorComponents.RedGreenBlue);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or IndexOutOfRangeException)
        {
            return [Failed(FileCheck, "The picture file can't be opened")];
        }

        if (image.Width < minWidth || image.Height < minHeight)
        {
            return [Failed(FileCheck, $"The picture is {image.Width} × {image.Height} pixels, smaller than the {minWidth} × {minHeight} asked for")];
        }

        if (IsBlank(image))
        {
            return [Failed(FileCheck, "The picture is empty: almost all of it is one colour")];
        }

        List<PageCheck> checks = [new() { Name = FileCheck, Passed = true, Detail = $"{image.Width} × {image.Height} pixels" }];
        if (fillsPage)
        {
            checks.Add(HasWhiteFrame(image)
                ? Failed(EdgesCheck, "The picture has a white border on all sides, so it does not fill the page")
                : new PageCheck { Name = EdgesCheck, Passed = true, Detail = "The picture reaches the edges" });
        }

        return checks;
    }

    /// <summary>There is nothing to look at, so the AI is not paid to look.</summary>
    public static bool Unusable(IEnumerable<PageCheck> checks) => checks.Any(c => c.Name == FileCheck && !c.Passed && !c.Detail!.Contains("smaller", StringComparison.Ordinal));

    private static PageCheck Failed(string name, string detail) => new() { Name = name, Passed = false, Detail = detail };

    private static bool IsBlank(ImageResult image)
    {
        var step = Math.Max(1, Math.Min(image.Width, image.Height) / 200);
        var counts = new Dictionary<int, int>();
        var total = 0;
        for (var y = 0; y < image.Height; y += step)
        {
            for (var x = 0; x < image.Width; x += step)
            {
                var i = (y * image.Width + x) * 3;
                var colour = (image.Data[i] >> 4 << 8) | (image.Data[i + 1] >> 4 << 4) | (image.Data[i + 2] >> 4);
                counts[colour] = counts.GetValueOrDefault(colour) + 1;
                total++;
            }
        }

        return counts.Values.Max() >= total * 0.995;
    }

    /// <summary>A band of plain white, 2% of the picture wide, along every side.</summary>
    private static bool HasWhiteFrame(ImageResult image)
    {
        var (w, h) = (image.Width, image.Height);
        var (bandX, bandY) = (Math.Max(2, w / 50), Math.Max(2, h / 50));
        return White(0, 0, w, bandY) && White(0, h - bandY, w, h) && White(0, 0, bandX, h) && White(w - bandX, 0, w, h);

        bool White(int left, int top, int right, int bottom)
        {
            int white = 0, total = 0;
            for (var y = top; y < bottom; y += 2)
            {
                for (var x = left; x < right; x += 2)
                {
                    var i = (y * w + x) * 3;
                    total++;
                    if (image.Data[i] >= 246 && image.Data[i + 1] >= 246 && image.Data[i + 2] >= 246)
                    {
                        white++;
                    }
                }
            }

            return white >= total * 0.98;
        }
    }
}
