using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Settings;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Books;

/// <summary>Every new book gets a written look (its visual bible) with its page list: one checked text call, the
/// brand's heroes word for word, and a series book starts from the series' approved look without a call.</summary>
public sealed class VisualBibleTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    private const string Sample = """
        {"style":"Cute rounded cartoon","lineRules":"Thick outlines, little detail","backgrounds":"Simple hills",
         "palette":[{"name":"Sunshine","hex":"#ffc845"},{"name":"Sky","hex":"blue"},{"name":"Grass"}],
         "lighting":"Morning light","characters":[{"name":"Kiki","look":"a small kite with a smiling face"}],
         "rules":["Faces always smiling"],"avoid":["Text or letters"]}
        """;

    /// <summary>Answers the visual bible prompt from a script, everything else like the normal fake.</summary>
    private sealed class ScriptedTextModel(Queue<string> bibleAnswers) : ITextModel
    {
        private readonly FakeTextModel fake = new();

        public string Provider => "fake";

        public string Model => "scripted";

        public List<TextRequest> Requests { get; } = [];

        public decimal EstimateCostUsd(TextRequest request) => 0m;

        public Task<TextResult> CompleteAsync(TextRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return request.PromptKey == "book.visual-bible" && bibleAnswers.Count > 0
                ? Task.FromResult(new TextResult(bibleAnswers.Dequeue(), Model, new AiUsage(10, 10, 0, 0m)))
                : fake.CompleteAsync(request, cancellationToken);
        }
    }

    [Fact]
    public void A_bible_is_read_tidied_and_written_back()
    {
        var bible = VisualBible.Parse(Sample)!;

        Assert.Equal("Cute rounded cartoon", bible.Style);
        Assert.Equal(["Sunshine", "Sky", "Grass"], bible.Palette.Select(c => c.Name));
        Assert.Equal("#FFC845", bible.Palette[0].Hex);
        Assert.Equal("", bible.Palette[1].Hex);
        Assert.Equal(["Faces always smiling"], bible.Rules);
        Assert.Equal(bible.ToJson(), VisualBible.Parse(bible.ToJson())!.ToJson());
        Assert.Null(VisualBible.Parse("not json"));
        Assert.Null(VisualBible.Parse(null));
    }

    [Fact]
    public void Pages_get_no_colours_and_the_cover_gets_colours_and_light()
    {
        var bible = VisualBible.Parse(Sample)!;

        var page = bible.PromptText(forCover: false);
        Assert.Contains("Style: Cute rounded cartoon.", page);
        Assert.Contains("Lines: Thick outlines, little detail.", page);
        Assert.Contains("Kiki: a small kite with a smiling face.", page);
        Assert.Contains("Never show: Text or letters.", page);
        Assert.DoesNotContain("Sunshine", page);
        Assert.DoesNotContain("Morning light", page);

        var cover = bible.PromptText(forCover: true);
        Assert.Contains("Colours: Sunshine (#FFC845), Sky, Grass.", cover);
        Assert.Contains("Light: Morning light.", cover);
        Assert.DoesNotContain("Thick outlines", cover);
    }

    [Fact]
    public void Colour_pages_get_the_colours_the_light_and_the_framing()
    {
        var bible = VisualBible.Parse(Sample)! with { PageColours = true, Shapes = "Round heads", World = "The red kite", Composition = "Child's eye level", ColourUse = "Blue leads" };

        var page = bible.PromptText(forCover: false);
        foreach (var part in new[] { "Shapes: Round heads.", "World: The red kite.", "Composition: Child's eye level.", "Colours: Sunshine (#FFC845), Sky, Grass.", "Use of colour: Blue leads.", "Light: Morning light." })
        {
            Assert.Contains(part, page);
        }

        Assert.DoesNotContain("Composition", bible.PromptText(forCover: true));
        var lineArt = (bible with { PageColours = false }).PromptText(forCover: false);
        Assert.Contains("Round heads", lineArt);
        Assert.DoesNotContain("The red kite", lineArt);
        Assert.DoesNotContain("Blue leads", lineArt);
        Assert.Contains("Blue leads", bible.AllText());
        Assert.True(VisualBible.Parse(bible.ToJson())!.PageColours);
        Assert.False(VisualBible.Parse(Sample)!.PageColours);
    }

    [Theory]
    [InlineData(BookType.PictureStory, true, "full-colour illustrations")]
    [InlineData(BookType.Comic, true, "full-colour comic page")]
    [InlineData(BookType.Colouring, false, "black outlines on white")]
    public async Task Only_colour_books_send_their_colours_to_the_pages(BookType type, bool colours, string pictures)
    {
        var (services, model) = await StartAsync("", Sample);
        await using var _ = services;
        using var scope = services.Scope();
        var id = (await services.Get<BookWorkflow>(scope).CreateIdeaAsync(new NewIdea(type, "Kites", "", "kites", "4-8", 12, null, null), "owner")).Id;
        await (type == BookType.Colouring ? services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(id, null) : services.Get<BookStudio.Infrastructure.Stories.StoryGenerator>(scope).PrepareIdeaAsync(id, null));

        var book = await TestBooks.LoadAsync(services, scope, id);
        Assert.Equal(colours, book.CurrentVersion!.VisualBible!.PageColours);
        Assert.Contains(pictures, model.Requests.Single(r => r.PromptKey == "book.visual-bible").Prompt);
    }

    [Fact]
    public void A_new_version_keeps_the_bible()
    {
        var version = new BookVersion { Number = 1, VisualBibleJson = Sample };
        Assert.Equal(Sample, version.CopyAsNext("redo").VisualBibleJson);
    }

    private async Task<(TestServices Services, ScriptedTextModel Model)> StartAsync(string heroes, params string[] answers)
    {
        var model = new ScriptedTextModel(new Queue<string>(answers));
        var services = new TestServices(database, configure: s => s.AddScoped<ITextModel>(_ => model));
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();
        var store = services.Get<BookDefaultsStore>(scope);
        await store.SaveAsync(await store.GetAsync() with { Heroes = heroes });
        return (services, model);
    }

    private static async Task<Book> PrepareAsync(TestServices services, string? series = null)
    {
        Guid id;
        using (var scope = services.Scope())
        {
            id = (await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
                new NewIdea(BookType.Colouring, "Kites", "", "kites", "4-8", 10, series, null), "owner")).Id;
            await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(id, null);
        }

        using (var scope = services.Scope())
        {
            return await services.Db(scope).Books.Include(b => b.Versions).ThenInclude(v => v.Pages).AsSplitQuery().FirstAsync(b => b.Id == id);
        }
    }

    private static async Task<List<string>> PurposesAsync(TestServices services, Guid bookId)
    {
        using var scope = services.Scope();
        return await services.Db(scope).Costs.Where(c => c.BookId == bookId).OrderBy(c => c.At).ThenBy(c => c.Id).Select(c => c.Purpose).ToListAsync();
    }

    [Fact]
    public async Task A_new_idea_gets_its_bible_with_one_more_text_call()
    {
        var (services, model) = await StartAsync("", Sample);
        await using var _ = services;

        var book = await PrepareAsync(services);

        var bible = book.CurrentVersion!.VisualBible;
        Assert.NotNull(bible);
        Assert.Equal("Cute rounded cartoon", bible.Style);
        Assert.Equal("Kiki", Assert.Single(bible.Characters).Name);
        Assert.Equal(["page list", "visual bible"], await PurposesAsync(services, book.Id));
        var request = Assert.Single(model.Requests, r => r.PromptKey == "book.visual-bible");
        Assert.Contains("Theme: kites.", request.Prompt);
        Assert.DoesNotContain("{", request.Prompt.Split("Return JSON")[0]);
    }

    [Fact]
    public async Task The_brand_heroes_replace_the_characters_word_for_word()
    {
        const string heroes = "Dishu, a curious boy of 6 in a yellow shirt, and Ruva, his little sister in a red frock.";
        var (services, _) = await StartAsync(heroes, Sample);
        await using var _s = services;

        var book = await PrepareAsync(services);

        var character = Assert.Single(book.CurrentVersion!.VisualBible!.Characters);
        Assert.Equal(heroes, character.Look);
    }

    [Fact]
    public async Task Two_bad_bibles_stop_the_book_and_save_nothing()
    {
        var (services, _) = await StartAsync("", """{"style":"x"}""", "not json");
        await using var _s = services;

        var book = await PrepareAsync(services);

        Assert.Equal(BookStatus.Idea, book.Status);
        Assert.Empty(book.Versions);
        Assert.Contains("didn't match the expected format", book.StatusNote);
        Assert.Equal(["page list", "visual bible", "visual bible (retry)"], await PurposesAsync(services, book.Id));
    }

    [Fact]
    public async Task The_next_book_in_a_series_starts_from_the_approved_bible_without_a_call()
    {
        var (services, model) = await StartAsync("", Sample);
        await using var _s = services;

        var first = await PrepareAsync(services, series: "Sky Friends");
        using (var scope = services.Scope())
        {
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(first.Id, "owner", null);
        }

        var second = await PrepareAsync(services, series: "Sky Friends");

        Assert.Equal(first.CurrentVersion!.VisualBibleJson, second.CurrentVersion!.VisualBibleJson);
        Assert.Equal(["page list"], await PurposesAsync(services, second.Id));
        Assert.Single(model.Requests, r => r.PromptKey == "book.visual-bible");
    }

    [Fact]
    public async Task A_series_book_gets_its_own_bible_while_no_earlier_book_is_approved()
    {
        var (services, model) = await StartAsync("", Sample, Sample);
        await using var _s = services;

        await PrepareAsync(services, series: "Sky Friends");
        var second = await PrepareAsync(services, series: "Sky Friends");

        Assert.Equal(["page list", "visual bible"], await PurposesAsync(services, second.Id));
        Assert.Equal(2, model.Requests.Count(r => r.PromptKey == "book.visual-bible"));
    }
}
