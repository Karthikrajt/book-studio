using System.Reflection;
using System.Security.Claims;
using BookStudio.Core.Books;
using BookStudio.Infrastructure;
using BookStudio.Infrastructure.Data;
using BookStudio.Infrastructure.Identity;
using BookStudio.Infrastructure.Jobs;
using BookStudio.Infrastructure.Kids;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Settings;
using BookStudio.Web;
using BookStudio.Infrastructure.Shop;
using BookStudio.Web.Files;
using BookStudio.Web.Kids;
using BookStudio.Web.Shop;
using Hangfire;
using BookStudio.Web.Auth;
using BookStudio.Web.Components;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddBookStudioDefaults();

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// On the VPS the app sits behind Nginx, which ends HTTPS and forwards plain HTTP from 127.0.0.1.
// Trust the X-Forwarded-* headers so the app sees the real scheme (https) and client address.
// Only loopback proxies are trusted (the default), so these headers can't be spoofed from outside.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
});

// The gift shop's page and scripts are sent compressed. Only the shop uses this: Book Studio's pages hold sign-in tokens.
builder.Services.AddResponseCompression(options => options.EnableForHttps = true);

// Database, AI (fake until keys are set), files, generators and the job queue client.
builder.Services.AddBookStudioDatabase(builder.Configuration);
builder.Services.AddBookStudioServices(builder.Configuration);

// Sign-in: ASP.NET Core Identity with a required authenticator (TOTP) code. There is no public sign-up.
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();
builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = IdentityConstants.ApplicationScheme;
        options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
    })
    .AddIdentityCookies();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/account/login";
    // Signed in with the password but not yet with an authenticator code: go and set one up.
    options.AccessDeniedPath = "/account/authenticator";
    options.ExpireTimeSpan = TimeSpan.FromDays(14);
    options.SlidingExpiration = true;
    options.Cookie.Name = "bookstudio.auth";
    // As before the move to /studio, so nobody is signed out by it and signing out removes the older cookie too.
    options.Cookie.Path = "/";
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
});
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    // Keep the "passed two-factor" claim when the cookie is refreshed.
    options.OnRefreshingPrincipal = context =>
    {
        var amr = context.CurrentPrincipal?.FindFirst(AuthPolicies.AmrClaim);
        if (amr is not null && context.NewPrincipal?.Identity is ClaimsIdentity identity && !identity.HasClaim(c => c.Type == AuthPolicies.AmrClaim))
        {
            identity.AddClaim(new Claim(amr.Type, amr.Value));
        }

        return Task.CompletedTask;
    };
});
builder.Services.AddIdentityCore<AppUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.SignIn.RequireConfirmedAccount = false;
        options.Password.RequiredLength = 10;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireDigit = false;
        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddEntityFrameworkStores<BookStudioDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

builder.Services.AddAuthorizationBuilder()
    // Every page and endpoint needs the password AND the authenticator code, unless it says otherwise.
    .SetFallbackPolicy(new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .RequireClaim(AuthPolicies.AmrClaim, AuthPolicies.MfaValue)
        .Build())
    .AddPolicy(AuthPolicies.PasswordOnly, policy => policy.RequireAuthenticatedUser());

// The gift shop's customers and team: their own accounts, cookies and limits (specs/043-online-shop).
builder.AddShopAccess();
builder.Services.AddScoped<OrderDoor>();

// The kids' phone app (docs/kids-app).
builder.AddKidsApi();

builder.Services.AddSingleton(new SetupCode(
    builder.Configuration["Setup:CodePath"] ?? Path.Combine(builder.Environment.ContentRootPath, "App_Data", "setup-code.txt")));

var app = builder.Build();

// Bring the database up to date before serving. One web process on one server, so this is safe.
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<BookStudioDbContext>();
    await db.Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<ShopDbContext>().Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<KidsDbContext>().Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<ShopSeed>().RunAsync();
    await scope.ServiceProvider.GetRequiredService<PromptLibrary>().SeedAsync();
    await scope.ServiceProvider.GetRequiredService<BookStudio.Infrastructure.Characters.CharacterStudio>().SeedAsync();
    await scope.ServiceProvider.GetRequiredService<BookStudio.Infrastructure.Characters.CharacterStudio>().SeedFriendsAsync();
    await scope.ServiceProvider.GetRequiredService<BookStudio.Infrastructure.Characters.CharacterStudio>().SeedGrandparentsAsync();
    if (await scope.ServiceProvider.GetRequiredService<Branding>().UseBrandLogoAsync())
    {
        // Books waiting at Gate 2 get the new logo too; books past Gate 2 keep the files that were approved.
        var jobs = scope.ServiceProvider.GetRequiredService<IBackgroundJobClient>();
        foreach (var id in await db.Books.Where(b => b.Status == BookStatus.DraftReady).Select(b => b.Id).ToListAsync())
        {
            jobs.Enqueue<BookJobs>(j => j.RebuildDraftFiles(id, CancellationToken.None));
        }
    }

    if (!await db.Users.AnyAsync())
    {
        scope.ServiceProvider.GetRequiredService<SetupCode>().EnsureExists();
        app.Logger.LogWarning("No account exists yet. Open /studio/account/setup and enter the code from the set-up code file.");
    }
}

app.UseForwardedHeaders();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseHttpsRedirection();

// The gift shop at the main address, Book Studio under /studio. Everything below this line is Book Studio only.
app.UseShopAndStudio(builder.Configuration["Shop:Path"] ?? Path.Combine(app.Environment.ContentRootPath, "shop"));

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseShopApi();
app.UseKidsApi();
// Named here so that addresses are matched after /studio has been taken off, not before.
app.UseRouting();

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets().AllowAnonymous();

// Simple check that the app is up; used by the deploy script and monitoring.
app.MapGet("/health", () => Results.Text("ok")).AllowAnonymous();

// Deeper check for the uptime monitor: the database answers and the night worker has checked in within two minutes.
// Says only "ok" or what is down, nothing else.
app.MapGet("/health/ready", async (BookStudioDbContext db, JobStorage jobs, CancellationToken cancellationToken) =>
{
    if (!await db.Database.CanConnectAsync(cancellationToken))
    {
        return Results.Text("database down", statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    var workerSeen = jobs.GetMonitoringApi().Servers().Any(s => s.Heartbeat is { } beat && DateTime.UtcNow - beat < TimeSpan.FromMinutes(2));
    return workerSeen ? Results.Text("ok") : Results.Text("worker down", statusCode: StatusCodes.Status503ServiceUnavailable);
}).AllowAnonymous();

// Shows which build is running (version and git commit), so a deploy can be checked from the phone.
var version = typeof(Program).Assembly
    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";
app.MapGet("/version", () => Results.Text(version)).AllowAnonymous();

app.MapAccountEndpoints();
app.MapEtsyEndpoints();
app.MapFileEndpoints();
app.MapShopApi();
app.MapAdminApi();
app.MapKidsApi();
app.MapStudioDoor();
// The description of the shop's API, for the team only.
app.MapOpenApi("/api/{documentName}/openapi.json").RequireAuthorization(ShopAccess.Admin);

// Background jobs: see, retry or delete them. Owner only (password + authenticator).
app.MapHangfireDashboard("/jobs", new DashboardOptions
{
    Authorization = [new OwnerDashboardFilter()],
    DashboardTitle = "Book Studio jobs",
    AppPath = SiteAddress.Studio + "/",
});

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
