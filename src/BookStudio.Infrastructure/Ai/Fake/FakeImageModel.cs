using BookStudio.Core.Ai;
using BookStudio.Infrastructure.Imaging;

namespace BookStudio.Infrastructure.Ai.Fake;

/// <summary>A stand-in image model: draws a simple friendly figure in black line art (no text), the same
/// picture for the same prompt and seed. No key, no network, no cost. Lets the whole pipeline run before real AI is set up.</summary>
public sealed class FakeImageModel(decimal costUsd = 0m) : IImageModel
{
    public string Provider => "fake";
    public string Model => "fake-line-art";

    public decimal EstimateCostUsd(ImageRequest request) => costUsd;

    public Task<ImageResult> GenerateAsync(ImageRequest request, CancellationToken cancellationToken = default)
    {
        var seed = request.Seed ?? StableHash(request.Prompt);
        var random = new Random((int)(seed & 0x7FFFFFFF));
        if (request.PromptKey == "activity.sticker-sheet")
        {
            return Task.FromResult(new ImageResult(StickerSheet(request.Width, request.Height, random).ToPng(72), Model, seed, new AiUsage(0, 0, 1, costUsd)));
        }

        if (request.PromptKey == "activity.picture" && request.Prompt.Contains("same on both sides", StringComparison.Ordinal))
        {
            return Task.FromResult(new ImageResult(Butterfly(request.Width, request.Height).ToPng(72), Model, seed, new AiUsage(0, 0, 1, costUsd)));
        }

        // Draw small and scale up, which keeps the fake fast.
        var w = request.Width / 2;
        var h = request.Height / 2;
        var bmp = new GreyBitmap(w, h);
        var t = Math.Max(4f, w / 90f);

        bmp.DrawLine(w * 0.08f, h * 0.8f, w * 0.92f, h * 0.8f, t);
        bmp.DrawEllipse(w * 0.8f, h * 0.15f, w * 0.08f, w * 0.08f, t);

        var cx = w * (0.4f + (float)random.NextDouble() * 0.1f);
        var cy = h * 0.56f;
        var body = w * (0.2f + (float)random.NextDouble() * 0.05f);
        bmp.DrawEllipse(cx, cy, body * 1.3f, body, t);
        var hx = cx + body * 1.1f;
        var hy = cy - body * 0.95f;
        var head = body * 0.55f;
        bmp.DrawEllipse(hx, hy, head, head, t);
        bmp.DrawEllipse(hx - head * 0.6f, hy - head * 0.95f, head * 0.28f, head * 0.42f, t);
        bmp.DrawEllipse(hx + head * 0.6f, hy - head * 0.95f, head * 0.28f, head * 0.42f, t);
        bmp.FillEllipse(hx - head * 0.32f, hy - head * 0.1f, head * 0.09f, head * 0.09f);
        bmp.FillEllipse(hx + head * 0.32f, hy - head * 0.1f, head * 0.09f, head * 0.09f);
        bmp.DrawLine(hx - head * 0.25f, hy + head * 0.35f, hx + head * 0.25f, hy + head * 0.35f, t);

        for (var i = 0; i < 4; i++)
        {
            var lx = cx - body * 0.9f + i * body * 0.55f;
            var top = cy + body * 0.75f;
            bmp.DrawPolygon([(lx, top), (lx + body * 0.25f, top), (lx + body * 0.25f, h * 0.8f), (lx, h * 0.8f)], t);
        }

        var flowers = 2 + random.Next(3);
        for (var i = 0; i < flowers; i++)
        {
            var fx = w * (0.12f + i * 0.22f + (float)random.NextDouble() * 0.04f);
            var fy = h * 0.88f;
            var r = w * 0.035f;
            var star = Enumerable.Range(0, 10)
                .Select(k => (fx + MathF.Cos(k * MathF.PI / 5 - MathF.PI / 2) * (k % 2 == 0 ? r : r * 0.45f),
                              fy + MathF.Sin(k * MathF.PI / 5 - MathF.PI / 2) * (k % 2 == 0 ? r : r * 0.45f)))
                .ToList();
            bmp.DrawPolygon(star, t * 0.8f);
        }

        if (request.PromptKey == "colouring.cover-art")
        {
            // A coloured copy for the cover: sky, grass, a yellow sun and a coloured body under the black lines.
            var colour = Colourise(bmp, (x, y) =>
                Inside(x, y, w * 0.8f, h * 0.15f, w * 0.08f, w * 0.08f) ? ((byte)255, (byte)200, (byte)69)
                : Inside(x, y, cx, cy, body * 1.3f, body) || Inside(x, y, hx, hy, head, head) ? ((byte)247, (byte)160, (byte)114)
                : y > h * 0.8f ? ((byte)163, (byte)214, (byte)140)
                : ((byte)(196 - y * 40 / h), (byte)228, (byte)250));
            return Task.FromResult(new ImageResult(colour, "fake-colour", seed, new AiUsage(0, 0, 1, costUsd)));
        }

        var full = bmp.Resize(request.Width, request.Height);
        return Task.FromResult(new ImageResult(full.ToPng(72), Model, seed, new AiUsage(0, 0, 1, costUsd)));
    }

