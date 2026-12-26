using System.Text.Json;
using BookStudio.Core.Characters;

namespace BookStudio.Infrastructure.Characters;

/// <summary>Reads the character library that is packed into the app (built by <c>data/character-library/build.py</c>).</summary>
public static class ClassicCharacterFile
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public static ClassicCharacters Load()
    {
        using var stream = typeof(ClassicCharacterFile).Assembly.GetManifestResourceStream("BookStudio.Infrastructure.master_characters.json")
            ?? throw new InvalidOperationException("The character library is missing from the app.");
        return new ClassicCharacters(JsonSerializer.Deserialize<List<ClassicCharacter>>(stream, Options) ?? []);
    }
}
