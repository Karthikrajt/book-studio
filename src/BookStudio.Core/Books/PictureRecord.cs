using System.Text.Json;
using System.Text.Json.Serialization;
using BookStudio.Core.Ai;

namespace BookStudio.Core.Books;

/// <summary>How a picture was made: kept on its <see cref="Asset"/> as JSON (Phase 25).</summary>
public sealed record PictureRecord
{
    /// <summary>The size and quality asked for.</summary>
    public string Size { get; init; } = "";
    public string Quality { get; init; } = "";
    public int References { get; init; }

    /// <summary>What each reference picture showed, in the order sent, such as "Dishu (full body)".</summary>
    public List<string>? Shown { get; init; }
    public decimal CostUsd { get; init; }
    public double Seconds { get; init; }

    /// <summary>The note the picture was redrawn with. Null for a first picture.</summary>
    public string? Reason { get; init; }

    /// <summary>The picture this one took the place of inside the same book version.</summary>
    public ReplacedPicture? Replaced { get; init; }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public static PictureRecord From(ImageRequest request, ImageResult result, string? reason = null, IReadOnlyList<string>? shown = null) => new()
    {
        Size = $"{request.Width}x{request.Height}",
        Quality = request.Quality.ToString().ToLowerInvariant(),
        References = request.ReferenceCount,
        Shown = shown is { Count: > 0 } ? [.. shown] : null,
        CostUsd = result.Usage.CostUsd,
        Seconds = Math.Round(result.Seconds, 1),
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
    };

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    public static PictureRecord? Parse(string? json)
    {
        try
        {
            return string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<PictureRecord>(json, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>A picture that an automatic redraw replaced, with its check results, so the owner can bring it back.</summary>
/// <param name="Text">The page's stored text at that time (an activity page's answer belongs to its picture).</param>
public sealed record ReplacedPicture(Guid AssetId, List<PageCheck> Checks, string? Text = null)
{
    /// <summary>What a page holds now, before it is drawn again. Null when it has no picture.</summary>
    public static ReplacedPicture? Of(Page page) =>
        page.ImageAssetId is { } id ? new(id, [.. page.Checks.Select(c => c with { })], page.Text) : null;

    /// <summary>Notes on the page's new picture which one it replaced.</summary>
    public static void Remember(Page page, ReplacedPicture? before)
    {
        if (before is not null && page.Image is { } image && image.Id != before.AssetId)
        {
            image.GenerationJson = ((image.Generation ?? new PictureRecord()) with { Replaced = before }).ToJson();
        }
    }
}
