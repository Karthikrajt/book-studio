using BookStudio.Core.Books;
using BookStudio.Core.Characters;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Characters;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Imaging;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Settings;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Books;

/// <summary>"Colouring with example" books whose pages differ, bold outlines, and books for adults.</summary>
public sealed class VariedPagesTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    [Theory]
    [InlineData(3)]
    [InlineData(11)]
    public void Outlines_become_bold_once(int thin)
    {
        var page = new GreyBitmap(2850, 2850);
        page.DrawLine(300, 300, 2500, 300, thin);
        page.DrawLine(300, 600, 2500, 2500, thin);

        ColourTrace.Embolden(page);

        var across = Enumerable.Range(200, 200).Count(y => page[1000, y] == 0);
        Assert.InRange(across, thin + 6, 21);
        var again = (byte[])page.Pixels.Clone();
        ColourTrace.Embolden(page);
        Assert.True(page.Pixels.Zip(again).Count(p => p.First != p.Second) < again.Count(p => p == 0) / 4);
    }

    [Fact]
    public void A_page_without_lines_stays_empty()
    {
        var page = new GreyBitmap(300, 300);
        ColourTrace.Embolden(page);
        Assert.All(page.Pixels, p => Assert.Equal(255, p));
    }

    [Fact]
    public void A_fact_is_printed_only_once()
    {
        ColouringGenerator.PlannedPage Page(string? fact) => new("a scene", "A name", fact);
        var plan = ColouringGenerator.WithoutRepeatedFacts(new(null, null, null, null, [Page("He leaps over the sea."), Page(null), Page("he leaps over the sea"), Page("Lotus leaves float.")]));

        Assert.Equal(["He leaps over the sea.", null, null, "Lotus leaves float."], plan.Pages.Select(p => p.Fact));
    }

    [Fact]
    public void Only_books_for_adults_leave_the_brothers_out()
    {
        Assert.True(GrownUps.WithoutBrothers(BookType.ColourByExample, "adults "));
        Assert.False(GrownUps.WithoutBrothers(BookType.ColourByExample, "9-12"));
        Assert.False(GrownUps.WithoutBrothers(BookType.PictureStory, "Adults"));
        Assert.Equal(("For", "Adults"), GrownUps.Badge("Adults"));
        Assert.Equal(("Ages", "4-8"), GrownUps.Badge("4-8"));

        var texts = new BookTexts();
        Assert.Equal("Welcome!", texts.ForReaders("Adults").WelcomeHeading);
        Assert.Equal("", texts.ForReaders("Adults").BrandTagline);
        Assert.Same(texts, texts.ForReaders("3-6"));

        Assert.Contains("\"For Adults\" badge", CoverLayoutPrompt.ForPaintedWords("Brand", null, "A Title", null, "Adults", true));
        Assert.DoesNotContain("children", CoverLayoutPrompt.ForPaintedWords("Brand", null, "A Title", null, "Adults", true));
        Assert.Contains("wooden sign", CoverLayoutPrompt.ForPaintedWords("Brand", null, "A Title", null, "4-8", true));
    }

    private TestServices Services(RecordingModels models) => new(database, configure: s =>
    {
        s.AddScoped<BookStudio.Core.Ai.IImageModel>(_ => models);
        s.AddScoped<BookStudio.Core.Ai.IVisionModel>(_ => models);
        s.AddScoped<BookStudio.Core.Ai.ITextModel>(_ => models);
    });

    private static async Task<Guid> MakeAsync(TestServices services, string ages, HeroPresence? heroes = null, bool library = true)
    {
        var hanuman = ClassicCharacterFile.Load().All.Single(c => c.Name == "Hanuman").Id;
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();
        var id = (await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
            new NewIdea(BookType.ColourByExample, "Scenes", "Hanuman", "Ramayana", ages, 14, null, null, HeroPresence: heroes, LibraryCharacters: library ? [hanuman] : null), "owner")).Id;
        await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(id, null);
        return id;
    }

    private static async Task DrawAsync(TestServices services, Guid id)
    {
        using var scope = services.Scope();
        await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(id, "owner", null);
        await services.Get<ColouringGenerator>(scope).GenerateAsync(id);
    }

    [Fact]
    public async Task Every_page_is_drawn_with_its_own_view_and_colours()
    {
        var models = new RecordingModels();
        await using var services = Services(models);
        var id = await MakeAsync(services, "4-8");
        await DrawAsync(services, id);

        using var scope = services.Scope();
        var generator = services.Get<ColouringGenerator>(scope);
        var looks = new List<ColouringGenerator.PageLook>();
        for (var number = 1; number <= 80; number++)
        {
            looks.Add(await generator.PageLookAsync(number, CancellationToken.None));
        }

        // The same view in the same colours never comes back, and neighbours share neither.
        Assert.Equal(80, looks.Select(l => (l.View, l.Colours)).Distinct().Count());
        Assert.All(looks.Zip(looks.Skip(1)), p => Assert.True(p.First.View != p.Second.View && p.First.Colours != p.Second.Colours && p.First.Clothes != p.Second.Clothes));

        var plan = models.Texts.First(t => t.PromptKey == "colouring.page-list").Prompt;
        Assert.Contains($"Page 14: {looks[13].View}; {looks[13].Colours}.", plan);
        Assert.DoesNotContain("for ADULTS", plan);

        var drawn = models.Images.Where(i => i.PromptKey == "example.picture").ToList();
        Assert.Equal(14, drawn.Count);
        foreach (var (picture, look) in drawn.Zip(looks))
        {
            Assert.Contains(look.View, picture.Prompt);
            Assert.Contains(look.Colours, picture.Prompt);
            Assert.Contains($"the cloth Hanuman wears is {look.Clothes}", picture.Prompt);
            Assert.DoesNotContain("Use of colour:", picture.Prompt);
            Assert.DoesNotContain("for ADULTS", picture.Prompt);
        }

        Assert.Contains(models.Checks, c => c.PromptKey == "example.vision-check" && c.Question.Contains($"the cloth Hanuman wears is {looks[0].Clothes}"));
        Assert.Contains("Colours:", models.Images.Single(i => i.PromptKey == "colouring.cover-art").Prompt);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_book_for_adults_has_a_grown_up_style_and_no_brothers(bool library)
    {
        var models = new RecordingModels();
        await using var services = Services(models);
        // The owner's choice of pages for the brothers doesn't count in a book for adults.
        var id = await MakeAsync(services, "Adults", HeroPresence.SomePages, library);
        await DrawAsync(services, id);

        using var scope = services.Scope();
        var book = await TestBooks.LoadAsync(services, scope, id);
        Assert.Equal(BookStatus.DraftReady, book.Status);
        Assert.Equal(HeroPresence.None, book.HeroPresence);
        Assert.All(book.CurrentVersion!.Pages, p => Assert.False(p.WithHeroes));
        Assert.Contains("for ADULTS", models.Texts.First(t => t.PromptKey == "colouring.page-list").Prompt);
        Assert.Contains("for ADULTS", models.Texts.First(t => t.PromptKey == "book.visual-bible").Prompt);
        Assert.All(models.Images, i => Assert.Contains("for ADULTS", i.Prompt));
        Assert.All(models.Images, i => Assert.DoesNotContain("Dishu", i.Prompt));
        Assert.Equal(library, models.Images.Single(i => i.PromptKey == "colouring.cover-art").Prompt.Contains("Show Hanuman:"));
    }

    [Fact]
    public async Task A_new_cover_of_an_older_book_for_adults_leaves_the_brothers_out()
    {
        var models = new RecordingModels();
        await using var services = Services(models);
        var id = await MakeAsync(services, "4-8");
        await DrawAsync(services, id);
        Assert.Contains("Dishu", models.Images.Single(i => i.PromptKey == "colouring.cover-art").Prompt);
        using (var scope = services.Scope())
        {
            // As books for adults were made before.
            var book = await services.Db(scope).Books.FirstAsync(b => b.Id == id);
            book.AgeRange = "Adults";
            await services.Db(scope).SaveChangesAsync();
        }

        using (var scope = services.Scope())
        {
            await services.Get<ColouringGenerator>(scope).DrawCoverOptionAsync(id, null);
        }

        var cover = models.Images.Last(i => i.PromptKey == "colouring.cover-art");
        Assert.DoesNotContain("Dishu", cover.Prompt);
        Assert.Contains("Show Hanuman:", cover.Prompt);
        Assert.Contains("for ADULTS", cover.Prompt);
    }
}
