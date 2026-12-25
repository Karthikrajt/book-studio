using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using BookStudio.Core.Publishing;
using Microsoft.Extensions.Options;

namespace BookStudio.Infrastructure.Publishing;

/// <summary>Etsy settings ("Etsy" section). The owner normally connects the shop in Settings; these server values
/// (environment variables such as Etsy__ApiKey) are only a fallback until something is saved there.</summary>
public sealed class EtsyOptions
{
    /// <summary>The app's keystring and shared secret, as "keystring:secret" (Etsy's x-api-key format).</summary>
    public string ApiKey { get; set; } = "";

    /// <summary>A refresh token from connecting the shop outside the app. New ones are saved in the database.</summary>
    public string RefreshToken { get; set; } = "";
    public string ShopId { get; set; } = "";

    /// <summary>Etsy's category id for the listing (seller taxonomy). Colouring pages sit under Paper & Party Supplies.</summary>
    public long TaxonomyId { get; set; } = 1874;
    public string BaseUrl { get; set; } = "https://openapi.etsy.com/v3/";
    public string TokenUrl { get; set; } = "https://api.etsy.com/v3/public/oauth/token";
    public string ConnectUrl { get; set; } = "https://www.etsy.com/oauth/connect";

    /// <summary>How many days back the first sales import looks. Later imports start a little before the last one.</summary>
    public int FirstImportDays { get; set; } = 90;
}

/// <summary>Files to attach to a store listing.</summary>
public sealed record ListingFiles(byte[]? Pdf, string PdfName, byte[]? CoverPng)
{
    /// <summary>More digital files for the same listing, such as the A4 copy of the printable.</summary>
    public IReadOnlyList<(byte[] Pdf, string Name)> ExtraPdfs { get; init; } = [];

    /// <summary>Real inside pages of the printable, shown after the cover.</summary>
    public IReadOnlyList<byte[]> Previews { get; init; } = [];
}

/// <summary>A draft listing made on a store: its id, and whether it was real.</summary>
public sealed record StoreDraft(string StoreId, bool Live);

/// <summary>The uploads of one listing that are finished, kept so that a later try doesn't repeat them.</summary>
public sealed class UploadProgress(string? done, Func<string?, Task> save)
{
    private readonly List<string> steps = [.. (done ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)];

    public bool Has(string step) => steps.Contains(step);

    public Task AddAsync(string step)
    {
        steps.Add(step);
        return save(string.Join(',', steps));
    }

    /// <summary>Forgets everything, for a listing that has to be made again.</summary>
    public Task ResetAsync()
    {
        steps.Clear();
        return save(null);
    }
}

/// <summary>Creates draft listings on a store that has an API.</summary>
public interface IStoreClient
{
    Store Store { get; }

    /// <summary>Creates a draft listing with its pictures and files, and returns the store's id for it. When an
    /// earlier try already made one (<paramref name="existingId"/>), that listing is finished instead of making a
    /// second. <paramref name="created"/> is called with a new listing's id before anything is uploaded to it. When
    /// the store isn't connected the client only pretends and says so (<see cref="StoreDraft.Live"/> is false).
    /// <paramref name="progress"/> remembers finished uploads for a store that can't say which ones it has.</summary>
    Task<StoreDraft> CreateDraftAsync(Listing listing, ListingFiles files, string? existingId = null, Func<string, Task>? created = null, UploadProgress? progress = null, CancellationToken cancellationToken = default);

    /// <summary>Puts a finished draft on sale and checks with the store that it is. Safe to call again. Returns the
    /// page buyers see, when the store gives one.</summary>
    Task<string?> ReleaseAsync(string storeId, CancellationToken cancellationToken = default);

    /// <summary>Takes a listing off sale without deleting it.</summary>
    Task TakeOffAsync(string storeId, CancellationToken cancellationToken = default);
}

/// <summary>Etsy Open API v3: creates a draft digital listing, then uploads the pictures and the PDFs it doesn't have yet.</summary>
public sealed class EtsyClient(EtsyConnection etsy, IOptions<EtsyOptions> options) : IStoreClient
{
    public Store Store => Store.Etsy;

    public async Task<StoreDraft> CreateDraftAsync(Listing listing, ListingFiles files, string? existingId = null, Func<string, Task>? created = null, UploadProgress? progress = null, CancellationToken cancellationToken = default)
    {
        if (await etsy.CredentialsAsync(cancellationToken) is not { } credentials)
        {
            return new StoreDraft($"{PretendPrefix}{listing.Id:N}"[..24], Live: false);
        }

        var token = await etsy.AccessTokenAsync(credentials, cancellationToken);
        var shop = Uri.EscapeDataString(credentials.ShopId);
        HttpRequestMessage Request(HttpMethod method, string path) => etsy.Request(method, path, token, credentials.ApiKeyHeader);

        async Task<JsonArray> ResultsAsync(string path)
        {
            using var request = Request(HttpMethod.Get, path);
            return (await etsy.SendAsync(request, cancellationToken))["results"] as JsonArray ?? [];
        }

        var listingId = existingId is null || existingId.StartsWith(PretendPrefix, StringComparison.Ordinal) ? null : Uri.EscapeDataString(existingId);
        var picturesThere = new HashSet<int>();
        var filesThere = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (listingId is not null)
        {
            try
            {
                picturesThere = [.. (await ResultsAsync($"application/listings/{listingId}/images")).Select(i => i?["rank"]?.GetValue<int>() ?? 0)];
                filesThere = (await ResultsAsync($"application/shops/{shop}/listings/{listingId}/files")).Select(f => f?["filename"]?.ToString() ?? "").ToHashSet(StringComparer.OrdinalIgnoreCase);
            }
            catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                listingId = null; // The owner deleted that draft in Etsy: start again.
                picturesThere = [];
            }
        }

