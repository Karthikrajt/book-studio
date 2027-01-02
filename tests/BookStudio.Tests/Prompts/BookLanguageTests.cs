using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Prompts;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Prompts;

/// <summary>Each book has a language (English for now), and the prompts that write the book's words ask for it.
/// For an English book the prompts read exactly as before, apart from the one language sentence.</summary>
public sealed class BookLanguageTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    private static readonly Dictionary<string, string> LanguageLines = new()
    {
        ["colouring.page-list"] = " Write every word for the book (title, subtitle, hero, blurb, helps, page names and facts) in {{Language}}.",
        ["listing.write"] = " Write the listing in {{Language}}.",
    };

    private sealed class RecordingTextModel : ITextModel
    {
        private readonly FakeTextModel fake = new();

        public string Provider => "fake";

        public string Model => "recording";

        public List<TextRequest> Requests { get; } = [];

        public decimal EstimateCostUsd(TextRequest request) => 0m;

        public Task<TextResult> CompleteAsync(TextRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return fake.CompleteAsync(request, cancellationToken);
        }
    }

    [Theory]
    [InlineData(null, "English")]
    [InlineData("", "English")]
    [InlineData("english", "English")]
    [InlineData("tamil", "Tamil")]
    [InlineData("Klingon", null)]
    public void Only_offered_languages_are_accepted(string? asked, string? stored) =>
        Assert.Equal(stored, BookLanguages.Normalise(asked));

    [Fact]
    public async Task A_new_book_stores_its_language_and_a_language_not_offered_yet_is_refused()
    {
        await using var services = new TestServices(database);
        using var scope = services.Scope();
        var workflow = services.Get<BookWorkflow>(scope);

        var book = await workflow.CreateIdeaAsync(new NewIdea(BookType.Colouring, "Kites", "", "kites", "4-8", 10, null, null), "owner");
        Assert.Equal("English", book.Language);

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            workflow.CreateIdeaAsync(new NewIdea(BookType.Colouring, "Kites", "", "kites", "4-8", 10, null, null, "Klingon"), "owner"));
        Assert.Contains("Klingon", refused.Message);
        var tamil = await workflow.CreateIdeaAsync(new NewIdea(BookType.Colouring, "Kites", "", "kites", "4-8", 10, null, null, "Tamil"), "owner");
        Assert.Equal("Tamil", tamil.Language);
        Assert.Equal(2, await services.Db(scope).Books.CountAsync());
    }

    [Fact]
    public void Book_text_prompts_read_as_before_apart_from_the_language_sentence()
    {
        foreach (var (key, line) in LanguageLines)
        {
            var seed = PromptLibrary.LoadDefaults().Single(d => d.Key == key);
            Assert.Contains("{{Language}}", seed.Text);
            // The first wording with the language sentence, and the one just before it (later wordings may add more).
            var wordings = seed.Replaces!.Prepend(seed.Text).ToList();
            var first = wordings.FindLastIndex(t => t.Contains("{{Language}}", StringComparison.Ordinal));
            var withLanguage = wordings[first];
            var previous = wordings[first + 1];
            Assert.Equal(previous, withLanguage.Replace(line, ""));

            var values = (seed.Samples ?? []).ToDictionary(kv => kv.Key, kv => kv.Value?.GetValue<string>() ?? "");
            var before = new PromptTemplate { Key = key, Text = previous }.Render(values);
            var after = new PromptTemplate { Key = key, Text = withLanguage }.Render(values);
            Assert.Equal(before, after.Replace(line.Replace("{{Language}}", "English"), ""));
        }
    }

    [Fact]
    public async Task The_page_list_asks_for_the_books_language()
    {
        var model = new RecordingTextModel();
        await using var services = new TestServices(database, configure: s => s.AddScoped<ITextModel>(_ => model));
        using var scope = services.Scope();
        await services.Get<PromptLibrary>(scope).SeedAsync();
        var book = await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
            new NewIdea(BookType.Colouring, "Kites", "", "kites", "4-8", 10, null, null, "English"), "owner");
        await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(book.Id, null);

        var request = Assert.Single(model.Requests, r => r.PromptKey == "colouring.page-list");
        Assert.Contains("page names, facts and extras) in English.", request.Prompt);
        Assert.DoesNotContain("{{", request.Prompt);
    }

    [Fact]
    public async Task An_unedited_prompt_gets_the_language_sentence_but_one_saved_in_Settings_keeps_its_wording()
    {
        var defaults = PromptLibrary.LoadDefaults();
        var pageList = defaults.Single(d => d.Key == "colouring.page-list");
        var listing = defaults.Single(d => d.Key == "listing.write");
        await using var services = new TestServices(database);
        using (var scope = services.Scope())
        {
            var db = services.Db(scope);
            // Last phase's built-in wordings: the page list as it came, the listing re-saved in Settings with a
            // new temperature but the same words.
            db.PromptTemplates.Add(pageList.ToTemplate(1) is var p ? Old(p, pageList.Replaces![0], null) : null!);
            db.PromptTemplates.Add(listing.ToTemplate(1) is var l ? Old(l, listing.Replaces![0], PromptLibrary.EditedInSettings) : null!);
            await db.SaveChangesAsync();
            await services.Get<PromptLibrary>(scope).SeedAsync();
        }

        using (var scope = services.Scope())
        {
            var library = services.Get<PromptLibrary>(scope);
            var upgraded = await library.GetAsync(pageList.Key);
            Assert.Equal((2, pageList.Text), (upgraded.Version, upgraded.Text));

            var kept = await library.GetAsync(listing.Key);
            Assert.Equal((1, listing.Replaces![0], 0.2m), (kept.Version, kept.Text, kept.Temperature));
        }

        static PromptTemplate Old(PromptTemplate template, string text, string? notes)
        {
            template.Text = text;
            template.Notes = notes;
            template.Temperature = notes is null ? null : 0.2m;
            return template;
        }
    }
}