    /// <summary>A stand-in sticker sheet: 12 small shapes in a 4 × 3 grid.</summary>
    private static GreyBitmap StickerSheet(int width, int height, Random random)
    {
        var bmp = new GreyBitmap(width, height);
        var (cw, ch) = (width / 4f, height / 3f);
        var t = Math.Max(4f, width / 200f);
        for (var i = 0; i < 12; i++)
        {
            var (cx, cy) = (cw * (i % 4 + 0.5f), ch * (i / 4 + 0.5f));
            var r = Math.Min(cw, ch) * (0.25f + (float)random.NextDouble() * 0.1f);
            var points = 3 + i % 5;
            var shape = Enumerable.Range(0, points).Select(k => (cx + MathF.Cos(k * 2 * MathF.PI / points - MathF.PI / 2) * r, cy + MathF.Sin(k * 2 * MathF.PI / points - MathF.PI / 2) * r)).ToList();
            if (i % 3 == 0)
            {
                bmp.DrawEllipse(cx, cy, r, r * 0.8f, t);
            }
            else
            {
                bmp.DrawPolygon(shape, t);
            }

            bmp.FillEllipse(cx, cy, r * 0.12f, r * 0.12f);
        }

        return bmp;
    }

    /// <summary>A stand-in mirror-symmetric drawing for "draw the other half".</summary>
    private static GreyBitmap Butterfly(int width, int height)
    {
        var bmp = new GreyBitmap(width, height);
        var (cx, cy) = (width / 2f, height / 2f);
        var t = Math.Max(4f, width / 90f);
        bmp.DrawEllipse(cx, cy, width * 0.04f, height * 0.18f, t);
        foreach (var side in new[] { -1f, 1f })
        {
            bmp.DrawEllipse(cx + side * width * 0.2f, cy - height * 0.08f, width * 0.16f, height * 0.1f, t);
            bmp.DrawEllipse(cx + side * width * 0.17f, cy + height * 0.1f, width * 0.12f, height * 0.08f, t);
            bmp.DrawEllipse(cx + side * width * 0.2f, cy - height * 0.08f, width * 0.05f, width * 0.05f, t);
        }

        return bmp;
    }

    private static bool Inside(int x, int y, float cx, float cy, float rx, float ry)
    {
        var dx = (x - cx) / rx;
        var dy = (y - cy) / ry;
        return dx * dx + dy * dy <= 1;
    }

    /// <summary>Paints the white areas with <paramref name="fill"/> and keeps the dark lines, at twice the size.</summary>
    private static byte[] Colourise(GreyBitmap lines, Func<int, int, (byte R, byte G, byte B)> fill)
    {
        var (w, h) = (lines.Width * 2, lines.Height * 2);
        var rgb = new byte[w * h * 3];
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var (sx, sy) = (x / 2, y / 2);
                var (r, g, b) = lines.Pixels[sy * lines.Width + sx] < 128 ? ((byte)30, (byte)27, (byte)46) : fill(sx, sy);
                var i = (y * w + x) * 3;
                rgb[i] = r;
                rgb[i + 1] = g;
                rgb[i + 2] = b;
            }
        }

        return PngWriter.WriteRgb(w, h, rgb, 72);
    }

    private static long StableHash(string text)
    {
        unchecked
        {
            var hash = 1469598103934665603L;
            foreach (var c in text)
            {
                hash = (hash ^ c) * 1099511628211L;
            }

            return hash & 0x7FFFFFFF;
        }
    }
}
