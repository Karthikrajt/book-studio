using System.Text.Json;
using BookStudio.Core.Things;

namespace BookStudio.Infrastructure.Things;

/// <summary>Reads the thing library and its flag pages, which are packed into the app (built by <c>data/thing-library/build.py</c>).</summary>
public static class ThingFile
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public static LibraryThings Load()
    {
        using var stream = Open("things.json");
        return new LibraryThings(JsonSerializer.Deserialize<List<LibraryThing>>(stream, Options) ?? []);
    }

    /// <summary>The page of a flag in colour, with pure black outlines.</summary>
    public static byte[] FlagPage(string code)
    {
        using var stream = Open($"flags.{code}.png");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    private static Stream Open(string name) => typeof(ThingFile).Assembly.GetManifestResourceStream($"BookStudio.Infrastructure.{name}")
        ?? throw new InvalidOperationException($"{name} is missing from the app.");
}
