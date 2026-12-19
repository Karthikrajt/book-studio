using System.Reflection;
using BookStudio.Web.Components;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);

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

// Keep the data-protection keys (used for sign-in cookies and antiforgery tokens) on disk,
// so a deploy or restart doesn't sign the owner out. The path is set in appsettings.Production.json.
var keysPath = builder.Configuration["DataProtection:KeysPath"];
if (!string.IsNullOrWhiteSpace(keysPath))
{
    builder.Services.AddDataProtection()
        .SetApplicationName("BookStudio")
        .PersistKeysToFileSystem(new DirectoryInfo(keysPath));
}

var app = builder.Build();

app.UseForwardedHeaders();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();

// Simple check that the app is up; used by the deploy script and monitoring.
app.MapGet("/health", () => Results.Text("ok"));

// Shows which build is running (version and git commit), so a deploy can be checked from the phone.
var version = typeof(Program).Assembly
    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";
app.MapGet("/version", () => Results.Text(version));

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
