using BookStudio.Core.Books;

namespace BookStudio.Infrastructure.Imaging;

/// <summary>Turns a generated drawing into a print-ready colouring page: pure black and white, no specks,
/// lines thick enough for crayons, and the drawing centred on a 300 DPI page inside safe margins.</summary>
public static class LineArtProcessor
{
    public static GreyBitmap Clean(byte[] imageBytes)
    {
        var source = GreyBitmap.FromImageBytes(imageBytes);
        source.Threshold(170);

        // Fit the drawing into the printable area at 300 DPI.
        var (pageW, pageH) = PrintSpec.DrawingPixels;
        var bounds = source.InkBounds();
        var page = new GreyBitmap(pageW, pageH);
        if (bounds is null)
        {
            return page;
        }

        var (x, y, w, h) = bounds.Value;
        var drawing = source.Crop(x, y, w, h);
        var scale = Math.Min((double)pageW / w, (double)pageH / h) * 0.94;
        var scaledW = Math.Max(1, (int)(w * scale));
        var scaledH = Math.Max(1, (int)(h * scale));
        var scaled = drawing.Resize(scaledW, scaledH);
        scaled.Threshold(170);

        // Specks smaller than about 0.5 mm across are noise.
        scaled.RemoveSpecks(minPixels: 40);

        // Lines under ~1 pt at 300 DPI are too thin for children: thicken thin drawings a little.
        if (scaled.InkShare() < 0.04)
        {
            scaled.Thicken(2);
        }

        page.Paste(scaled, (pageW - scaledW) / 2, (pageH - scaledH) / 2);
        return page;
    }
}