        if (listingId is null)
        {
            var form = new Dictionary<string, string>
            {
                ["quantity"] = "999",
                ["title"] = listing.Title.Length > 140 ? listing.Title[..140] : listing.Title,
                ["description"] = listing.Description,
                ["price"] = listing.Price.ToString("0.00", CultureInfo.InvariantCulture),
                ["who_made"] = "i_did",
                ["when_made"] = "made_to_order",
                ["taxonomy_id"] = options.Value.TaxonomyId.ToString(CultureInfo.InvariantCulture),
                ["type"] = "download",
                ["is_supply"] = "false",
                // Etsy charges for every renewal, so the owner decides about each one.
                ["should_auto_renew"] = "false",
                ["tags"] = string.Join(',', listing.Keywords.Take(13)),
            };
            using var create = Request(HttpMethod.Post, $"application/shops/{shop}/listings");
            create.Content = new FormUrlEncodedContent(form);
            var answer = await etsy.SendAsync(create, cancellationToken);
            listingId = answer["listing_id"]?.ToString() ?? throw new InvalidOperationException("Etsy returned no listing id.");
            if (created is not null)
            {
                await created(listingId);
            }
        }

        var pictures = files.CoverPng is { } cover ? new[] { cover }.Concat(files.Previews) : files.Previews;
        foreach (var (picture, index) in pictures.Select((p, i) => (p, i)))
        {
            var rank = index + 1;
            if (picturesThere.Contains(rank))
            {
                continue;
            }

            var name = index == 0 && files.CoverPng is not null ? "cover.png" : $"page-{rank}.png";
            using var image = Request(HttpMethod.Post, $"application/shops/{shop}/listings/{listingId}/images");
            image.Content = Upload("image", picture, "image/png", name, rank);
            await etsy.SendAsync(image, cancellationToken);
        }

        var pdfs = files.Pdf is { } main ? new[] { (Pdf: main, Name: files.PdfName) }.Concat(files.ExtraPdfs) : files.ExtraPdfs;
        foreach (var ((pdf, name), index) in pdfs.Select((p, i) => (p, i)))
        {
            if (filesThere.Contains(name))
            {
                continue;
            }

            using var file = Request(HttpMethod.Post, $"application/shops/{shop}/listings/{listingId}/files");
            var content = Upload("file", pdf, "application/pdf", name, index + 1);
            content.Add(new StringContent(name), "name");
            file.Content = content;
            await etsy.SendAsync(file, cancellationToken);
        }

        return new StoreDraft(listingId, Live: true);
    }

    /// <summary>The page buyers see on Etsy.</summary>
    public static string PageUrl(string storeId) => $"https://www.etsy.com/listing/{storeId}";

    public async Task<string?> ReleaseAsync(string storeId, CancellationToken cancellationToken = default)
    {
        await SetStateAsync(storeId, "active", cancellationToken);
        return PageUrl(storeId);
    }

    public Task TakeOffAsync(string storeId, CancellationToken cancellationToken = default) => SetStateAsync(storeId, "inactive", cancellationToken);

    /// <summary>Asks Etsy first (an earlier answer may have been lost), changes the state, then reads it back.</summary>
    private async Task SetStateAsync(string storeId, string state, CancellationToken cancellationToken)
    {
        var credentials = await etsy.CredentialsAsync(cancellationToken)
            ?? throw new InvalidOperationException("Etsy isn't connected. Connect it again in Settings → Etsy shop.");
        var token = await etsy.AccessTokenAsync(credentials, cancellationToken);
        var id = Uri.EscapeDataString(storeId);

        async Task<string> StateAsync()
        {
            using var read = etsy.Request(HttpMethod.Get, $"application/listings/{id}", token, credentials.ApiKeyHeader);
            return (await etsy.SendAsync(read, cancellationToken))["state"]?.ToString() ?? "unknown";
        }

        if (await StateAsync() == state)
        {
            return;
        }

        using var change = etsy.Request(HttpMethod.Patch, $"application/shops/{Uri.EscapeDataString(credentials.ShopId)}/listings/{id}", token, credentials.ApiKeyHeader);
        change.Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["state"] = state });
        await etsy.SendAsync(change, cancellationToken);
        if (await StateAsync() is var now && now != state)
        {
            throw new InvalidOperationException($"Etsy says the listing is \"{now}\", not \"{state}\".");
        }
    }

    /// <summary>Starts the made-up ids given while the shop isn't connected.</summary>
    private const string PretendPrefix = "fake-etsy-";

    private static MultipartFormDataContent Upload(string field, byte[] bytes, string type, string name, int rank)
    {
        var part = new ByteArrayContent(bytes);
        part.Headers.ContentType = new MediaTypeHeaderValue(type);
        return new MultipartFormDataContent { { part, field, name }, { new StringContent(rank.ToString(CultureInfo.InvariantCulture)), "rank" } };
    }
}
