using System.Globalization;
using System.Net.Http.Headers;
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
}

/// <summary>A draft listing made on a store: its id, and whether it was real.</summary>
public sealed record StoreDraft(string StoreId, bool Live);

/// <summary>Creates draft listings on a store that has an API.</summary>
public interface IStoreClient
{
    Store Store { get; }

    /// <summary>Creates a draft listing and returns the store's id for it. Drafts are never activated here:
    /// the owner checks and activates them in the store. When the store isn't connected the client only pretends
    /// and says so (<see cref="StoreDraft.Live"/> is false).</summary>
    Task<StoreDraft> CreateDraftAsync(Listing listing, ListingFiles files, CancellationToken cancellationToken = default);
}

/// <summary>Etsy Open API v3: creates a draft digital listing, then uploads the cover image and the PDF.</summary>
public sealed class EtsyClient(EtsyConnection etsy, IOptions<EtsyOptions> options) : IStoreClient
{
    public Store Store => Store.Etsy;

    public async Task<StoreDraft> CreateDraftAsync(Listing listing, ListingFiles files, CancellationToken cancellationToken = default)
    {
        if (await etsy.CredentialsAsync(cancellationToken) is not { } credentials)
        {
            return new StoreDraft($"fake-etsy-{listing.Id:N}"[..24], Live: false);
        }

        var token = await etsy.AccessTokenAsync(credentials, cancellationToken);
        var shop = Uri.EscapeDataString(credentials.ShopId);
        HttpRequestMessage Request(HttpMethod method, string path) => etsy.Request(method, path, token, credentials.ApiKeyHeader);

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
            ["tags"] = string.Join(',', listing.Keywords.Take(13)),
        };
        using var create = Request(HttpMethod.Post, $"application/shops/{shop}/listings");
        create.Content = new FormUrlEncodedContent(form);
        var created = await etsy.SendAsync(create, cancellationToken);
        var listingId = created["listing_id"]?.ToString() ?? throw new InvalidOperationException("Etsy returned no listing id.");

        if (files.CoverPng is { } cover)
        {
            using var image = Request(HttpMethod.Post, $"application/shops/{shop}/listings/{listingId}/images");
            var content = new MultipartFormDataContent();
            var part = new ByteArrayContent(cover);
            part.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            content.Add(part, "image", "cover.png");
            image.Content = content;
            await etsy.SendAsync(image, cancellationToken);
        }

        var pdfs = files.Pdf is { } main ? new[] { (Pdf: main, Name: files.PdfName) }.Concat(files.ExtraPdfs) : files.ExtraPdfs;
        foreach (var (pdf, name) in pdfs)
        {
            using var file = Request(HttpMethod.Post, $"application/shops/{shop}/listings/{listingId}/files");
            var content = new MultipartFormDataContent();
            var part = new ByteArrayContent(pdf);
            part.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            content.Add(part, "file", name);
            content.Add(new StringContent(name), "name");
            file.Content = content;
            await etsy.SendAsync(file, cancellationToken);
        }

        return new StoreDraft(listingId, Live: true);
    }
}
