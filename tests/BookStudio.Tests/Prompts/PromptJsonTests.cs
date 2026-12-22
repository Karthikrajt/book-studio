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

/// <summary>A bad AI answer never spoils a book: it is checked against the prompt's expected answer, asked for once
/// more, and the step stops with a clear note if the second answer is bad too. Built-in prompts get their structure
/// without touching the owner's own wording.</summary>
public sealed class PromptJsonTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    /// <summary>Gives the scripted answers for the page list first, then behaves like the normal fake.</summary>
    private const string Cut = "(cut off)";
    private const string Fenced = "(fenced)";

    private sealed class ScriptedTextModel(Queue<string> pageListAnswers) : ITextModel
    {
        private readonly FakeTextModel fake = new(0.001m);

        public string Provider => "fake";

        public string Model => "scripted";

        public List<TextRequest> Requests { get; } = [];

        public decimal EstimateCostUsd(TextRequest request) => 0.001m;

        public async Task<TextResult> CompleteAsync(TextRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            if (request.PromptKey != "colouring.page-list" || pageListAnswers.Count == 0)
            {
                return await fake.CompleteAsync(request, cancellationToken);
            }

            var answer = pageListAnswers.Dequeue();
            return answer switch
            {
                // Cut off at the length limit, as a thinking model does when the limit is too small.
                Cut => new TextResult("""{"title": "Kites", "pages": [{"subj""", Model, new AiUsage(10, request.MaxOutputTokens, 0, 0.001m), CutOff: true),
                // A good answer wrapped in a Markdown code fence with a sentence before it.
                Fenced => new TextResult("Here is the plan:\n```json\n" + (await fake.CompleteAsync(request, cancellationToken)).Text + "\n```", Model, new AiUsage(10, 10, 0, 0.001m)),
                _ => new TextResult(answer, Model, new AiUsage(10, 10, 0, 0.001m)),
            };
        }
    }

    private async Task<(Book Book, List<string> Purposes, ScriptedTextModel Model)> PrepareAsync(params string[] answers)
    {
        var model = new ScriptedTextModel(new Queue<string>(answers));
        await using var services = new TestServices(database, configure: s => s.AddScoped<ITextModel>(_ => model));
        Guid bookId;
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SeedAsync();
            bookId = (await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
                new NewIdea(BookType.Colouring, "Kites", "", "kites", "4-8", 10, null, null), "owner")).Id;
            await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(bookId, null);
        }

        using (var scope = services.Scope())
        {
            var db = services.Db(scope);
            var book = await db.Books.Include(b => b.Versions).ThenInclude(v => v.Pages).AsSplitQuery().FirstAsync(b => b.Id == bookId);
            var purposes = await db.Costs.Where(c => c.BookId == bookId).OrderBy(c => c.At).ThenBy(c => c.Id).Select(c => c.Purpose).ToListAsync();
            return (book, purposes, model);
        }
    }

    [Fact]
    public async Task A_good_answer_is_used_with_one_call_as_before()
    {
        var (book, purposes, model) = await PrepareAsync();
        Assert.Equal(10, book.CurrentVersion!.Pages.Count);
        // The page list is one call, as before; the visual bible (Phase 3) is its own call.
        Assert.Equal(["page list", "visual bible"], purposes);
        Assert.Single(model.Requests, r => r.PromptKey == "colouring.page-list");
    }

    [Fact]
    public async Task A_bad_answer_is_asked_for_once_more_and_the_book_carries_on()
    {
        var (book, purposes, _) = await PrepareAsync("""{"title":"Kites","pages":"oops"}""");
        Assert.Equal(BookStatus.Idea, book.Status);
        Assert.Equal(10, book.CurrentVersion!.Pages.Count);
        Assert.Equal(["page list", "page list (retry)", "visual bible"], purposes);
    }

    [Fact]
    public async Task Two_bad_answers_stop_the_step_with_a_clear_note_and_save_nothing()
    {
        var (book, purposes, _) = await PrepareAsync("""{"title":"Kites"}""", "not json at all");
        Assert.Equal(BookStatus.Idea, book.Status);
        Assert.Empty(book.Versions);
        Assert.Equal(2, purposes.Count);
        Assert.Contains("didn't match the expected format", book.StatusNote);
        Assert.Contains("the answer is not JSON", book.StatusNote);
        Assert.Contains("Both answers were charged", book.StatusNote);
    }

    [Fact]
    public async Task A_json_answer_in_a_code_fence_is_used_with_one_call()
    {
        var (book, purposes, _) = await PrepareAsync(Fenced);
        Assert.Equal(10, book.CurrentVersion!.Pages.Count);
        Assert.Equal(["page list", "visual bible"], purposes);
    }

    [Fact]
    public async Task A_cut_off_answer_is_asked_for_again_with_twice_the_room()
    {
        var (book, purposes, model) = await PrepareAsync(Cut);
        Assert.Equal(10, book.CurrentVersion!.Pages.Count);
        Assert.Equal(["page list", "page list (retry)", "visual bible"], purposes);
        var sizes = model.Requests.Where(r => r.PromptKey == "colouring.page-list").Select(r => r.MaxOutputTokens).ToList();
        Assert.Equal([Infrastructure.Ai.AiGateway.DefaultJsonTokens, Infrastructure.Ai.AiGateway.DefaultJsonTokens * 2], sizes);
    }

    [Fact]
    public async Task Two_cut_off_answers_say_so_in_plain_words()
    {
        var (book, _, _) = await PrepareAsync(Cut, Cut);
        Assert.Empty(book.Versions);
        Assert.Contains("cut off before it finished", book.StatusNote);
    }

    [Fact]
    public async Task The_system_part_and_settings_of_a_prompt_are_sent_with_it()
    {
        var model = new ScriptedTextModel(new Queue<string>());
        await using var services = new TestServices(database, configure: s => s.AddScoped<ITextModel>(_ => model));
        using (var scope = services.Scope())
        {
            var library = services.Get<PromptLibrary>(scope);
            await library.SeedAsync();
            var current = await library.GetAsync("colouring.page-list");
            await library.SaveNewVersionAsync(current.Key, current.Text, "test", settings: new PromptSettings("You plan books for ages {ageRange}.", 0.3m, 3000, current.JsonSchema));
            var bookId = (await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
                new NewIdea(BookType.Colouring, "Kites", "", "kites", "4-8", 10, null, null), "owner")).Id;
            await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(bookId, null);
        }

        var request = Assert.Single(model.Requests, r => r.PromptKey == "colouring.page-list");
        Assert.Equal("You plan books for ages 4-8.", request.System);
        Assert.Equal(0.3m, request.Temperature);
        Assert.Equal(3000, request.MaxOutputTokens);
    }

    [Fact]
    public async Task Every_built_in_expected_answer_accepts_the_stand_in_answers()
    {
        var fake = new FakeTextModel();
        foreach (var seed in PromptLibrary.LoadDefaults().Where(d => d.Schema is not null))
        {
            var template = seed.ToTemplate(1);
            var values = (seed.Samples ?? []).ToDictionary(kv => kv.Key, kv => kv.Value?.GetValue<string>() ?? "");
            var answer = await fake.CompleteAsync(new TextRequest(seed.Key, template.Render(values), values));
            Assert.True(PromptLibrary.Validate(template, answer.Text) is { Count: 0 }, $"{seed.Key}: {string.Join("; ", PromptLibrary.Validate(template, answer.Text))}");
        }
    }

    [Fact]
    public void Every_built_in_prompt_has_a_category_format_and_sample_for_each_fill_in()
    {
        foreach (var seed in PromptLibrary.LoadDefaults())
        {
            Assert.False(string.IsNullOrWhiteSpace(seed.Category), seed.Key);
            Assert.Contains(seed.OutputFormat, PromptOutputFormats.All);
            Assert.Equal(seed.OutputFormat == PromptOutputFormats.Json, seed.Schema is not null);
            foreach (var fill in PromptTemplate.Placeholders(seed.Text))
            {
                Assert.True(seed.Samples?.ContainsKey(fill) == true, $"{seed.Key} has no sample for {{{fill}}}");
            }
        }
    }

    [Fact]
    public async Task Structure_reaches_unedited_prompts_only_and_carries_over_when_the_wording_is_edited()
    {
        var defaults = PromptLibrary.LoadDefaults();
        var listing = defaults.Single(d => d.Key == "listing.write");
        await using var services = new TestServices(database);
        using (var scope = services.Scope())
        {
            var db = services.Db(scope);
            // An install from before this phase: today's listing wording without structure, and an edited page list.
            db.PromptTemplates.Add(new PromptTemplate { Key = listing.Key, Version = 1, Text = listing.Text, Active = true });
            db.PromptTemplates.Add(new PromptTemplate { Key = "colouring.page-list", Version = 1, Text = "My own page list for {theme}", Active = true });
            await db.SaveChangesAsync();
            await services.Get<PromptLibrary>(scope).SeedAsync();
            await services.Get<PromptLibrary>(scope).SeedAsync();
        }

        using (var scope = services.Scope())
        {
            var library = services.Get<PromptLibrary>(scope);
            var upgraded = await library.GetAsync(listing.Key);
            Assert.Equal(2, upgraded.Version);
            Assert.Equal("Listings", upgraded.Category);
            Assert.NotNull(upgraded.JsonSchema);
            Assert.Equal(1, (await library.HistoryAsync(listing.Key)).Count(v => v.Active));

            var edited = await library.GetAsync("colouring.page-list");
            Assert.Equal((1, "My own page list for {theme}"), (edited.Version, edited.Text));
            Assert.Null(edited.JsonSchema);

            // Editing the wording in Settings keeps the prompt's structure.
            var next = await library.SaveNewVersionAsync(listing.Key, upgraded.Text + " Keep it short.", "Edited in Settings");
            Assert.Equal((3, upgraded.JsonSchema, upgraded.Category), (next.Version, next.JsonSchema, next.Category));
            await Assert.ThrowsAsync<InvalidOperationException>(() => library.SaveNewVersionAsync(listing.Key, "x", null, settings: new PromptSettings(null, null, null, "{not json")));
        }
    }
}
