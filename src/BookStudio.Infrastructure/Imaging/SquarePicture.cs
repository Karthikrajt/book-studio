using StbImageSharp;

namespace BookStudio.Infrastructure.Imaging;

/// <summary>Fits a whole picture on a white square, for the small pictures in store lists and a character's own pictures.</summary>
public static class SquarePicture
{
    public const int Side = 600;

    public static byte[] From(byte[] png, int side = Side)
    {
        var picture = ImageResult.FromMemory(png, ColorComponents.RedGreenBlueAlpha);
        var scale = Math.Max(picture.Width, picture.Height) / (double)side;
        var (width, height) = (Math.Clamp((int)(picture.Width / scale), 1, side), Math.Clamp((int)(picture.Height / scale), 1, side));
        var (left, top) = ((side - width) / 2, (side - height) / 2);
        var square = new byte[side * side * 3];
        Array.Fill(square, (byte)255);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                // The average of the picture's pixels under this one keeps small words readable.
                var (x0, y0) = (Math.Min((int)(x * scale), picture.Width - 1), Math.Min((int)(y * scale), picture.Height - 1));
                var (x1, y1) = (Math.Clamp((int)((x + 1) * scale), x0 + 1, picture.Width), Math.Clamp((int)((y + 1) * scale), y0 + 1, picture.Height));
                var (r, g, b) = (0, 0, 0);
                for (var py = y0; py < y1; py++)
                {
                    for (var px = x0; px < x1; px++)
                    {
                        // What is see-through shows the white square.
                        var i = ((py * picture.Width) + px) * 4;
                        var (alpha, white) = (picture.Data[i + 3], 255 * (255 - picture.Data[i + 3]));
                        r += ((picture.Data[i] * alpha) + white) / 255;
                        g += ((picture.Data[i + 1] * alpha) + white) / 255;
                        b += ((picture.Data[i + 2] * alpha) + white) / 255;
                    }
                }

                var count = (x1 - x0) * (y1 - y0);
                var o = (((top + y) * side) + left + x) * 3;
                (square[o], square[o + 1], square[o + 2]) = ((byte)(r / count), (byte)(g / count), (byte)(b / count));
            }
        }

        return PngWriter.WriteRgb(side, side, square, 72);
    }
}
