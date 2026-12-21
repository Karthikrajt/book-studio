using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Layout;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Settings;
using BookStudio.Infrastructure.Stories;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Stories;

/// <summary>A story collection from idea to Gate 2 with the fake AI (Phase 15): the plan keeps the owner's concepts,
/// the chart waits for the owner, then each story's words and pictures wait for the owner before the next story.</summary>
public sealed class StoryCollectionPipelineTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    private static TestServices Services(TestDatabase database, RecordingTextModel model) =>
        new(database, configure: s => s.AddScoped<ITextModel>(_ => model));

    private static async Task<Guid> CollectionAsync(TestServices services, string concepts = "Ruva can't find his teddy at bedtime\n\nThe moon says goodnight to Dishu", int stories = 3, string kind = "Bedtime")
    {
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SeedAsync();
        }

        using (var scope = services.Scope())
        {
            var book = await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
                new NewIdea(BookType.StoryCollection, "Bedtime stories with Dishu and Ruva", "", "night time at home", "3-6", stories, null, null, StoryKind: kind, StoryConcepts: concepts), "owner");
            await services.Get<CollectionGenerator>(scope).PrepareIdeaAsync(book.Id, null);
            return book.Id;
        }
    }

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

    private static async Task<List<string>> CostsAsync(TestServices services, Guid id)
    {
        using var scope = services.Scope();
        return await services.Db(scope).Costs.Where(c => c.BookId == id).OrderBy(c => c.At).ThenBy(c => c.Id).Select(c => c.Purpose).ToListAsync();
    }

    /// <summary>After Gate 1 and the chart: story 1's words wait for the owner.</summary>
    private static async Task ToFirstStoryAsync(TestServices services, Guid id)
    {
        await Step(services, sp => sp.GetRequiredService<BookWorkflow>().ApproveIdeaAsync(id, "owner", null));
        await Generate(services, id);
        await Step(services, sp => sp.GetRequiredService<BookWorkflow>().ApproveStoryChartAsync(id, "owner"));
        await Generate(services, id);
    }

    [Fact]
    public async Task Gate_1_keeps_the_owners_concepts_fills_the_empty_ones_and_writes_no_story()
    {
        var model = new RecordingTextModel();
        await using var services = Services(database, model);
        var id = await CollectionAsync(services);

        var book = await BookAsync(services, id);
        Assert.Equal(BookStatus.Idea, book.Status);
        Assert.Equal("Bedtime", book.StoryKind);
        Assert.Equal(HeroPresence.EveryPage, book.HeroPresence);
        var parts = book.CurrentVersion!.StoryParts.OrderBy(p => p.Number).ToList();
        Assert.Equal(3, parts.Count);
        Assert.Equal("Ruva can't find his teddy at bedtime", parts[0].Concept);
        Assert.StartsWith("Stand-in concept 2", parts[1].Concept);
        Assert.Equal("The moon says goodnight to Dishu", parts[2].Concept);
        Assert.All(parts, p => Assert.Equal(StoryPartState.Waiting, p.State));
        Assert.Empty(book.CurrentVersion.Pages);
        Assert.Equal(["story collection plan", "visual bible"], await CostsAsync(services, id));
        Assert.Contains("2. EMPTY", model.Requests.Single(r => r.PromptKey == "collection.plan").Prompt);
        Assert.Contains("calm, slow and gentle", model.Requests.Single(r => r.PromptKey == "collection.plan").Prompt);

        using var scope = services.Scope();
        var estimate = services.Get<CostEstimator>(scope).EstimateCollectionInr(book, StoryPartRules.DefaultPicturesPerStory);
        Assert.True(estimate >= 0);
        Assert.Equal(0, await services.Db(scope).Assets.CountAsync(a => a.BookId == id));
    }

    [Fact]
    public async Task Each_story_waits_for_the_owner_twice_before_the_next_story_starts_and_the_book_is_laid_out_at_the_end()
    {
        var model = new RecordingTextModel();
        await using var services = Services(database, model);
        var id = await CollectionAsync(services);
        await ToFirstStoryAsync(services, id);

        // Story 1's words wait; nothing else is written or drawn.
        var book = await BookAsync(services, id);
        Assert.Equal(BookStatus.Generating, book.Status);
        Assert.Equal("Waiting for you: story 1 words", book.StatusNote);
        var version = book.CurrentVersion!;
        Assert.Equal([StoryPartState.WordsReady, StoryPartState.Waiting, StoryPartState.Waiting], version.StoryParts.OrderBy(p => p.Number).Select(p => p.State));
        Assert.Equal(2, version.Pages.Count);
        Assert.All(version.Pages, p => { Assert.Equal(1, p.StoryNumber); Assert.Null(p.ImageAssetId); });
        Assert.Contains(version.Pages[0].Checks, c => c.Name == "Story length" && c.Passed);
        Assert.Contains(version.Pages[0].Checks, c => c.Name == "Fits the kind" && c.Passed);
        Assert.Contains(version.Pages[0].Checks, c => c.Name == "Heroes in the story" && c.Passed);
        Assert.Single(model.Requests, r => r.PromptKey == "collection.write-story");

        // Running the job again spends nothing while the owner reads.
        var costs = (await CostsAsync(services, id)).Count;
        await Generate(services, id);
        Assert.Equal(costs, (await CostsAsync(services, id)).Count);

        // The owner changes story 3's idea and edits story 1's words: free, new versions, human edits.
        await Step(services, sp => sp.GetRequiredService<StoryCollectionWorkflow>().ChangeConceptAsync(id, 3, "The stars sing Ruva to sleep", "owner"));
        await Step(services, sp => sp.GetRequiredService<StoryCollectionWorkflow>().EditWordsAsync(id, 1, "Dishu and Ruva look for the teddy.\n\nThey find it under the bed.", "owner", 30));
        Assert.Equal(costs, (await CostsAsync(services, id)).Count);
        book = await BookAsync(services, id);
        Assert.Equal("Dishu and Ruva look for the teddy.\n\nThey find it under the bed.", book.CurrentVersion!.Pages.Single(p => p.Number == 1).Text);
        Assert.Equal("The stars sing Ruva to sleep", book.CurrentVersion.StoryParts.Single(p => p.Number == 3).Concept);
        Assert.Equal(version.Number + 2, book.CurrentVersion.Number);
        Assert.Equal(2, book.CurrentVersion.Pages.Count);

        // A later story's words can't be approved, and pictures can't be approved before the words.
        await Assert.ThrowsAsync<InvalidOperationException>(() => Step(services, sp => sp.GetRequiredService<StoryCollectionWorkflow>().ApproveWordsAsync(id, 2, "owner")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Step(services, sp => sp.GetRequiredService<StoryCollectionWorkflow>().ApprovePicturesAsync(id, 1, "owner")));

        // Words approved: the pictures are drawn with the chart, then wait.
        await Step(services, sp => sp.GetRequiredService<StoryCollectionWorkflow>().ApproveWordsAsync(id, 1, "owner"));
        await Generate(services, id);
        book = await BookAsync(services, id);
        Assert.Equal("Waiting for you: story 1 pictures", book.StatusNote);
        Assert.All(book.CurrentVersion!.Pages, p => Assert.NotNull(p.ImageAssetId));
        Assert.Single(model.Requests, r => r.PromptKey == "collection.write-story");
        using (var scope = services.Scope())
        {
            var pictures = await services.Db(scope).Assets.Where(a => a.BookId == id && a.Kind == AssetKind.Illustration).ToListAsync();
            Assert.Equal(2, pictures.Count);
            Assert.All(pictures, a => Assert.Contains("story chart", a.Prompt));
        }

        // One picture redrawn with a note, then the story is approved and story 2 is written.
        await Step(services, sp => sp.GetRequiredService<StoryCollectionWorkflow>().RedrawPictureAsync(id, 2, "show the teddy smiling", "owner"));
        await Step(services, sp => sp.GetRequiredService<CollectionGenerator>().RedrawPictureAsync(id, 2, "show the teddy smiling"));
        book = await BookAsync(services, id);
        Assert.Equal(1, book.CurrentVersion!.Pages.Single(p => p.Number == 2).RedoCount);
        Assert.Equal("Waiting for you: story 1 pictures", book.StatusNote);

        await Step(services, sp => sp.GetRequiredService<StoryCollectionWorkflow>().ApprovePicturesAsync(id, 1, "owner"));
        await Generate(services, id);
        book = await BookAsync(services, id);
        Assert.Equal("Waiting for you: story 2 words", book.StatusNote);
        var story1 = book.CurrentVersion!.StoryParts.Single(p => p.Number == 1);
        Assert.Equal(StoryPartState.Approved, story1.State);
        Assert.Equal("owner", story1.ApprovedBy);
        Assert.Contains("1. ", model.Requests.Where(r => r.PromptKey == "collection.write-story").Last().Prompt);

        // Stories 2 and 3 the same way; story 3 uses the changed idea.
        foreach (var number in new[] { 2, 3 })
        {
            if (number == 3)
            {
                Assert.Contains("The stars sing Ruva to sleep", model.Requests.Last(r => r.PromptKey == "collection.write-story").Prompt);
            }

            await Step(services, sp => sp.GetRequiredService<StoryCollectionWorkflow>().ApproveWordsAsync(id, number, "owner"));
            await Generate(services, id);
            await Step(services, sp => sp.GetRequiredService<StoryCollectionWorkflow>().ApprovePicturesAsync(id, number, "owner"));
            await Generate(services, id);
        }

        book = await BookAsync(services, id);
        Assert.Equal(BookStatus.DraftReady, book.Status);
        version = book.CurrentVersion!;
        Assert.All(version.StoryParts, p => Assert.Equal(StoryPartState.Approved, p.State));
        Assert.Equal(6, version.Pages.Count);
        Assert.Equal(Enumerable.Range(1, 6), version.Pages.OrderBy(p => p.Number).Select(p => p.Number));
        Assert.Equal([1, 1, 2, 2, 3, 3], version.Pages.OrderBy(p => p.Number).Select(p => p.StoryNumber!.Value));
        Assert.NotNull(version.CoverArtAssetId);

        using (var scope = services.Scope())
        {
            var interior = PdfInspector.Read(await File.ReadAllBytesAsync(Path.Combine(services.FilesRoot, version.InteriorPdfPath!)));
            Assert.True(interior.PageCount >= 24 && interior.PageCount % 2 == 0, $"{interior.PageCount} pages");
            Assert.All(interior.PageSizes, s => { Assert.Equal(8.625, s.Width, 2); Assert.Equal(8.75, s.Height, 2); });
            var checks = await services.Get<PrintChecker>(scope).CheckAsync(version, type: BookType.StoryCollection);
            Assert.All(checks, c => Assert.True(c.Passed, $"{c.Name}: {c.Detail}"));
            // The chart, then each story's words and pictures: every approval is recorded with who and when.
            Assert.Equal(7, await services.Db(scope).HumanEdits.CountAsync(e => e.BookId == id && e.After == "Approved" && e.Field.StartsWith("Story ")));
        }
    }

    [Fact]
    public async Task A_story_can_be_written_again_at_most_three_times_and_the_owners_note_reaches_the_writer()
    {
        var model = new RecordingTextModel();
        await using var services = Services(database, model);
        var id = await CollectionAsync(services);
        await ToFirstStoryAsync(services, id);

        for (var i = 1; i <= 3; i++)
        {
            await Step(services, sp => sp.GetRequiredService<StoryCollectionWorkflow>().RewriteWordsAsync(id, 1, $"make Ruva braver {i}", "owner"));
            Assert.Contains("RewriteCollectionStory", services.Jobs.Names);
            await Step(services, sp => sp.GetRequiredService<CollectionGenerator>().RewriteStoryAsync(id, 1, $"make Ruva braver {i}"));
            Assert.Contains($"make Ruva braver {i}", model.Requests.Last(r => r.PromptKey == "collection.write-story").Prompt);
        }

        var book = await BookAsync(services, id);
        Assert.Equal(3, book.CurrentVersion!.StoryParts.Single(p => p.Number == 1).WordsRedoCount);
        Assert.Equal(StoryPartState.WordsReady, book.CurrentVersion.StoryParts.Single(p => p.Number == 1).State);
        Assert.Equal(2, book.CurrentVersion.Pages.Count);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Step(services, sp => sp.GetRequiredService<StoryCollectionWorkflow>().RewriteWordsAsync(id, 1, "again", "owner")));
    }

    [Fact]
    public async Task A_story_that_fails_its_kind_check_is_written_once_more_with_the_reason()
    {
        var model = new RecordingTextModel { FailKindChecks = 1 };
        await using var services = Services(database, model);
        var id = await CollectionAsync(services);
        await ToFirstStoryAsync(services, id);

        Assert.Equal(2, model.Requests.Count(r => r.PromptKey == "collection.write-story"));
        Assert.Contains("too exciting for bedtime", model.Requests.Last(r => r.PromptKey == "collection.write-story").Prompt);
        Assert.Contains("nothing exciting, loud or surprising", model.Requests.First(r => r.PromptKey == "collection.story-check").Prompt);
        var book = await BookAsync(services, id);
        Assert.Contains(book.CurrentVersion!.Pages[0].Checks, c => c.Name == "Fits the kind" && c.Passed);
    }

    [Fact]
    public async Task A_kind_added_in_settings_is_used_without_a_code_change()
    {
        var model = new RecordingTextModel();
        await using var services = Services(database, model);
        using (var scope = services.Scope())
        {
            var store = services.Get<BookDefaultsStore>(scope);
            var defaults = await store.GetAsync();
            await store.SaveAsync(defaults with { StoryKinds = [.. defaults.StoryKinds, new StoryKind { Name = "Sea stories", Tone = "splashy and fun at the beach", Check = "nobody swims alone", Closing = "Splash!" }] });
        }

        var id = await CollectionAsync(services, kind: "Sea stories");
        await ToFirstStoryAsync(services, id);

        Assert.Equal("Sea stories", (await BookAsync(services, id)).StoryKind);
        Assert.Contains("splashy and fun at the beach", model.Requests.Single(r => r.PromptKey == "collection.write-story").Prompt);
        Assert.Contains("nobody swims alone", model.Requests.Single(r => r.PromptKey == "collection.story-check").Prompt);
    }

    [Fact]
    public void A_story_with_more_parts_than_pictures_keeps_every_paragraph()
    {
        var story = CollectionGenerator.ParseStory("""{"title":"T","parts":[{"paragraphs":["a"],"scene":"s1"},{"paragraphs":["b"],"scene":"s2"},{"paragraphs":["c","d"],"scene":"s3"}]}""", 2);
        Assert.Equal(2, story.Parts.Count);
        Assert.Equal(["b", "c", "d"], story.Parts[1].Paragraphs);
        Assert.Equal(["One", "Two"], StoryGenerator.Paragraphs("One\n\n  Two \n\n"));
    }

    /// <summary>The fake text model, remembering every request; it can fail the first kind checks.</summary>
    private sealed class RecordingTextModel : ITextModel
    {
        private readonly FakeTextModel fake = new();

        public string Provider => "fake";

        public string Model => "recording";

        public List<TextRequest> Requests { get; } = [];

        public int FailKindChecks { get; set; }

        public decimal EstimateCostUsd(TextRequest request) => 0m;

        public Task<TextResult> CompleteAsync(TextRequest request, CancellationToken cancellationToken = default)
        {
            lock (Requests)
            {
                Requests.Add(request);
            }

            if (request.PromptKey == "collection.story-check" && FailKindChecks > 0)
            {
                FailKindChecks--;
                return Task.FromResult(new TextResult("""{"passed": false, "notes": "too exciting for bedtime"}""", Model, new AiUsage(1, 1, 0, 0m)));
            }

            return fake.CompleteAsync(request, cancellationToken);
        }
    }
}
