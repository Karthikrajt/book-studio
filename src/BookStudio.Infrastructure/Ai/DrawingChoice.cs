using BookStudio.Core.Ai;

namespace BookStudio.Infrastructure.Ai;

/// <summary>Another drawing model and size for one piece of work, instead of the ones in Settings. The picture
/// test sets it for a whole job; the gateway makes one for each picture of a book with finer pictures.</summary>
public sealed class DrawingChoice
{
    public string? Model { get; set; }

    /// <summary>The longest side in pixels. Null keeps the size asked for.</summary>
    public int? LongEdge { get; set; }

    /// <summary>The request with this choice filled in; unchanged when nothing was chosen.</summary>
    public ImageRequest Apply(ImageRequest request)
    {
        if (LongEdge is not { } edge)
        {
            return Model is null ? request : request with { Model = Model };
        }

        // Drawing models take sizes in steps of 16 pixels.
        var scale = edge / (double)Math.Max(request.Width, request.Height);
        return request with { Model = Model, Width = Step(request.Width * scale), Height = Step(request.Height * scale) };

        static int Step(double pixels) => (int)Math.Round(pixels / 16) * 16;
    }
}
