using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Stories;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Characters;
using BookStudio.Infrastructure.Layout;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Settings;
using BookStudio.Infrastructure.Stories;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Stories;

/// <summary>History books with the fake AI: names and facts are ticked at Gate 1, stories are written only from them, and
/// real people never reach the cover.</summary>
public sealed class HistoryBookTests : IAsyncLifetime
{
    private const string Ships = "How V. O. Chidambaram Pillai started a ship company";
    private const string School = "Savitribai Phule opens a school for girls";
    private const string Page = "https://example.org/stand-in-history";

    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    private TestServices Services(Models models) =>
        new(database, new() { ["Spending:StoryBookLimitInr"] = "1000" }, s =>
        {
            s.AddScoped<IImageModel>(_ => models);
            s.AddScoped<IVisionModel>(_ => models);
            s.AddScoped<ITextModel>(_ => models);
        });

    private static async Task Step(TestServices services, Func<IServiceProvider, Task> action)
    {
        using var scope = services.Scope();
        await action(scope.ServiceProvider);
    }

    private static Task Generate(TestServices services, Guid id) => Step(services, sp => sp.GetRequiredService<CollectionGenerator>().GenerateAsync(id));

    private static async Task<Book> BookAsync(TestServices services, Guid id)
    {
        using var scope = services.Scope();
        return await TestBooks.LoadAsync(services, scope, id);
    }

    private static List<StoryPart> Parts(Book book) => [.. book.CurrentVersion!.StoryParts.OrderBy(p => p.Number)];

    private static async Task<Guid> IdeaAsync(TestServices services, string kind = "History", string? concepts = null)
    {
        Guid id = default;
        await Step(services, async sp =>
        {
            await sp.GetRequiredService<PromptLibrary>().SeedAsync();
            id = (await sp.GetRequiredService<BookWorkflow>().CreateIdeaAsync(
                new NewIdea(BookType.StoryCollection, "Grandpa's Stories of Brave Indians", "", "courage", "7-9", 3, null, null, StoryKind: kind,
                    StoryConcepts: concepts ?? $"{Ships}\n{School}\nJagadish Chandra Bose listens to plants", Superheroes: true), "owner")).Id;
            await sp.GetRequiredService<CollectionGenerator>().PrepareIdeaAsync(id, null);
        });
        return id;
    }

    private static Task TickAllAsync(TestServices services, Guid id) => Step(services, async sp =>
    {
        foreach (var number in new[] { 1, 2, 3 })
        {
            await sp.GetRequiredService<HistoryWorkflow>().ApproveAllAsync(id, number, "owner");
        }
    });

    /// <summary>Gate 1 and the chart approved: story 1's words wait for the owner.</summary>
    private static async Task ToFirstStoryAsync(TestServices services, Guid id)
    {
        await Step(services, sp => sp.GetRequiredService<BookWorkflow>().ApproveIdeaAsync(id, "owner", null));
        await Generate(services, id);
        await Step(services, sp => sp.GetRequiredService<BookWorkflow>().ApproveStoryChartAsync(id, "owner"));
        await Generate(services, id);
    }

