using System.Diagnostics;
using System.Security.Claims;
using System.Threading.RateLimiting;
using BookStudio.Core.Shop;
using BookStudio.Infrastructure.Shop;
using BookStudio.Web.Kids;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BookStudio.Web.Shop;

/// <summary>Who may do what in the shop's API. Customers and the team have their own cookies, apart from each other and
/// from Book Studio's, so signing in to one opens nothing else.</summary>
public static class ShopAccess
{
    public const string Customer = "shop.auth", Admin = "shop.admin";
    public const string StrictLimit = "shop-strict", WriteLimit = "shop-write";

    /// <summary>Set while the password was right but the authenticator code is still missing.</summary>
    public const string CodeNeeded = "code-needed";
    private const string Stamp = "stamp";

    public static void AddShopAccess(this WebApplicationBuilder builder)
    {
        // Emailed links and authenticator codes. Book Studio has its own; both kinds of user share the names.
        new IdentityBuilder(typeof(ShopUser), typeof(ShopRole), builder.Services).AddDefaultTokenProviders();
        builder.Services.AddScoped<GoogleSignIn>();
        builder.Services.AddScoped<ShopAccounts>();
        builder.Services.AddHttpClient(GoogleSignIn.Client).RemoveAllLoggers();
        builder.Services.AddAuthentication().AddCookie(Customer, o => Cookie(o, TimeSpan.FromDays(30))).AddCookie(Admin, o => Cookie(o, TimeSpan.FromHours(10)));
        builder.Services.AddAuthorizationBuilder()
            .AddPolicy(Customer, p => p.AddAuthenticationSchemes(Customer).RequireAuthenticatedUser())
            .AddPolicy(Admin, p => p.AddAuthenticationSchemes(Admin).RequireAuthenticatedUser().RequireAssertion(c => !c.User.HasClaim(CodeNeeded, "yes")))
            .AddPolicy(CodeNeeded, p => p.AddAuthenticationSchemes(Admin).RequireAuthenticatedUser());

        var strict = builder.Configuration.GetValue("Shop:StrictPerMinute", 12);
        builder.Services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = async (c, cancellationToken) => await (c.HttpContext.IsKidsApi() ? KidsApi.TooFast(c.HttpContext) : Problem(StatusCodes.Status429TooManyRequests, "Too many tries. Please wait a minute.")).ExecuteAsync(c.HttpContext);
            FixedWindowRateLimiterOptions PerMinute(int n) => new() { PermitLimit = n, Window = TimeSpan.FromMinutes(1) };
            static string Ip(HttpContext http) => http.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            o.AddPolicy(StrictLimit, http => RateLimitPartition.GetFixedWindowLimiter(Ip(http), _ => PerMinute(strict)));
            o.AddPolicy(WriteLimit, http => RateLimitPartition.GetFixedWindowLimiter(Ip(http), _ => PerMinute(strict * 5)));
        });
        builder.Services.ConfigureHttpJsonOptions(o =>
        {
            o.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
            o.SerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles; // An order knows its lines, and each line its order.
        });
        builder.Services.AddOpenApi("v1");
    }

    private static void Cookie(CookieAuthenticationOptions o, TimeSpan life)
    {
        // Lax, not Strict: coming back from Google or an email link must find the visitor signed in.
        (o.Cookie.HttpOnly, o.Cookie.SameSite, o.Cookie.SecurePolicy, o.Cookie.Path) = (true, SameSiteMode.Lax, CookieSecurePolicy.SameAsRequest, "/");
        (o.ExpireTimeSpan, o.SlidingExpiration) = (life, true);
        o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
        o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
        o.Events.OnValidatePrincipal = CheckAsync;
    }

    /// <summary>Every request looks the account up again: a blocked account, a changed password or a taken role counts at once.</summary>
    private static async Task CheckAsync(CookieValidatePrincipalContext c)
    {
        var db = c.HttpContext.RequestServices.GetRequiredService<ShopDbContext>();
        var id = c.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        var user = await db.Users.AsNoTracking().Where(u => u.Id == id).Select(u => new { u.SecurityStamp, u.Blocked, u.IsStaff }).FirstOrDefaultAsync(c.HttpContext.RequestAborted);
        var admin = c.Scheme.Name == Admin;
        if (user is null || user.Blocked || user.SecurityStamp != c.Principal!.FindFirstValue(Stamp) || (admin && !user.IsStaff))
        {
            c.RejectPrincipal();
            await c.HttpContext.SignOutAsync(c.Scheme.Name);
            return;
        }

        if (admin)
        {
            var allowed = await (from link in db.UserRoles join claim in db.RoleClaims on link.RoleId equals claim.RoleId where link.UserId == id && claim.ClaimType == ShopRole.PermissionClaim select claim.ClaimValue!).Distinct().ToListAsync(c.HttpContext.RequestAborted);
            c.Principal!.AddIdentity(new ClaimsIdentity(allowed.Select(p => new Claim(ShopRole.PermissionClaim, p))));
        }
    }

    public static Task SignInAsync(HttpContext http, string scheme, ShopUser user, bool codeNeeded = false, bool remember = true)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, user.Id), new(ClaimTypes.Email, user.Email!), new(Stamp, user.SecurityStamp!) };
        if (codeNeeded)
        {
            claims.Add(new Claim(CodeNeeded, "yes"));
        }

        return http.SignInAsync(scheme, new ClaimsPrincipal(new ClaimsIdentity(claims, scheme)), new AuthenticationProperties { IsPersistent = remember && !codeNeeded });
    }

    /// <summary>The signed-in customer's id, or null for a guest.</summary>
    public static async Task<string?> CustomerIdAsync(this HttpContext http) =>
        (await http.AuthenticateAsync(Customer)).Principal?.FindFirstValue(ClaimTypes.NameIdentifier);

    /// <summary>Whether a signed-in member of the shop's team is looking.</summary>
    public static async Task<bool> IsTeamAsync(this HttpContext http) =>
        (await http.AuthenticateAsync(Admin)).Principal is { } who && !who.HasClaim(CodeNeeded, "yes");

    /// <summary>Until the owner opens the shop, visitors get only the New Year page (NewYearSettings.OnlyCountdown).</summary>
    public static async Task<bool> OnlyCountdownAsync(this HttpContext http, NewYearSettings newYear) =>
        newYear.OnlyCountdown && !await http.IsTeamAsync();

    /// <summary>The endpoint is part of the shop that is closed until the owner opens it. Before that it answers only the team.</summary>
    public static TBuilder ClosedWithTheShop<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            var newYear = await http.RequestServices.GetRequiredService<ShopSettingsStore>().GetNewYearAsync(http.RequestAborted);
            return await http.OnlyCountdownAsync(newYear) ? Problem(StatusCodes.Status403Forbidden, "The shop isn’t open yet.") : await next(context);
        });

    public static string Id(this HttpContext http) => http.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";

    /// <summary>The team member's email address, as written in the log.</summary>
    public static string By(this HttpContext http) => http.User.FindFirstValue(ClaimTypes.Email) ?? "";

    public static string? Ip(this HttpContext http) => http.Connection.RemoteIpAddress?.ToString();

    public static bool May(this HttpContext http, string permission) => http.User.HasClaim(ShopRole.PermissionClaim, permission);

    /// <summary>The endpoint needs this permission. Without it the answer is 403, whatever the page showed.</summary>
    public static TBuilder Needs<TBuilder>(this TBuilder builder, string permission) where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilter(async (context, next) => context.HttpContext.May(permission) ? await next(context) : Problem(StatusCodes.Status403Forbidden, "Your role doesn't allow this."));

    public static IResult Problem(int status, string message, string? field = null) =>
        Results.Problem(message, statusCode: status, extensions: field is null ? null : new Dictionary<string, object?> { ["field"] = field });

    /// <summary>For everything under /api except the kids' app: answers in JSON, never a page; no other site can make a visitor's browser
    /// change something; and a failure shows its message only when the message was written for people.</summary>
    public static void UseShopApi(this IApplicationBuilder app) => app.Use(async (http, next) =>
    {
        if (!http.Request.Path.StartsWithSegments("/api") || http.IsKidsApi()) // The kids' app has its own rules: it has no cookies to protect.
        {
            await next(http);
            return;
        }

        if (http.Features.Get<IStatusCodePagesFeature>() is { } pages)
        {
            pages.Enabled = false;
        }

        var headers = http.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.CacheControl = "no-store";
        headers["Referrer-Policy"] = "no-referrer";
        headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
        var safe = HttpMethods.IsGet(http.Request.Method) || HttpMethods.IsHead(http.Request.Method);
        var webhook = http.Request.Path.Value!.Contains("/webhooks/", StringComparison.Ordinal);
        if (!safe && !webhook && http.Request.Headers.XRequestedWith != "shop")
        {
            // A form or link on another site can't send this header, and our API lets no other site ask for it.
            await Problem(StatusCodes.Status400BadRequest, "This request didn't come from the shop's own page.").ExecuteAsync(http);
            return;
        }

        try
        {
            await next(http);
        }
        catch (Exception ex) when (!http.Response.HasStarted && !http.RequestAborted.IsCancellationRequested)
        {
            http.Response.StatusCode = StatusCodes.Status200OK;
            await Answer(ex, http).ExecuteAsync(http);
        }
    });

    private static IResult Answer(Exception ex, HttpContext http)
    {
        switch (ex)
        {
            case ShopRuleException rule:
                return Problem(StatusCodes.Status400BadRequest, rule.Message, rule.Field);
            case IntegrationException other:
                return Problem(StatusCodes.Status502BadGateway, other.Message);
            case BadHttpRequestException bad:
                return Problem(bad.StatusCode, "The shop couldn't read this request.");
            case DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } }:
                return Problem(StatusCodes.Status409Conflict, "Something else still uses this, or it is no longer there.");
            case DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } }:
                return Problem(StatusCodes.Status409Conflict, "This already exists.");
            case DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.StringDataRightTruncation or PostgresErrorCodes.NumericValueOutOfRange } }:
                return Problem(StatusCodes.Status400BadRequest, "One of the texts or numbers is too long.");
            default:
                http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("BookStudio.Shop").LogError(ex, "{Method} {Path} failed", http.Request.Method, http.Request.Path);
                return Problem(StatusCodes.Status500InternalServerError, $"Something went wrong here. Please try again. (Number for support: {Activity.Current?.TraceId.ToString() ?? http.TraceIdentifier})");
        }
    }

    /// <summary>Reads one uploaded file, not larger than allowed.</summary>
    public static async Task<(byte[] Bytes, string Name)> FileAsync(this HttpRequest request, int most, CancellationToken cancellationToken)
    {
        if (request.HttpContext.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } size)
        {
            size.MaxRequestBodySize = most + 100_000;
        }

        var form = request.HasFormContentType ? await request.ReadFormAsync(new Microsoft.AspNetCore.Http.Features.FormOptions { MultipartBodyLengthLimit = most + 100_000 }, cancellationToken) : null;
        var file = form?.Files.Count == 1 ? form.Files[0] : throw new ShopRuleException("Choose one file.", "file");
        if (file.Length > most)
        {
            throw new ShopRuleException($"The file is too big. At most {most / 1024 / 1024} MB.", "file");
        }

        using var memory = new MemoryStream();
        await file.CopyToAsync(memory, cancellationToken);
        return (memory.ToArray(), file.FileName);
    }
}

/// <summary>One page of a long list.</summary>
public sealed record PageOf<T>(IReadOnlyList<T> Items, int Total, int Page, int Size);

/// <summary>Which page of a list is asked for, from the address.</summary>
public sealed class Paging
{
    [FromQuery] public int? Page { get; set; }
    [FromQuery] public int? Size { get; set; }
    [FromQuery] public string? Q { get; set; }

    /// <summary>The search words for ILIKE, with its special signs switched off.</summary>
    public string? Like => string.IsNullOrWhiteSpace(Q) ? null : $"%{Q.Trim().Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal)}%";

    public async Task<PageOf<TOut>> ReadAsync<T, TOut>(IQueryable<T> query, Func<T, TOut> shape, CancellationToken cancellationToken)
    {
        var (page, size) = (Math.Clamp(Page ?? 1, 1, 1_000_000), Math.Clamp(Size ?? 25, 1, 100));
        var total = await query.CountAsync(cancellationToken);
        return new PageOf<TOut>([.. (await query.Skip((page - 1) * size).Take(size).ToListAsync(cancellationToken)).Select(shape)], total, page, size);
    }
}
