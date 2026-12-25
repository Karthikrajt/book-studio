using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace BookStudio.Infrastructure.Publishing;

/// <summary>The Gumroad API v2 calls the app needs: a draft product, its files and its pictures.</summary>
public sealed class GumroadClient(GumroadConnection gumroad)
{
    /// <summary>Gumroad asks for files in parts of 100 MB. Printables are far smaller, so the app sends one part.</summary>
    public const int MaxFileBytes = 100 * 1024 * 1024;

    /// <summary>Makes a product that is not on sale and returns its id.</summary>
    public async Task<string> CreateAsync(string name, string description, decimal price, IEnumerable<string> tags, CancellationToken cancellationToken = default)
    {
        var form = new List<KeyValuePair<string, string>>
        {
            new("name", name),
            new("description", description),
            new("price", Cents(price)),
            new("price_currency_type", "usd"),
        };
        form.AddRange(tags.Select(t => new KeyValuePair<string, string>("tags[]", t)));
        var answer = await CallAsync(HttpMethod.Post, "products", form, cancellationToken);
        return Text(answer["product"]?["id"]) ?? throw new InvalidOperationException("Gumroad returned no product id.");
    }

    /// <summary>Uploads one file and returns the address to attach it with. The confirm call works only once, so after
    /// any failure the file starts again from the beginning.</summary>
    public async Task<string> UploadFileAsync(string fileName, byte[] bytes, CancellationToken cancellationToken = default)
    {
        if (bytes.Length is 0 or > MaxFileBytes)
        {
            throw new InvalidOperationException($"{fileName} is {(bytes.Length == 0 ? "empty" : "bigger than 100 MB")}, so it can't go to Gumroad.");
        }

        var start = await CallAsync(HttpMethod.Post, "files/presign",
            [new("filename", fileName), new("file_size", bytes.Length.ToString(CultureInfo.InvariantCulture))], cancellationToken);
        if (Text(start["upload_id"]) is not { } uploadId || Text(start["key"]) is not { } key
            || start["parts"] is not JsonArray { Count: 1 } parts || Text(parts[0]?["presigned_url"]) is not { } address)
        {
            throw new InvalidOperationException($"Gumroad's upload answer isn't what the app expects ({Fields(start)}).");
        }

        var receipt = await gumroad.PutBytesAsync(address, bytes, new Dictionary<string, string> { ["Content-Type"] = "application/pdf" }, cancellationToken)
            ?? throw new InvalidOperationException("Gumroad's file storage gave no receipt for the upload.");
        var done = await CallAsync(HttpMethod.Post, "files/complete",
        [
            new("upload_id", uploadId),
            new("key", key),
            new("parts[][part_number]", Text(parts[0]?["part_number"]) ?? "1"),
            new("parts[][etag]", receipt),
        ], cancellationToken);
        return Text(done["file_url"]) ?? Text(start["file_url"]) ?? throw new InvalidOperationException("Gumroad returned no address for the file.");
    }

    /// <summary>Sets the product's files. Gumroad deletes any file that is left out, so this is always the whole list.</summary>
    public Task SetFilesAsync(string productId, IEnumerable<(string Url, string Name)> files, CancellationToken cancellationToken = default) =>
        CallAsync(HttpMethod.Put, Product(productId),
            files.SelectMany(f => new KeyValuePair<string, string>[] { new("files[][url]", f.Url), new("files[][name]", f.Name) }), cancellationToken);

    /// <summary>Adds a picture to the product's page, after the ones already there.</summary>
    public async Task AddCoverAsync(string productId, string fileName, byte[] png, CancellationToken cancellationToken = default) =>
        await CallAsync(HttpMethod.Post, Product(productId) + "/covers", [new("signed_blob_id", await UploadPictureAsync(fileName, png, cancellationToken))], cancellationToken);

    /// <summary>Sets the small square picture shown in lists.</summary>
    public async Task SetThumbnailAsync(string productId, string fileName, byte[] png, CancellationToken cancellationToken = default) =>
        await CallAsync(HttpMethod.Post, Product(productId) + "/thumbnail", [new("signed_blob_id", await UploadPictureAsync(fileName, png, cancellationToken))], cancellationToken);

    /// <summary>What Gumroad holds for a product.</summary>
    public async Task<JsonObject> GetAsync(string productId, CancellationToken cancellationToken = default) =>
        (await CallAsync(HttpMethod.Get, Product(productId), null, cancellationToken))["product"] as JsonObject
            ?? throw new InvalidOperationException("Gumroad returned no product.");

    public Task DeleteAsync(string productId, CancellationToken cancellationToken = default) =>
        CallAsync(HttpMethod.Delete, Product(productId), null, cancellationToken);

    /// <summary>The names (never the values) in an answer, to compare with what the app expects.</summary>
    public static string Fields(JsonObject answer) => string.Join(", ", answer.Select(p => p.Value is JsonArray list ? $"{p.Key}[{list.Count}]" : p.Key));

    private async Task<string> UploadPictureAsync(string fileName, byte[] png, CancellationToken cancellationToken)
    {
        // MD5 is what the storage uses to check that the picture arrived whole; it protects nothing.
#pragma warning disable CA5351
        var checksum = Convert.ToBase64String(MD5.HashData(png));
#pragma warning restore CA5351
        var place = await CallAsync(HttpMethod.Post, "direct_uploads",
        [
            new("blob[filename]", fileName),
            new("blob[byte_size]", png.Length.ToString(CultureInfo.InvariantCulture)),
            new("blob[checksum]", checksum),
            new("blob[content_type]", "image/png"),
        ], cancellationToken);
        if (Text(place["signed_id"]) is not { } id || place["direct_upload"] is not JsonObject upload || Text(upload["url"]) is not { } address)
        {
            throw new InvalidOperationException($"Gumroad's picture answer isn't what the app expects ({Fields(place)}).");
        }

        var headers = (upload["headers"] as JsonObject ?? []).ToDictionary(h => h.Key, h => h.Value?.ToString() ?? "");
        await gumroad.PutBytesAsync(address, png, headers, cancellationToken);
        return id;
    }

    private async Task<JsonObject> CallAsync(HttpMethod method, string path, IEnumerable<KeyValuePair<string, string>>? form, CancellationToken cancellationToken)
    {
        var token = await gumroad.TokenAsync(cancellationToken)
            ?? throw new InvalidOperationException("Gumroad isn't connected. Connect it in Settings → Gumroad.");
        using var request = gumroad.Request(method, path, token);
        request.Content = form is null ? null : new FormUrlEncodedContent(form);
        return await gumroad.SendAsync(request, cancellationToken);
    }

    private static string Product(string id) => "products/" + Uri.EscapeDataString(id);

    private static string Cents(decimal price) => decimal.Round(price * 100, 0, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture);

    private static string? Text(JsonNode? node) => node is JsonValue && node.ToString() is { Length: > 0 } text ? text : null;
}
