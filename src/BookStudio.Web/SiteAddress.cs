using BookStudio.Web.Shop;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace BookStudio.Web;

/// <summary>One server, two sites (specs/039-shop-address). The gift shop, made of plain files, is at the main address.
/// Book Studio is under <see cref="Studio"/>. Its own address before December 2026 was the main one, so old Book Studio
/// links are sent on.</summary>
public static class SiteAddress
{
    public const string Studio = "/studio";

    /// <summary>The checks of the deploy script and the uptime monitor stay at the main address, and so does the page that
    /// advertisers read for the kids' app (<see cref="Kids.KidsApi"/>).</summary>
    private static readonly PathString[] Checks = ["/health", "/version", "/app-ads.txt"];

    /// <summary>The API of the shop and its admin portal (<see cref="Shop.ShopApi"/>). The app answers it, not the shop's files.</summary>
    private static readonly PathString Api = "/api";

    /// <summary>Where Book Studio's pages were before it moved. Only these are sent on; anything else belongs to the shop.</summary>
    private static readonly PathString[] OldStudio =
        ["/account", "/books", "/calendar", "/etsy", "/files", "/ideas", "/jobs", "/money", "/settings"];

    public enum Target
    {
        Studio,
        OldLink,
        Shop,
    }

    public static Target For(PathString path) =>
        path.StartsWithSegments(Studio, StringComparison.Ordinal, out var rest) ? (rest.HasValue ? Target.Studio : Target.OldLink)
        : path.StartsWithSegments(Studio) ? Target.OldLink
        : Array.Exists(Checks, c => path.StartsWithSegments(c)) || path.StartsWithSegments(Api) ? Target.Studio
        : Array.Exists(OldStudio, o => path.StartsWithSegments(o)) ? Target.OldLink
        : Target.Shop;

    /// <summary>Answers shop requests from <paramref name="shopFolder"/> and lets only Book Studio's own through, with
    /// <see cref="Studio"/> as their base. Without the folder (on a developer's computer) the main address opens Book Studio.</summary>
    public static IApplicationBuilder UseShopAndStudio(this IApplicationBuilder app, string shopFolder)
    {
        var hasShop = File.Exists(Path.Combine(shopFolder, "index.html"));
        app.MapWhen(http => For(http.Request.Path) == Target.OldLink, old => old.Run(http =>
        {
            var getting = HttpMethods.IsGet(http.Request.Method) || HttpMethods.IsHead(http.Request.Method);
            if (getting)
            {
                http.Response.Redirect(NewAddress(http.Request.Path) + http.Request.QueryString);
            }
            else
            {
                http.Response.StatusCode = StatusCodes.Status404NotFound;
            }

            return Task.CompletedTask;
        }));
        app.MapWhen(http => For(http.Request.Path) == Target.Shop, shop =>
        {
            if (hasShop)
            {
                UseShopFiles(shop, shopFolder);
            }

            shop.Run(async http =>
            {
                if (!hasShop && http.Request.Path == "/")
                {
                    http.Response.Redirect(Studio + "/");
                    return;
                }

                http.Response.StatusCode = StatusCodes.Status404NotFound;
                await http.Response.WriteAsync("This page doesn't exist.");
            });
        });
        app.UsePathBase(Studio);
        return app;
    }

    // Book Studio's pages need "/studio/" exactly: with the last slash, and in small letters.
    private static string NewAddress(PathString path) =>
        Studio + (path.StartsWithSegments(Studio, out var rest) ? (rest.HasValue ? rest : new PathString("/")) : path);

    private static void UseShopFiles(IApplicationBuilder shop, string folder)
    {
        var files = new PhysicalFileProvider(folder);
        shop.UseResponseCompression();
        shop.UseShopPages(folder);
        shop.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
        shop.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = files,
            OnPrepareResponse = KeepInBrowser,
        });
    }

    private static void KeepInBrowser(StaticFileResponseContext context)
    {
        // The build puts a fingerprint in the names under /assets, so those never change. Pictures and films may be
        // redrawn under the same name: a browser keeps them for an hour. The page itself is checked at every visit.
        var headers = context.Context.Response.Headers;
        headers.CacheControl = context.Context.Request.Path.StartsWithSegments("/assets") ? "public, max-age=31536000, immutable"
            : context.File.Name.EndsWith(".html", StringComparison.OrdinalIgnoreCase) ? "no-cache"
            : "public, max-age=3600";
        headers.XContentTypeOptions = "nosniff";
    }
}
