using System.Text.Json;
using BookStudio.Core.Stories;

namespace BookStudio.Infrastructure.Stories;

/// <summary>Reads the story library that is packed into the app (built by <c>data/story-library/build.py</c>).</summary>
public static class ClassicStoryFile
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public static ClassicStories Load()
    {
        using var stream = typeof(ClassicStoryFile).Assembly.GetManifestResourceStream("BookStudio.Infrastructure.stories.json")
            ?? throw new InvalidOperationException("The story library is missing from the app.");
        return new ClassicStories(JsonSerializer.Deserialize<List<ClassicStory>>(stream, Options) ?? []);
    }
}
