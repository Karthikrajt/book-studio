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

namespace BookStudio.Tests.Books;

/// <summary>Every page and cover picture of a new book is drawn from its visual bible; books made before the
/// visual bible are drawn exactly as before.</summary>
public sealed class VisualBiblePictureTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    private sealed class RecordingImageModel : IImageModel
    {
        private readonly FakeImageModel fake = new();

        public string Provider => "fake";

        public string Model => "recording";

        public List<ImageRequest> Requests { get; } = [];

        public decimal EstimateCostUsd(ImageRequest request) => 0m;

        public Task<ImageResult> GenerateAsync(ImageRequest request, CancellationToken cancellationToken = default)
        {
            lock (Requests)
            {
                Requests.Add(request);
            }

            return fake.GenerateAsync(request, cancellationToken);
        }
    }

    /// <summary>Makes a book up to Gate 2 and returns every picture request. <paramref name="withoutBible"/> removes
    /// the bible after Gate 1 is prepared, as for a book made before Phase 3.</summary>
    private async Task<(List<ImageRequest> Requests, BookVersion Version)> MakeBookAsync(bool withoutBible)
    {
        var images = new RecordingImageModel();
        await using var services = new TestServices(database, configure: s => s.AddScoped<IImageModel>(_ => images));
        Guid id;
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SeedAsync();
            id = (await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
                new NewIdea(BookType.Colouring, "Kites", "", "kites", "4-8", 10, null, null), "owner")).Id;
            await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(id, null);
        }

        if (withoutBible)
        {
            using var scope = services.Scope();
            var db = services.Db(scope);
            foreach (var v in await db.BookVersions.Where(v => v.BookId == id).ToListAsync())
            {
                v.VisualBibleJson = null;
            }

            await db.SaveChangesAsync();
        }

        using (var scope = services.Scope())
        {
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(id, "owner", null);
            await services.Get<ColouringGenerator>(scope).GenerateAsync(id);
        }

        using (var scope = services.Scope())
        {
            var book = await services.Db(scope).Books.Include(b => b.Versions).ThenInclude(v => v.Pages).AsSplitQuery().FirstAsync(b => b.Id == id);
            Assert.Equal(BookStatus.DraftReady, book.Status);
            return (images.Requests, book.CurrentVersion!);
        }
    }

    [Fact]
    public async Task Every_page_and_the_cover_are_drawn_from_the_bible()
    {
        var (requests, version) = await MakeBookAsync(withoutBible: false);
        var bible = version.VisualBible!;

        var pages = requests.Where(r => r.PromptKey == "colouring.line-art").ToList();
        Assert.NotEmpty(pages);
        Assert.All(pages, r =>
        {
            Assert.EndsWith(bible.PromptText(forCover: false), r.Prompt);
            Assert.DoesNotContain(bible.Palette[0].Hex, r.Prompt);
            Assert.DoesNotContain("{{", r.Prompt);
        });

        var cover = Assert.Single(requests, r => r.PromptKey == "colouring.cover-art");
        Assert.EndsWith(bible.PromptText(forCover: true), cover.Prompt);
        Assert.Contains(bible.Palette[0].Hex, cover.Prompt);
    }

    [Fact]
    public async Task A_book_made_before_the_bible_is_drawn_exactly_as_before()
    {
        var (requests, version) = await MakeBookAsync(withoutBible: true);
        var lineArt = PromptLibrary.LoadDefaults().Single(d => d.Key == "colouring.line-art");
        var oldWording = new PromptTemplate { Key = lineArt.Key, Text = lineArt.Replaces![1] }; // before Phases 3 and 4

        Assert.Null(version.VisualBible);
        var page = requests.First(r => r.PromptKey == "colouring.line-art");
        var values = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["ageRange"] = "4-8",
            ["subject"] = version.Pages.OrderBy(p => p.Number).First().Subject,
            ["character"] = string.IsNullOrWhiteSpace(version.Hero) ? "" : $"If the scene has the book's main character, draw them exactly like this: {version.Hero}.",
            ["note"] = "",
        };
        Assert.Equal(oldWording.Render(values).Trim(), page.Prompt);
        Assert.DoesNotContain("Visual bible", string.Join(" ", requests.Select(r => r.Prompt)));
    }

    [Fact]
    public void The_picture_prompts_differ_from_their_old_wording_only_by_the_bible_and_the_references()
    {
        // The cover prompt has two newer wordings on top (the cover layout, then the cover text rule), so its
        // chain starts two steps back.
        foreach (var (key, skip) in new[] { ("colouring.line-art", 0), ("colouring.cover-art", 2) })
        {
            var seed = PromptLibrary.LoadDefaults().Single(d => d.Key == key);
            var wordings = new[] { seed.Text }.Concat(seed.Replaces!).Skip(skip).ToList();
            Assert.Equal(wordings[1] + " {{References}}", wordings[0]);
            Assert.Equal(wordings[2] + " {{VisualBible}}", wordings[1]);
        }
    }
}
