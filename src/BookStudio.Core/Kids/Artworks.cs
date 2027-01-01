using System.IO.Compression;
using System.Text.Json;

namespace BookStudio.Core.Kids;

/// <summary>A child's own picture in the account of its grown-up. The phone gives it its number, because it may be made without a network.</summary>
public sealed class Artwork
{
    public string UserId { get; set; } = "";
    public Guid Id { get; set; }

    /// <summary>The page that was coloured. Without a book it is a free drawing.</summary>
    public Guid? TitleId { get; set; }
    public int? Page { get; set; }

    /// <summary>A word of the app's list or the page's own name. Nobody types it, so no child's name lands here.</summary>
    public string Name { get; set; } = "";
    public bool Finished { get; set; }
    public bool Favourite { get; set; }

    /// <summary>Goes up with every change, also when it goes into the bin.</summary>
    public int Version { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
}

/// <summary>A picture as it was saved once. Only the newest few are kept.</summary>
public sealed class ArtworkVersion
{
    public string UserId { get; set; } = "";
    public Guid ArtworkId { get; set; }
    public int Number { get; set; }
    public string Hash { get; set; } = "";

    /// <summary>Of its steps and its small picture together.</summary>
    public int Bytes { get; set; }
    public bool Finished { get; set; }
    public DateTimeOffset SavedAt { get; set; }
}

public static class ArtworkRules
{
    /// <summary>What one account may keep. <see cref="MostPacked"/> is a picture as it is sent, <see cref="MostOpen"/> the same unzipped.</summary>
    public const int MostPictures = 200, MostPacked = 2 * 1024 * 1024, MostOpen = 24 * 1024 * 1024, MostThumb = 600 * 1024, KeptVersions = 5;

    public const long MostBytes = 200L * 1024 * 1024;
    public const int MaxName = 80, MostSteps = 20_000, MostSide = 4000;
    public static readonly TimeSpan InBin = TimeSpan.FromDays(30);

    /// <summary>Whether a phone may save over what is here. A picture that was changed on another phone since is never replaced: the
    /// phone then keeps both. One that was only thrown away comes back.</summary>
    public static bool MaySave(Artwork here, int basedOn) => here.Version == basedOn || here.DeletedAt is not null;

    /// <summary>The versions that can go: all but the newest few, and never the newest finished one.</summary>
    public static IReadOnlyList<ArtworkVersion> TooOld(IEnumerable<ArtworkVersion> versions)
    {
        var all = versions.OrderByDescending(v => v.Number).ToList();
        var finished = all.Find(v => v.Finished);
        return [.. all.Skip(KeptVersions).Where(v => v != finished)];
    }

    /// <summary>Whether these bytes are a picture of the app: a zipped list of steps, and nothing that unzips without end.</summary>
    public static bool IsPicture(byte[] packed)
    {
        if (packed.Length is 0 or > MostPacked)
        {
            return false;
        }

        try
        {
            using var open = new MemoryStream();
            using (var zip = new GZipStream(new MemoryStream(packed), CompressionMode.Decompress))
            {
                var part = new byte[64 * 1024];
                for (int read; (read = zip.Read(part)) > 0;)
                {
                    if (open.Length + read > MostOpen)
                    {
                        return false;
                    }

                    open.Write(part, 0, read);
                }
            }

            using var json = JsonDocument.Parse(open.GetBuffer().AsMemory(0, (int)open.Length), new JsonDocumentOptions { MaxDepth = 8 });
            var root = json.RootElement;
            return root.ValueKind == JsonValueKind.Object && IsSide(root, "width") && IsSide(root, "height") && IsFile(root, "lines") && IsFile(root, "map")
                && root.TryGetProperty("steps", out var steps) && steps.ValueKind == JsonValueKind.Array && steps.GetArrayLength() <= MostSteps
                && steps.EnumerateArray().All(s => s.ValueKind == JsonValueKind.Object && s.TryGetProperty("k", out var kind) && kind.ValueKind == JsonValueKind.String);
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException)
        {
            return false;
        }
    }

    private static bool IsSide(JsonElement root, string name) =>
        root.TryGetProperty(name, out var side) && side.ValueKind == JsonValueKind.Number && side.TryGetInt32(out var dots) && dots is > 0 and <= MostSide;

    /// <summary>A page's lines and map are named by their fingerprints; a free drawing has none.</summary>
    private static bool IsFile(JsonElement root, string name) =>
        !root.TryGetProperty(name, out var file) || file.ValueKind == JsonValueKind.Null || (file.ValueKind == JsonValueKind.String && file.GetString() is { Length: 64 } hash && hash.All(char.IsAsciiHexDigitLower));
}