    [Fact]
    public async Task Gate_1_waits_until_every_name_and_enough_facts_are_ticked()
    {
        var models = new Models();
        await using var services = Services(models);
        var id = await IdeaAsync(services);

        var book = await BookAsync(services, id);
        Assert.Null(book.StatusNote);
        Assert.False(book.Superheroes);
        using (var series = services.Scope())
        {
            Assert.Equal(HistoryRules.SeriesName, (await services.Db(series).Series.SingleAsync(x => x.Id == book.SeriesId)).Name);
        }

        Assert.Equal(3, models.Texts.Count(t => t.WebSearch));
        Assert.All(Parts(book), p => Assert.Equal(8, p.History!.Facts.Count));
        Assert.All(Parts(book), p => Assert.Empty(p.History!.Ticked));

        Task Approve() => Step(services, sp => sp.GetRequiredService<BookWorkflow>().ApproveIdeaAsync(id, "owner", null));
        Assert.Contains("approve the name", (await Assert.ThrowsAsync<InvalidOperationException>(Approve)).Message);

        // A name without facts is not enough, and each tap is recorded.
        await Step(services, sp => sp.GetRequiredService<HistoryWorkflow>().SetPersonAsync(id, 1, "Stand-in Person", true, "owner"));
        Assert.Contains("tick at least 5 facts", (await Assert.ThrowsAsync<InvalidOperationException>(Approve)).Message);
        await Step(services, sp => sp.GetRequiredService<HistoryWorkflow>().SetFactAsync(id, 1, Parts(book)[0].History!.Facts[0].Text, true, "owner"));
        Assert.Single(Parts(await BookAsync(services, id))[0].History!.Ticked);

        await TickAllAsync(services, id);
        await Approve();
        Assert.Equal(BookStatus.IdeaApproved, (await BookAsync(services, id)).Status);
        using var scope = services.Scope();
        Assert.Equal(5, await services.Db(scope).HumanEdits.CountAsync(e => e.BookId == id && e.By == "owner"));

        // After Gate 1 the ticks are fixed.
        await Assert.ThrowsAsync<InvalidOperationException>(() => Step(services, sp => sp.GetRequiredService<HistoryWorkflow>().SetPersonAsync(id, 1, "Stand-in Person", false, "owner")));
    }

    [Fact]
    public async Task Facts_without_a_page_the_ai_saw_are_refused_and_too_few_leave_the_reason()
    {
        var models = new Models { Facts = _ => Answer("https://example.org/made-up", 8) };
        await using var services = Services(models);
        var id = await IdeaAsync(services);

        var sheet = Parts(await BookAsync(services, id))[0].History!;
        Assert.Empty(sheet.Facts);
        Assert.Contains("not enough facts", sheet.Problem);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Step(services, sp => sp.GetRequiredService<BookWorkflow>().ApproveIdeaAsync(id, "owner", null)));

