using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using BookStudio.Core.Publishing;
using BookStudio.Infrastructure.Settings;
using Microsoft.Extensions.Options;

namespace BookStudio.Infrastructure.Publishing;

/// <summary>Etsy settings ("Etsy" section). Secrets come from environment variables such as Etsy__ApiKey.</summary>
public sealed class EtsyOptions
{
    /// <summary>The app's key string and shared secret, as "keystring:secret" (Etsy's x-api-key format).</summary>
    public string ApiKey { get; set; } = "";

    /// <summary>The first OAuth refresh token from connecting the shop. New ones are saved in the database.</summary>
    public string RefreshToken { get; set; } = "";
    public string ShopId { get; set; } = "";

    /// <summary>Etsy's category id for the listing (seller taxonomy). Colouring pages sit under Paper & Party Supplies.</summary>
    public long TaxonomyId { get; set; } = 1874;
    public string BaseUrl { get; set; } = "https://openapi.etsy.com/v3/";
    public string TokenUrl { get; set; } = "https://api.etsy.com/v3/public/oauth/token";

    public bool IsConfigured => ApiKey.Length > 0 && RefreshToken.Length > 0 && ShopId.Length > 0;
}

/// <summary>Files to attach to a store listing.</summary>
public sealed record ListingFiles(byte[]? Pdf, string PdfName, byte[]? CoverPng)
{
    /// <summary>More digital files for the same listing, such as the A4 copy of the printable.</summary>
    public IReadOnlyList<(byte[] Pdf, string Name)> ExtraPdfs { get; init; } = [];
}

/// <summary>Creates draft listings on a store that has an API.</summary>
public interface IStoreClient
{
    Store Store { get; }

    /// <summary>True when real credentials are set; otherwise the client only pretends.</summary>
    bool IsLive { get; }

    /// <summary>Creates a draft listing and returns the store's id for it. Drafts are never activated here:
    /// the owner checks and activates them in the store.</summary>
    Task<string> CreateDraftAsync(Listing listing, ListingFiles files, CancellationToken cancellationToken = default);
}

/// <summary>Etsy Open API v3: creates a draft digital listing, then uploads the cover image and the PDF.</summary>
public sealed class EtsyClient(HttpClient http, IOptions<EtsyOptions> options, AppSettings settings) : IStoreClient
{
    private const string RefreshTokenKey = "Etsy:RefreshToken";

    public Store Store => Store.Etsy;
    public bool IsLive => options.Value.IsConfigured;

    public async Task<string> CreateDraftAsync(Listing listing, ListingFiles files, CancellationToken cancellationToken = default)
    {
        if (!IsLive)
        {
            return $"fake-etsy-{listing.Id:N}"[..24];
        }

        var o = options.Value;
        var token = await AccessTokenAsync(cancellationToken);

        var form = new Dictionary<string, string>
        {
            ["quantity"] = "999",
            ["title"] = listing.Title.Length > 140 ? listing.Title[..140] : listing.Title,
            ["description"] = listing.Description,
            ["price"] = listing.Price.ToString("0.00", CultureInfo.InvariantCulture),
            ["who_made"] = "i_did",
            ["when_made"] = "made_to_order",
            ["taxonomy_id"] = o.TaxonomyId.ToString(CultureInfo.InvariantCulture),
            ["type"] = "download",
            ["is_supply"] = "false",
            ["tags"] = string.Join(',', listing.Keywords.Take(13)),
        };
        using var create = Request(HttpMethod.Post, $"application/shops/{o.ShopId}/listings", token);
        create.Content = new FormUrlEncodedContent(form);
        var created = await SendAsync(create, cancellationToken);
        var listingId = created["listing_id"]?.ToString() ?? throw new InvalidOperationException("Etsy returned no listing id.");

        if (files.CoverPng is { } cover)
        {
            using var image = Request(HttpMethod.Post, $"application/shops/{o.ShopId}/listings/{listingId}/images", token);
            var content = new MultipartFormDataContent();
            var part = new ByteArrayContent(cover);
            part.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            content.Add(part, "image", "cover.png");
            image.Content = content;
            await SendAsync(image, cancellationToken);
        }

        var pdfs = files.Pdf is { } main ? new[] { (Pdf: main, Name: files.PdfName) }.Concat(files.ExtraPdfs) : files.ExtraPdfs;
        foreach (var (pdf, name) in pdfs)
        {
            using var file = Request(HttpMethod.Post, $"application/shops/{o.ShopId}/listings/{listingId}/files", token);
            var content = new MultipartFormDataContent();
            var part = new ByteArrayContent(pdf);
            part.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            content.Add(part, "file", name);
            content.Add(new StringContent(name), "name");
            file.Content = content;
            await SendAsync(file, cancellationToken);
        }

        return listingId;
    }

    private HttpRequestMessage Request(HttpMethod method, string path, string token)
    {
        var request = new HttpRequestMessage(method, new Uri(new Uri(options.Value.BaseUrl), path));
        request.Headers.Add("x-api-key", options.Value.ApiKey);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    /// <summary>Etsy access tokens last an hour; refresh tokens 90 days and change on each use, so the newest is saved.</summary>
    private async Task<string> AccessTokenAsync(CancellationToken cancellationToken)
    {
        var o = options.Value;
        var refresh = await settings.GetAsync(RefreshTokenKey, o.RefreshToken, cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Post, o.TokenUrl)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token",
                ["client_id"] = o.ApiKey.Split(':')[0],
                ["refresh_token"] = refresh,
            }),
        };
        var answer = await SendAsync(request, cancellationToken);
        var access = answer["access_token"]?.GetValue<string>() ?? throw new InvalidOperationException("Etsy returned no access token.");
        if (answer["refresh_token"]?.GetValue<string>() is { Length: > 0 } newRefresh)
        {
            await settings.SetAsync(RefreshTokenKey, newRefresh, cancellationToken);
        }

        return access;
    }

    private async Task<JsonNode> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var response = await http.SendAsync(request, cancellationToken);
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Etsy answered {(int)response.StatusCode}: {(text.Length > 400 ? text[..400] : text)}");
        }

        return JsonNode.Parse(text) ?? new JsonObject();
    }
}
