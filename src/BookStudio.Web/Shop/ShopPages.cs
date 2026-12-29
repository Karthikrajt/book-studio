using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using BookStudio.Core.Shop;
using BookStudio.Infrastructure.Shop;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Web.Shop;

/// <summary>The few shop pages the server writes itself, for search engines and links people share: the home page's
/// "keep out" sign while the shop is closed, one address per product, the site map and robots.txt. The page's look comes
/// from the built files and isn't changed.</summary>
public static partial class ShopPages
{
    /// <summary>What the shop's and the admin portal's pages may load: their own files and Razorpay's payment window.</summary>
    public const string Policy = "default-src 'self'; script-src 'self' https://checkout.razorpay.com; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob: https://*.razorpay.com; font-src 'self' data:; media-src 'self'; "
        + "connect-src 'self' https://*.razorpay.com; frame-src 'self' https://api.razorpay.com https://checkout.razorpay.com; object-src 'none'; base-uri 'self'; form-action 'self' https://api.razorpay.com; frame-ancestors 'none'";

    private const string Preview = "new-year-preview";

    public static void UseShopPages(this IApplicationBuilder shop, string folder) => shop.Use(async (http, next) =>
    {
        var headers = http.Response.Headers;
        headers.ContentSecurityPolicy = Policy;
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers.XFrameOptions = "DENY";
        if (http.Request.Path == "/" && http.Request.Query.ContainsKey(Preview))
        {
            // The admin portal shows the real shop front in a frame while the New Year's page is being set up. No other site can.
            (headers.ContentSecurityPolicy, headers.XFrameOptions) = (Policy.Replace("frame-ancestors 'none'", "frame-ancestors 'self'", StringComparison.Ordinal), "SAMEORIGIN");
        }

        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        var path = http.Request.Path.Value ?? "/";
        if (!HttpMethods.IsGet(http.Request.Method) || !(path is "/" or "/index.html" or "/robots.txt" or "/sitemap.xml" || path.StartsWith("/product/", StringComparison.Ordinal) || IsPageFile(path)))
        {
            await next(http);
            return;
        }

        if (IsPageFile(path))
        {
            // The built pages under their own names show samples or products, so they wait for the opening too.
            if (await http.OnlyCountdownAsync(await http.RequestServices.GetRequiredService<ShopSettingsStore>().GetNewYearAsync(http.RequestAborted))) http.Response.Redirect("/");
            else await next(http);
            return;
        }

        try
        {
            await WriteAsync(http, path, folder);
        }
        catch (Exception ex) when (ex is not OperationCanceledException && !http.Response.HasStarted && path is "/" or "/index.html")
        {
            // The database is down: the landing page itself is a plain file and still opens.
            http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("BookStudio.Shop").LogError(ex, "The home page was sent as it is");
            (http.Response.ContentType, http.Response.Headers.CacheControl) = ("text/html; charset=utf-8", "no-cache");
            // Before the opening nobody can be recognised as the team now, so everybody gets the countdown.
            var soon = SoonFile(_newYear, (http.RequestServices.GetService<TimeProvider>() ?? TimeProvider.System).GetUtcNow());
            var hidden = _newYear.OnlyCountdown && File.Exists(Path.Combine(folder, soon));
            await http.Response.WriteAsync(await File.ReadAllTextAsync(Path.Combine(folder, hidden ? soon : PageFile(folder, _selling, NewYearPhase.Off)), http.RequestAborted), http.RequestAborted);
        }
    });

    /// <summary>Whether real products were on sale the last time the database answered.</summary>
    private static volatile bool _selling;

    /// <summary>The New Year's settings the last time the database answered.</summary>
    private static volatile NewYearSettings _newYear = new();

    /// <summary>The page of the closed shop: the countdown or the New Year's wish, and nothing else (prerender.js).</summary>
    private static string SoonFile(NewYearSettings n, DateTimeOffset now) => n.ClosedPhaseAt(now) == NewYearPhase.Countdown ? "soon.html" : "soon-celebration.html";

    private static bool IsPageFile(string path) => path.EndsWith(".html", StringComparison.OrdinalIgnoreCase) && path.LastIndexOf('/') == 0 && path != "/index.html";

    /// <summary>With real products the page built for them is sent, so that nobody ever sees a sample beside them.</summary>
    private static string PageFile(string folder, bool selling, NewYearPhase phase)
    {
        var name = selling && File.Exists(Path.Combine(folder, "open.html")) ? "open" : "index";
        var festive = $"{name}-{phase.ToString().ToLowerInvariant()}.html"; // Around New Year the first look is already the night sky, so nothing jumps.
        return phase != NewYearPhase.Off && File.Exists(Path.Combine(folder, festive)) ? festive : name + ".html";
    }