        // Looking again, with a note for the AI, replaces the reason.
        models.Facts = null;
        await Step(services, sp => sp.GetRequiredService<HistoryWorkflow>().LookUpAsync(id, 1, "more about his ships"));
        Assert.Contains("LookUpHistory", services.Jobs.Names);
        await Assert.ThrowsAsync<InvalidOperationException>(() => TickAllAsync(services, id));
        await Step(services, sp => sp.GetRequiredService<CollectionGenerator>().LookUpHistoryAsync(id, 1, "more about his ships"));
        Assert.Contains("more about his ships", models.Texts.Last(t => t.WebSearch).Prompt);
        var book = await BookAsync(services, id);
        Assert.Null(book.StatusNote);
        Assert.Null(Parts(book)[0].History!.Problem);
        Assert.Equal(8, Parts(book)[0].History!.Facts.Count);
    }

    [Fact]
    public async Task A_name_the_law_protects_is_never_looked_up_and_a_new_idea_replaces_it()
    {
        var models = new Models();
        await using var services = Services(models);
        var id = await IdeaAsync(services, concepts: $"Gandhi walks to the sea\n{School}\n{Ships}");
        Assert.Equal(2, models.Texts.Count(t => t.WebSearch));
        Assert.Contains("the law keeps out", Parts(await BookAsync(services, id))[0].History!.Problem);

        await TickAllAsync(services, id);
        var before = (await BookAsync(services, id)).CurrentVersion!.Number;
        await Step(services, sp => sp.GetRequiredService<HistoryWorkflow>().ChangeIdeaAsync(id, 1, "Velu Nachiyar wins back her fort", "owner"));
        await Step(services, sp => sp.GetRequiredService<CollectionGenerator>().LookUpHistoryAsync(id, 1, null));

        // A new version, only the changed story's facts paid for, and the other ticks kept.
        var book = await BookAsync(services, id);
        Assert.Equal(before + 1, book.CurrentVersion!.Number);
        Assert.Equal(3, models.Texts.Count(t => t.WebSearch));
        Assert.StartsWith("Velu Nachiyar", book.StoryConcepts);
        Assert.Equal([0, 8, 8], Parts(book).Select(p => p.History!.Ticked.Count));
    }

    [Fact]
    public async Task A_new_plan_keeps_the_facts_of_the_stories_that_stay()
    {
        var models = new Models();
        await using var services = Services(models);
        var id = await IdeaAsync(services);
        await TickAllAsync(services, id);
        await Step(services, sp => sp.GetRequiredService<CollectionGenerator>().PrepareIdeaAsync(id, "a warmer title"));
        Assert.Equal(3, models.Texts.Count(t => t.WebSearch));
        Assert.All(Parts(await BookAsync(services, id)), p => Assert.Equal(8, p.History!.Ticked.Count));
    }

    [Fact]
    public async Task A_story_is_written_from_the_ticked_facts_only_and_is_held_until_it_is_true()
    {
        var models = new Models { FactCheck = """{"passed":false,"problems":[{"page":1,"problem":"He never had ten ships"}]}""" };
        await using var services = Services(models);
        var id = await IdeaAsync(services);
        await TickAllAsync(services, id);
        var last = Parts(await BookAsync(services, id))[0].History!.Facts[7].Text;
        await Step(services, sp => sp.GetRequiredService<HistoryWorkflow>().SetFactAsync(id, 1, last, false, "owner"));
        await ToFirstStoryAsync(services, id);

        var write = models.Texts.First(t => t.PromptKey == "collection.write-story").Prompt;
        Assert.Contains("Stand-in fact 1 about", write);
        Assert.DoesNotContain("Stand-in fact 8 about", write);
        Assert.Contains("Stand-in Person", write);
        Assert.All(models.Texts, t => Assert.DoesNotContain("{{", t.Prompt));

        var book = await BookAsync(services, id);
        Assert.True(book.CurrentVersion!.StoryFactsHeld(1));
        Assert.Contains(book.CurrentVersion.StoryReviews.For(1)!.FactProblems, p => p.Text == "He never had ten ships");
        Task Approve() => Step(services, sp => sp.GetRequiredService<StoryCollectionWorkflow>().ApproveWordsAsync(id, 1, "owner"));
        Assert.Contains("fact check", (await Assert.ThrowsAsync<InvalidOperationException>(Approve)).Message);
        Assert.DoesNotContain(models.Images, i => i.PromptKey == "story.picture");

        // The owner stands by these words; other words need it again.
        await Step(services, sp => sp.GetRequiredService<StoryCollectionWorkflow>().ConfirmFactsAsync(id, 1, "owner"));
        Assert.False((await BookAsync(services, id)).CurrentVersion!.StoryFactsHeld(1));
        await Step(services, sp => sp.GetRequiredService<StoryCollectionWorkflow>().EditWordsAsync(id, 1, "Grandpa tells Dishu and Ruva about ships.\n\nThey draw one together.", "owner", 5));
        Assert.True((await BookAsync(services, id)).CurrentVersion!.StoryFactsHeld(1));
        await Step(services, sp => sp.GetRequiredService<StoryCollectionWorkflow>().ConfirmFactsAsync(id, 1, "owner"));
        await Approve();
    }

    [Fact]
    public async Task The_whole_book_reaches_gate_2_and_no_real_person_is_on_the_cover_or_the_chart()
    {
        var models = new Models();
        await using var services = Services(models);
        var id = await IdeaAsync(services);
        await TickAllAsync(services, id);
        await ToFirstStoryAsync(services, id);

        // A changed idea after Gate 1: its facts are looked up in its turn and wait for the owner.
        await Step(services, sp => sp.GetRequiredService<StoryCollectionWorkflow>().ChangeConceptAsync(id, 2, "Srinivasa Ramanujan fills his notebooks", "owner"));
        await FinishStoryAsync(services, id, 1);
        var book = await BookAsync(services, id);
        Assert.Equal(HistoryRules.FactsWaitingNote(2), book.StatusNote);
        Assert.Equal(StoryPartState.Waiting, Parts(book)[1].State);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Step(services, sp => sp.GetRequiredService<HistoryWorkflow>().StartStoryAsync(id, 2)));
        await Step(services, sp => sp.GetRequiredService<HistoryWorkflow>().ApproveAllAsync(id, 2, "owner"));
        await Step(services, sp => sp.GetRequiredService<HistoryWorkflow>().StartStoryAsync(id, 2));
        await Generate(services, id);
        await FinishStoryAsync(services, id, 2);
        await FinishStoryAsync(services, id, 3);
        Assert.Equal(BookStatus.DraftReady, (await BookAsync(services, id)).Status);

        var covers = models.Images.Where(i => i.PromptKey is "story.chart" || i.PromptKey.Contains("cover", StringComparison.Ordinal)).ToList();
        Assert.True(covers.Count >= 2);
        Assert.All(covers, i =>
        {
            Assert.Contains("Grandpa", i.Prompt);
            Assert.DoesNotContain("Stand-in Person", i.Prompt);
            Assert.DoesNotContain("Chidambaram", i.Prompt);
            Assert.DoesNotContain("Ramanujan", i.Prompt);
        });

        // The Tamil edition prints its facts too, translated, with the same pages behind them.
        Guid edition = default;
        await Step(services, sp => sp.GetRequiredService<BookWorkflow>().ApproveDraftAsync(id, "owner", null));
        await Step(services, async sp => edition = (await sp.GetRequiredService<BookWorkflow>().MakeEditionAsync(id, "Tamil", "owner")).Id);
        await Step(services, sp => sp.GetRequiredService<EditionMaker>().MakeAsync(edition));
        var tamil = Parts(await BookAsync(services, edition))[0].History!;
        Assert.Equal(8, tamil.Ticked.Count);
        Assert.All(tamil.Facts, f => { Assert.StartsWith("[Tamil]", f.Text); Assert.Equal(Page, f.Source); });
    }

    private static async Task FinishStoryAsync(TestServices services, Guid id, int number)
    {
        await Step(services, sp => sp.GetRequiredService<StoryCollectionWorkflow>().ApproveWordsAsync(id, number, "owner"));
        await Generate(services, id);
        await Step(services, sp => sp.GetRequiredService<StoryCollectionWorkflow>().ApprovePicturesAsync(id, number, "owner"));
        await Generate(services, id);
    }

    [Fact]
    public async Task The_facts_are_printed_after_their_story_and_can_need_a_page_of_their_own()
    {
        var picture = (await new FakeImageModel().GenerateAsync(new ImageRequest("k", "p", 256, 256)))
            .Png;
        var book = new StoryLayoutBook("Brave Indians", null, "Pen", "7-9", 2026, new Core.Publishing.AiDisclosure(), []);
        CollectionLayoutStory Story(int facts) => new("Ships", [new CollectionLayoutPart(picture, [.. Enumerable.Repeat("Grandpa tells Dishu and Ruva about the ships in the harbour.", 14)])], "Goodnight")
        {
            Facts = [.. Enumerable.Range(1, facts).Select(i => $"Fact {i}: he bought a ship and sailed it from Thoothukudi to Colombo with many people on board.")],
        };
        int Pages(int facts) => PdfInspector.Read(StoryBookLayout.CollectionInterior(book, [Story(facts)])).PageCount;
        Assert.True(Pages(12) > Pages(0));
    }

    [Fact]
    public async Task Other_collections_get_no_facts_and_no_history_words()
    {
        var models = new Models();
        await using var services = Services(models);
        var id = await IdeaAsync(services, kind: "Values");
        await ToFirstStoryAsync(services, id);
        Assert.DoesNotContain(models.Texts, t => t.PromptKey.StartsWith("history.", StringComparison.Ordinal) || t.Prompt.Contains("Grandpa is a slim", StringComparison.Ordinal));
        var book = await BookAsync(services, id);
        Assert.All(Parts(book), p => Assert.Null(p.HistoryJson));
        Assert.False(book.CurrentVersion!.StoryFactsHeld(1));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Step(services, sp => sp.GetRequiredService<HistoryWorkflow>().LookUpAsync(id, null, null)));
    }

    [Fact]
    public async Task Grandpa_and_grandma_are_added_once_as_drafts_and_used_when_locked()
    {
        await using var services = Services(new Models());
        var id = await IdeaAsync(services);
        using var scope = services.Scope();
        var studio = services.Get<CharacterStudio>(scope);
        var references = services.Get<CharacterReferences>(scope);
        await studio.AddAsync("Grandma", HistoryRules.Starters[1].Description, isBrand: false, HistoryRules.SeriesName); // a draft from before, without pictures
        await studio.SeedGrandparentsAsync();
        await studio.AddGrandparentsAsync();
        var added = (await studio.ListAsync()).Where(c => HistoryRules.Grandparents.Contains(c.Name)).ToList();
        Assert.Equal(["Grandma", "Grandpa"], added.Select(c => c.Name).Order());
        Assert.All(added, c => Assert.NotEqual(CharacterState.Locked, c.State));

        var book = await BookAsync(services, id);
        Assert.True(await references.GrandparentsMissingAsync(book));
        foreach (var character in added)
        {
            // The owner's own pictures: free, whole person and face, ready to lock.
            Assert.Equal(["front", "full-body"], (await studio.PicturesAsync(character.Id)).Keys.Order());
            Assert.Equal(2, await services.Db(scope).Assets.CountAsync(a => a.CharacterId == character.Id));
            Assert.Equal(0, await studio.EstimateInrAsync(character.Id));
            await studio.ApproveAsync(character.Id, "owner");
        }

        Assert.False(await references.GrandparentsMissingAsync(book));

        // Archived ones don't come back when the app starts again.
        await studio.ArchiveAsync(added[0].Id);
        await studio.SeedGrandparentsAsync();
        Assert.Single(await studio.ListAsync(), c => HistoryRules.Grandparents.Contains(c.Name));
    }

    [Fact]
    public async Task The_estimate_counts_the_look_ups_and_the_fact_checks()
    {
        await using var services = new TestServices(database, new() { ["Ai:Provider"] = "OpenAi", ["Ai:OpenAi:ApiKey"] = "test-key" });
        using var scope = services.Scope();
        var estimator = services.Get<CostEstimator>(scope);
        Book Of(string kind) => new() { Type = BookType.StoryCollection, StoryKind = kind, PageCount = 6 };
        var history = estimator.EstimateCollectionInr(Of("History"), 2);
        var values = estimator.EstimateCollectionInr(Of("Values"), 2);
        Assert.True(history > values);
        Assert.True(estimator.EstimateFactsInr() > 0);
        Assert.True(history < 300m, $"History {history:0}, values {values:0}, facts {estimator.EstimateFactsInr():0.0} a story");
    }

    private static TextResult Answer(string source, int facts) => new(
        System.Text.Json.JsonSerializer.Serialize(new
        {
            people = new[] { new { name = "Stand-in Person", died = 1900, source } },
            facts = Enumerable.Range(1, facts).Select(i => new { text = $"Fact {i}", source }),
        }), "test", new AiUsage(0, 0, 0, 0m)) { Sources = [Page] };

    private sealed class Models : IImageModel, IVisionModel, ITextModel
    {
        private readonly FakeImageModel images = new();
        private readonly FakeVisionModel vision = new();
        private readonly FakeTextModel text = new();

        public string Provider => "fake";

        public string Model => "recording";

        public List<ImageRequest> Images { get; } = [];

        public List<TextRequest> Texts { get; } = [];

        public Func<TextRequest, TextResult>? Facts { get; set; }

        public string? FactCheck { get; set; }

        public decimal EstimateCostUsd(ImageRequest request) => 0m;

        public decimal EstimateCostUsd(VisionRequest request) => 0m;

        public decimal EstimateCostUsd(TextRequest request) => 0m;

        public Task<ImageResult> GenerateAsync(ImageRequest request, CancellationToken cancellationToken = default)
        {
            lock (Images)
            {
                Images.Add(request);
            }

            return images.GenerateAsync(request, cancellationToken);
        }

        public Task<VisionResult> ReviewAsync(VisionRequest request, CancellationToken cancellationToken = default) => vision.ReviewAsync(request, cancellationToken);

        public async Task<TextResult> CompleteAsync(TextRequest request, CancellationToken cancellationToken = default)
        {
            lock (Texts)
            {
                Texts.Add(request);
            }

            var answer = await text.CompleteAsync(request, cancellationToken);
            return request.PromptKey == "history.facts" && Facts is { } facts ? facts(request)
                : request.PromptKey == "history.fact-check" && FactCheck is { } check ? answer with { Text = check }
                : answer;
        }
    }
}
