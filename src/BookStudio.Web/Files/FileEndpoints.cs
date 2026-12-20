using BookStudio.Core.Common;
using BookStudio.Web.Auth;
using Hangfire.Dashboard;
using Microsoft.AspNetCore.StaticFiles;

namespace BookStudio.Web.Files;

public static class FileEndpoints
{
    private static readonly FileExtensionContentTypeProvider ContentTypes = new();

    /// <summary>Serves book files (drawings, PDFs) to signed-in owners only. ?download=1 saves instead of showing.</summary>
    public static IEndpointRouteBuilder MapFileEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/files/{**path}", (string path, bool? download, IFileStore files) =>
        {
            try
            {
                if (!files.Exists(path))
                {
                    return Results.NotFound();
                }

                var type = ContentTypes.TryGetContentType(path, out var t) ? t : "application/octet-stream";
                var name = download == true ? Path.GetFileName(path) : null;
                return Results.File(files.FullPath(path), type, name, enableRangeProcessing: true);
            }
            catch (ArgumentException)
            {
                return Results.NotFound();
            }
        });
        return endpoints;
    }
}

/// <summary>Lets only a fully signed-in owner (password and authenticator code) open the job dashboard.</summary>
public sealed class OwnerDashboardFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context) =>
        AuthPolicies.HasPassedTwoFactor(context.GetHttpContext().User);
}