    private static async Task WriteAsync(HttpContext http, string path, string folder)
    {
        var ct = http.RequestAborted;
        var db = http.RequestServices.GetRequiredService<ShopDbContext>();
        var store = await http.RequestServices.GetRequiredService<ShopSettingsStore>().GetAsync(ct);
        var site = store.SiteUrl.Length > 0 ? store.SiteUrl : $"{http.Request.Scheme}://{http.Request.Host}";
        http.Response.Headers.CacheControl = "no-cache";
        var newYear = _newYear = await http.RequestServices.GetRequiredService<ShopSettingsStore>().GetNewYearAsync(ct);
        var closed = await http.OnlyCountdownAsync(newYear);
        var findable = store.Open && !closed;
        switch (path)
        {
            case "/robots.txt":
                await http.Response.WriteAsync(findable ? $"User-agent: *\nDisallow: /admin\nDisallow: /studio\nDisallow: /api\nAllow: /api/v1/images\nSitemap: {site}/sitemap.xml\n" : "User-agent: *\nDisallow: /\n", ct);
                return;
            case "/sitemap.xml":
                XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
                var products = findable ? await db.Products.AsNoTracking().Where(p => p.Status == ProductStatus.Active).Select(p => new { p.Slug, p.UpdatedAt }).ToListAsync(ct) : [];
                http.Response.ContentType = "application/xml; charset=utf-8";
                await http.Response.WriteAsync(new XElement(ns + "urlset", new XElement(ns + "url", new XElement(ns + "loc", site + "/")),
                    products.Select(p => new XElement(ns + "url", new XElement(ns + "loc", $"{site}/product/{p.Slug}"), new XElement(ns + "lastmod", p.UpdatedAt.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture))))).ToString(), ct);
                return;
        }

        if (closed)
        {
            if (path != "/" || http.Request.Query.ContainsKey(Preview))
            {
                http.Response.Redirect("/"); // A product's page, or the preview without the team's sign-in.
                return;
            }

            http.Response.ContentType = "text/html; charset=utf-8";
            await http.Response.WriteAsync(await File.ReadAllTextAsync(Path.Combine(folder, SoonFile(newYear, http.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow())), ct), ct);
            return;
        }

        _selling = await db.Products.AnyAsync(p => p.Status == ProductStatus.Active, ct);
        // A page can't know yet whether it is on a phone, so a New Year for only one of them waits for the script.
        var phase = path is "/" or "/index.html" && !http.Request.Query.ContainsKey(Preview) && newYear is { OnComputers: true, OnPhones: true } ? newYear.PhaseAt(http.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow()) : NewYearPhase.Off;
        var page = await File.ReadAllTextAsync(Path.Combine(folder, PageFile(folder, _selling, phase)), ct);
        // Only an open shop with real products belongs in a search engine.
        if (store.Open && _selling)
        {
            page = KeepOut().Replace(page, "");
        }

        if (path.StartsWith("/product/", StringComparison.Ordinal))
        {
            var slug = path["/product/".Length..].TrimEnd('/');
            var product = await ShopApi.Shown(db).FirstOrDefaultAsync(p => p.Slug == slug, ct);
            http.Response.StatusCode = product is null ? StatusCodes.Status404NotFound : StatusCodes.Status200OK;
            page = page.Replace("<head>", "<head>\n    <base href=\"/\" />", StringComparison.Ordinal);
            if (product is not null)
            {
                page = Dress(page, product, site);
            }
        }

        http.Response.ContentType = "text/html; charset=utf-8";
        await http.Response.WriteAsync(page, ct);
    }

    private static string Dress(string page, Product p, string site)
    {
        static string Safe(string text) => WebUtility.HtmlEncode(text);
        var title = p.SeoTitle ?? $"{p.Name} | Dhi-Ruv’s Adventure";
        var words = p.SeoDescription ?? (p.ShortDescription.Length > 0 ? p.ShortDescription : ShopDb.Short(p.Description, 160));
        var picture = p.Images.OrderBy(i => i.Sort).Select(i => site + ShopViews.Picture(i.Url)).FirstOrDefault();
        var url = $"{site}/product/{p.Slug}";
        var prices = p.Variants.Where(v => v.Active).Select(v => v.CurrentPrice).ToList();
        var data = JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["@context"] = "https://schema.org", ["@type"] = "Product", ["name"] = p.Name, ["description"] = words, ["image"] = picture, ["brand"] = p.Brand is null ? null : new Dictionary<string, object> { ["@type"] = "Brand", ["name"] = p.Brand },
            ["offers"] = prices.Count == 0 ? null : new Dictionary<string, object> { ["@type"] = "AggregateOffer", ["priceCurrency"] = "INR", ["lowPrice"] = prices.Min(), ["highPrice"] = prices.Max(), ["offerCount"] = prices.Count, ["url"] = url },
        });
        var extra = new StringBuilder().Append("<link rel=\"canonical\" href=\"").Append(Safe(url)).Append("\" />\n    <meta property=\"og:type\" content=\"product\" /><meta property=\"og:title\" content=\"").Append(Safe(title)).Append("\" /><meta property=\"og:description\" content=\"").Append(Safe(words)).Append("\" />");
        if (picture is not null)
        {
            extra.Append("<meta property=\"og:image\" content=\"").Append(Safe(picture)).Append("\" />");
        }

        // The JSON writer turns < into \u003C, so a product's words can't close the script.
        extra.Append("<script type=\"application/ld+json\">").Append(data).Append("</script>");
        page = Title().Replace(page, _ => $"<title>{Safe(title)}</title>", 1);
        page = Description().Replace(page, _ => $"<meta name=\"description\" content=\"{Safe(words)}\" />", 1);
        return page.Replace("</head>", extra + "\n  </head>", StringComparison.Ordinal);
    }

    [GeneratedRegex("<title>.*?</title>", RegexOptions.Singleline)]
    private static partial Regex Title();

    [GeneratedRegex("<meta name=\"description\"[^>]*>")]
    private static partial Regex Description();

    [GeneratedRegex("<meta name=\"robots\"[^>]*>")]
    private static partial Regex KeepOut();
}
