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

        // The cover check sees the front as it is printed, not the whole painted picture.
        var (w, h) = ColourPicture.Size(models.Checks.Single(c => c.PromptKey == "colouring.cover-check").Png);
        Assert.Equal(8.5 / 11, w / (double)h, 2);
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

    [Theory]
    [InlineData(BookType.ColourByExample)]
    [InlineData(BookType.Colouring)]
    [InlineData(BookType.HowToDraw)]
    [InlineData(BookType.Activity)]
    public async Task No_request_for_an_adult_book_asks_for_a_childrens_book(BookType type)
    {
        var models = new RecordingModels();
        await using var services = Services(models);
        Guid id;
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SeedAsync();
            id = (await services.Get<BookWorkflow>(scope).CreateIdeaAsync(new NewIdea(type, "Temple gardens", "Gardens", "gardens", "Adults", 10, null, null), "owner")).Id;
            await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(id, null);
        }

        await DrawAsync(services, id);

        // The stand-in AI's own look of the book is a children's one; the app's words are what counts here.
        var asked = models.Texts.Select(t => (t.PromptKey, t.Prompt))
            .Concat(models.Images.Select(i => (i.PromptKey, i.Prompt)))
            .Concat(models.Checks.Select(c => (c.PromptKey, Prompt: c.Question)))
            .Select(r => (r.PromptKey, Prompt: r.Prompt.Replace("Stand-in style: cute rounded cartoon", "", StringComparison.Ordinal)))
            .ToList();
        Assert.Contains(asked, r => r.PromptKey == "book.visual-bible");
        Assert.Contains(asked, r => r.PromptKey == "colouring.cover-art");
        Assert.Contains(asked, r => r.PromptKey == "colouring.cover-check" && r.Prompt.Contains("made for small children"));
        var childish = new System.Text.RegularExpressions.Regex(@"\b(child|children's|kids?|cute|cartoon|cheerful|big eyes|parent|(ages|aged) Adults)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        Assert.All(asked, r => Assert.False(childish.IsMatch(r.Prompt), $"{r.PromptKey}: \"{childish.Match(r.Prompt).Value}\" in {r.Prompt}"));
    }

    [Fact]
    public async Task Every_changed_word_for_adults_is_in_a_prompt()
    {
        await using var services = Services(new RecordingModels());
        using var scope = services.Scope();
        var prompts = services.Get<PromptLibrary>(scope);
        await prompts.SeedAsync();
        var all = string.Join("\n", (await prompts.ListActiveAsync()).Where(p => p.Key != "grownup.words").Select(p => p.Text));

        foreach (var line in (await prompts.GetAsync("grownup.words")).Text.Split('\n'))
        {
            Assert.Contains(line[..line.IndexOf("=>", StringComparison.Ordinal)].TrimEnd(), all);
        }

        // The stored prompts stay as they are: a children's book gets its own words.
        Assert.Contains("a cute cartoon style", (await prompts.GetAsync("colouring.line-art", new Book { AgeRange = "4-8" })).Text);
        Assert.DoesNotContain("cute", (await prompts.GetAsync("colouring.line-art", new Book { AgeRange = "Adults" })).Text);
        Assert.Contains("a cute cartoon style", (await prompts.GetAsync("colouring.line-art")).Text);
        Assert.Contains("a book for adults. Title", (await prompts.GetAsync("listing.write", new Book { AgeRange = "Adults" })).Text);
    }

    [Fact]
    public void Adult_words_on_the_back_cover_and_the_screens()
    {
        var lines = new BookDefaults().BackBulletsFor(30, "temples", "Adults");
        Assert.Contains("Thick, clear lines", lines);
        Assert.Contains("Made for adults", lines);
        Assert.Equal("for adults", new Book { AgeRange = "Adults" }.AgeLabel);
        Assert.Equal("ages 4-8", new Book { AgeRange = "4-8" }.AgeLabel);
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
