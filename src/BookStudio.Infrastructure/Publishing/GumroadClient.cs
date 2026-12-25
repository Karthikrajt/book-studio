using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Imaging;

namespace BookStudio.Infrastructure.Publishing;

/// <summary>The Gumroad API v2: a draft product with its files and pictures, and putting it on or off sale.</summary>
public sealed class GumroadClient(GumroadConnection gumroad) : IStoreClient
{
    /// <summary>Starts the made-up ids given while Gumroad isn't connected.</summary>
    private const string PretendPrefix = "fake-gumroad-";

    /// <summary>The biggest picture Gumroad takes.</summary>
    private const int MaxPictureBytes = 10 * 1024 * 1024;

    public Store Store => Store.Gumroad;

    public async Task<StoreDraft> CreateDraftAsync(Listing listing, ListingFiles files, string? existingId = null, Func<string, Task>? created = null, UploadProgress? progress = null, CancellationToken cancellationToken = default)
    {
        if (await gumroad.TokenAsync(cancellationToken) is null)
        {
            return new StoreDraft($"{PretendPrefix}{listing.Id:N}"[..28], Live: false);
        }

        progress ??= new UploadProgress(null, _ => Task.CompletedTask);
        var id = existingId is null || existingId.StartsWith(PretendPrefix, StringComparison.Ordinal) ? null : existingId;
        if (id is not null && !await ExistsAsync(id, cancellationToken))
        {
            id = null; // The owner deleted that draft in Gumroad: start again.
        }

        if (id is null)
        {
            await progress.ResetAsync();
            id = await CreateAsync(listing.Title, Html(listing.Description), listing.Price, listing.Keywords, cancellationToken);
            if (created is not null)
            {
                await created(id);
            }
        }

        async Task OnceAsync(string step, Func<Task> work)
        {
            if (!progress.Has(step))
            {
                await work();
                await progress.AddAsync(step);
            }
        }

        var pdfs = files.Pdf is { } main ? [(Pdf: main, Name: files.PdfName), .. files.ExtraPdfs] : files.ExtraPdfs;
        if (pdfs.Count > 0)
        {
            await OnceAsync("files", async () =>
            {
                var urls = new List<(string Url, string Name)>();
                foreach (var (pdf, name) in pdfs)
                {
                    urls.Add((await UploadFileAsync(name, pdf, cancellationToken), Path.GetFileNameWithoutExtension(name)));
                }

                await SetFilesAsync(id, urls, cancellationToken);
            });
        }

        if (files.CoverPng is { } cover)
        {
            await OnceAsync("cover", () => AddCoverAsync(id, "cover.png", cover, cancellationToken));
        }

        foreach (var (page, index) in files.Previews.Select((p, i) => (p, i)))
        {
            await OnceAsync($"page-{index + 1}", () => AddCoverAsync(id, $"page-{index + 1}.png", page, cancellationToken));
        }

        if (files.CoverPng is { } square)
        {
            await OnceAsync("square", () => SetThumbnailAsync(id, "cover-square.png", SquarePicture.From(square), cancellationToken));
        }

        return new StoreDraft(id, Live: true);
    }

    public async Task<string?> ReleaseAsync(string storeId, CancellationToken cancellationToken = default)
    {
        // Gumroad is asked first: an earlier answer may have been lost.
        var product = await GetAsync(storeId, cancellationToken);
        if (!OnSale(product))
        {
            try
            {
                await CallAsync(HttpMethod.Put, Product(storeId) + "/enable", null, cancellationToken);
            }
            catch (HttpRequestException ex) when (ex.Message.Contains("payment method", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Gumroad needs to know where to pay you. Add PayPal in Gumroad → Settings → Payments, then press Try again on the book.", ex);
            }

            product = await GetAsync(storeId, cancellationToken);
            if (!OnSale(product))
            {
                throw new InvalidOperationException("Gumroad didn't put the book on sale. Look at the product in Gumroad.");
            }
        }

        return Text(product["short_url"]) is { Length: <= 500 } url && url.StartsWith("https://", StringComparison.Ordinal) ? url : null;
    }

    public async Task TakeOffAsync(string storeId, CancellationToken cancellationToken = default)
    {
        if (!OnSale(await GetAsync(storeId, cancellationToken)))
        {
            return;
        }

        await CallAsync(HttpMethod.Put, Product(storeId) + "/disable", null, cancellationToken);
        if (OnSale(await GetAsync(storeId, cancellationToken)))
        {
            throw new InvalidOperationException("Gumroad says the book is still on sale. Unpublish it in Gumroad.");
        }
    }

    private static bool OnSale(JsonObject product) => Text(product["published"]) == "true";

    private async Task<bool> ExistsAsync(string id, CancellationToken cancellationToken)
    {
        try
        {
            await GetAsync(id, cancellationToken);
            return true;
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound || ex.Message.Contains("not found", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
    }

    /// <summary>Gumroad shows descriptions as HTML, so the text is made safe and its paragraphs are kept.</summary>
    public static string Html(string text) => string.Concat(text.ReplaceLineEndings("\n").Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(p => $"<p>{WebUtility.HtmlEncode(p).Replace("\n", "<br>", StringComparison.Ordinal)}</p>"));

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
        if (png.Length > MaxPictureBytes)
        {
            throw new InvalidOperationException($"{fileName} is bigger than 10 MB, the most Gumroad takes for a picture.");
        }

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
