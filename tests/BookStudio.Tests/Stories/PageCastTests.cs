using BookStudio.Core.Books;
using BookStudio.Core.Stories;

namespace BookStudio.Tests.Stories;

/// <summary>Who is on a page, and the profiles of the story's own characters (Phase 25, step 4).</summary>
public sealed class PageCastTests
{
    private static readonly string[] Heroes = ["Dishu", "Ruva"];

    [Theory]
    [InlineData("Ruva hugs the puppy on the step", "Ruva")]
    [InlineData("Dishu and Ruva wave from the gate", "Dishu,Ruva")]
    [InlineData("The brothers wave from the gate", null)]
    [InlineData("Dishu races his brother to the well", null)]
    [InlineData("They run home through the rain", null)]
    [InlineData("A quiet lane after the rain", null)]
    public void The_scene_says_who_is_there_and_when_unsure_everyone_counts(string scene, string? expected)
    {
        var on = PageCast.On(Heroes, scene);
        Assert.Equal(expected, on is null ? null : string.Join(",", on));
    }

    [Fact]
    public void The_story_plan_adds_a_hero_the_scene_does_not_name()
    {
        Assert.Equal(Heroes, PageCast.On(Heroes, "Dishu runs down the lane", ["Dishu", "Ruva"]));
        Assert.Empty(PageCast.On(Heroes, "Pepper sleeps by the well", ["Pepper"])!);
        Assert.Null(PageCast.On(Heroes, "Pepper sleeps beside him", ["Pepper"]));
    }

    [Theory]
    [InlineData("Dishu flies over the trees", "Super Dishu", true)]
    [InlineData("Captain Neel salutes", "Captain Ruva", false)]
    [InlineData("A dishualike word", "Dishu", false)]
    public void A_name_is_found_by_its_telling_word(string text, string name, bool there) =>
        Assert.Equal(there, PageCast.Mentions(text, name));

    [Fact]
    public void The_plan_keeps_five_full_profiles_and_gives_them_to_the_writer()
    {
        var cast = string.Join(",", Enumerable.Range(1, 7).Select(i => $$"""{"name":"Friend{{i}}","look":"a small goat","face":"white, brown eyes","clothes":null,"size":"up to Ruva's knee","always":"a red bell"}"""));
        var outline = StoryOutline.FromAnswer($$"""{"goal":"g","ending":"e","cast":[{"name":"","look":"x"},{{cast}}],"pages":[{"purpose":"p","action":"a"}]}""", null);

        Assert.Equal(StoryOutline.MaxCast, outline.Cast.Count);
        Assert.Equal("Friend1: a small goat; face and hair: white, brown eyes; size: up to Ruva's knee; always the same: a red bell.", outline.Cast[0].Describe());
        Assert.Contains("who always look like this: Friend1: a small goat", outline.ForWriter("Page"));
        Assert.Empty(StoryOutline.FromAnswer("""{"goal":"g","ending":"e","pages":[]}""", null).Cast);
    }

    [Fact]
    public void The_look_of_the_book_keeps_the_storys_characters_beside_the_heroes()
    {
        var goat = new BibleCharacter { Name = "Moti", Look = "a small goat", Always = "a red bell" };
        var bible = VisualBible.Parse(new VisualBible { Style = "Soft" }.WithCast("Dishu, a boy.", [goat]).ToJson())!;

        Assert.Equal([VisualBible.BrandHeroesName, "Moti"], bible.Characters.Select(c => c.Name));
        Assert.Equal(goat, Assert.Single(bible.OwnCast));
        Assert.Equal("Dishu, a boy. Moti: a small goat; always the same: a red bell.", bible.CastText());
        Assert.Contains("a red bell", bible.PromptText(forCover: false));
        Assert.Contains("a red bell", bible.AllText());
    }

    [Fact]
    public void A_look_written_before_profiles_reads_and_prints_as_it_did()
    {
        var bible = VisualBible.Parse("""{"style":"Soft","characters":[{"name":"Kiki","look":"a red bird."}]}""")!;
        Assert.Contains("Characters: Kiki: a red bird. ", bible.PromptText(forCover: false) + " ");
    }
}
