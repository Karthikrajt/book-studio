using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;

namespace BookStudio.Infrastructure;

/// <summary>Loads bookstudio.json (store rules, spending defaults, AI model names), shared by the web app
/// and the worker. It goes first, so appsettings files and environment variables can override any value.</summary>
public static class SharedConfiguration
{
    public static void AddBookStudioDefaults(this IConfigurationManager configuration)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "bookstudio.json");
        var source = new JsonConfigurationSource { Path = path, Optional = false, ReloadOnChange = false };
        source.ResolveFileProvider();
        configuration.Sources.Insert(0, source);
    }
}
