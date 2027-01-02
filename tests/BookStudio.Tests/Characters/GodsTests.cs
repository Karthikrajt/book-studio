using BookStudio.Core.Books;
using BookStudio.Core.Characters;
using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Characters;
using BookStudio.Infrastructure.Stories;

namespace BookStudio.Tests.Characters;

public sealed class GodsTests
{
    private static readonly ClassicCharacters Characters = ClassicCharacterFile.Load();
    private static readonly ClassicStories Stories = ClassicStoryFile.Load();
    private static readonly Gods Library = new(Characters, Stories);
    private static readonly ContentSafety Safety = new();

    private static ClassicCharacter God(string name) => Library.All.Single(c => c.Name == name);

    [Fact]
    public void Every_group_has_gods_and_nobody_else_gets_in()
    {
        Assert.True(Library.All.Count >= 690);
        Assert.All(Library.All, c => Assert.Contains(Gods.GroupOf(c)!, Gods.Groups));
        Assert.All(Gods.Groups, g => Assert.NotEmpty(Library.Search(new GodSearch(Group: g))));
        Assert.Null(Library.Find(Characters.All.First(c => c.Name == "Cinderella").Id));
        Assert.Null(Library.Find("CHAR-9999"));
    }

    [Theory]
    [InlineData("Ganesha", "Shiva, Ganesha and Murugan")]
    [InlineData("Lakshmi", "Goddesses of India")]
    [InlineData("Krishna", "Krishna and his friends")]
    [InlineData("Rama", "Rama, Hanuman and the Ramayana")]
    [InlineData("Mariamman", "Village and regional gods of India")]
    [InlineData("Zeus", "Greece and Rome")]
    [InlineData("Ra", "Egypt")]
    [InlineData("Thor", "Northern and Celtic Europe")]
    public void A_god_stands_in_its_group_and_has_stories_or_not(string name, string group) =>
        Assert.Equal(group, Gods.GroupOf(God(name)));

    [Fact]
    public void A_god_has_the_stories_it_is_in()
    {
        var krishna = God("Krishna");
        var stories = Library.StoriesOf(krishna);
        Assert.Contains(stories, s => s.Name == "Krishna and Sudama");
        Assert.All(stories, s => Assert.Contains(krishna.Id, s.Characters));
        Assert.Equal(stories.OrderBy(s => s.Characters[0] == krishna.Id ? 0 : 1), stories);
        Assert.Equal("Shiva", Library.Search(new GodSearch())[0].Name);
        Assert.InRange(Library.ForColouring(krishna).Count, 2, StoryPartRules.MaxStories);
        Assert.All(Library.ForColouring(krishna), s => Assert.True(s.Ready));
        Assert.All(Library.Search(new GodSearch(WithStories: true)), g => Assert.Contains(Library.StoriesOf(g), s => s.Ready));
        Assert.Contains(krishna, Library.Search(new GodSearch("krishna")));
    }

    [Fact]
    public void A_colouring_book_takes_several_stories_only_when_one_chosen_god_is_in_all_of_them()
    {
        var krishna = God("Krishna");
        var own = Library.ForColouring(krishna);
        var other = Stories.All.First(s => s is { Ready: true, True: false } && !s.Characters.Contains(krishna.Id));
        foreach (var type in new[] { BookType.Colouring, BookType.ColourByExample })
        {
            Assert.Null(StoryLibrary.Problem(type, null, own, [krishna.Id]));
            Assert.NotNull(StoryLibrary.Problem(type, null, own));
            Assert.NotNull(StoryLibrary.Problem(type, null, [.. own, other], [krishna.Id]));
        }

        // Any other book still tells one story, and one book never has more stories than a collection.
        Assert.NotNull(StoryLibrary.Problem(BookType.PictureStory, null, own, [krishna.Id]));
        var many = Enumerable.Repeat(own[0], StoryPartRules.MaxStories + 1).ToList();
        Assert.NotNull(StoryLibrary.Problem(BookType.Colouring, null, many, [krishna.Id]));
        Assert.True(string.Join(',', many.Skip(1).Select(s => s.Id)).Length <= StoryLibrary.MaxIdsLength);
    }

    [Fact]
    public void Gods_can_be_taught_in_drawing_steps_without_weapons()
    {
        var murugan = God("Murugan");
        Assert.Null(LibraryStars.Problem(BookType.HowToDraw, [murugan], Safety));
        Assert.Equal("Murugan", Assert.Single(LibraryStars.NamedIn("learn to draw Murugan", BookType.HowToDraw, Characters, Safety)).Name);
        Assert.DoesNotContain("spear", LibraryStars.Cast([murugan], Safety)[0].Describe());
    }
}
