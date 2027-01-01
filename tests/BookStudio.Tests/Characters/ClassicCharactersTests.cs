using BookStudio.Core.Characters;
using BookStudio.Infrastructure.Characters;

namespace BookStudio.Tests.Characters;

/// <summary>The character library as it is packed into the app, and searching in it.</summary>
public sealed class ClassicCharactersTests
{
    private static readonly ClassicCharacters Library = ClassicCharacterFile.Load();

    private static readonly string[] Cleared = ["Verified Public Domain", "Traditional Folklore"];

    [Fact]
    public void Library_has_two_thousand_different_characters_in_thirteen_categories()
    {
        Assert.True(Library.All.Count >= 2000);
        Assert.Equal(13, Library.Categories.Count);
        Assert.Equal(Library.All.Count, Library.All.Select(c => c.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void Every_character_has_its_story_source_look_and_drawing_words()
    {
        Assert.DoesNotContain(Library.All, c => new[] { c.Name, c.Story, c.Author, c.Year, c.Country, c.Category, c.Kind, c.Look, c.Summary, c.AgeRange, c.Popularity, c.Source, c.Copyright, c.CopyrightNotes, c.Eligibility, c.Checked, c.DrawingWords }.Any(string.IsNullOrWhiteSpace));
    }

    [Fact]
    public void Only_cleared_characters_are_ready_to_use()
    {
        Assert.All(Library.All, c => Assert.Equal(Cleared.Contains(c.Copyright), c.ReadyToUse));
    }

    [Theory]
    [InlineData("Gandhi")]
    [InlineData("Nehru")]
    [InlineData("Shivaji")]
    public void Names_the_law_protects_are_not_in_the_library(string name)
    {
        Assert.DoesNotContain(Library.All, c => c.Name.Contains(name, StringComparison.OrdinalIgnoreCase) || c.OtherNames.Any(o => o.Contains(name, StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>The cover check refused a Puss in Boots drawn from the library's own words, because they described the film's cat.</summary>
    [Theory]
    [InlineData("Puss in Boots", "ginger", "orange", "green eyes", "feather")]
    [InlineData("Beauty", "brown hair", "yellow", "gold", "blue dress")]
    [InlineData("The Beast", "mane", "horn", "blue eyes")]
    [InlineData("The Uninvited Fairy", "violet", "purple", "black", "staff")]
    [InlineData("Rapunzel", "golden", "blonde", "green eyes", "lilac", "purple")]
    [InlineData("The Sea Witch", "purple", "white hair")]
    [InlineData("The Snow Queen", "ice-white hair", "blonde", "sparkling")]
    [InlineData("Masha of the Bear", "pink", "headscarf")]
    [InlineData("Aladdin", "vest", "red cap", "fez")]
    [InlineData("Alice", "long hair", "blonde", "blue dress")]
    [InlineData("Dorothy Gale", "braid", "plait", "ruby")]
    [InlineData("Merlin", "blue", "stars", "white beard")]
    [InlineData("The Cuca", "yellow hair", "blonde")]
    public void A_character_with_a_famous_film_does_not_have_the_films_look(string name, params string[] filmLook)
    {
        var character = Assert.Single(Library.All, c => c.Name == name);
        var words = $"{character.Look} {character.Clothing} {string.Join(' ', character.Accessories)}";

        Assert.DoesNotContain(filmLook, w => words.Contains(w, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Search_finds_a_character_by_another_name_without_accents()
    {
        var library = new ClassicCharacters([Make("1", "Yaśodā", other: "Jashoda"), Make("2", "Birbal")]);

        Assert.Equal("1", Assert.Single(library.Search(new CharacterSearch("yasoda"))).Id);
        Assert.Equal("1", Assert.Single(library.Search(new CharacterSearch(" JASHODA "))).Id);
        Assert.Empty(library.Search(new CharacterSearch("nobody")));
    }

    [Fact]
    public void Search_shows_names_before_stories_and_the_best_known_first()
    {
        var library = new ClassicCharacters([
            Make("1", "Helper", story: "Cinderella"),
            Make("2", "Cinderella's Prince", popularity: "Very well known"),
            Make("3", "Cinderella", popularity: "World famous")]);

        Assert.Equal(["3", "2", "1"], library.Search(new CharacterSearch("cinder")).Select(c => c.Id));
    }

    [Fact]
    public void Search_narrows_by_category_country_age_and_ready_to_use()
    {
        var library = new ClassicCharacters([
            Make("1", "A") with { Category = "Fables", Country = "India", AgeRange = "3-8", ReadyToUse = true },
            Make("2", "B") with { Category = "Fables", Country = "Greece", AgeRange = "7-12" }]);

        Assert.Equal(2, library.Search(new CharacterSearch(Category: "Fables")).Count);
        Assert.Equal("2", Assert.Single(library.Search(new CharacterSearch(Country: "Greece"))).Id);
        Assert.Equal("1", Assert.Single(library.Search(new CharacterSearch(AgeRange: "3-8"))).Id);
        Assert.Equal("1", Assert.Single(library.Search(new CharacterSearch(ReadyOnly: true))).Id);
    }

    private static ClassicCharacter Make(string id, string name, string? other = null, string story = "Tale", string popularity = "Rare") =>
        new() { Id = id, Name = name, OtherNames = other is null ? [] : [other], Story = story, Popularity = popularity };
}
