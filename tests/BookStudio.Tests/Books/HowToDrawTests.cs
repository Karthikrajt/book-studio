using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Infrastructure.Ai.Fake;
using BookStudio.Infrastructure.Books;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Imaging;
using BookStudio.Infrastructure.Layout;
using BookStudio.Infrastructure.Prompts;
using BookStudio.Infrastructure.Settings;
using BookStudio.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStudio.Tests.Books;

/// <summary>"How to draw" books: one step sheet per page, cut by the app into numbered steps, with a "Now you try!"
/// box and dotted lines to trace for young children.</summary>
public sealed class HowToDrawTests : IAsyncLifetime
{
    private readonly TestDatabase database = new();

    public Task InitializeAsync() => database.InitializeAsync();

    public Task DisposeAsync() => database.DisposeAsync();

    [Theory]
    [InlineData("3-5", 4, true)]
    [InlineData("4-8", 4, true)]
    [InlineData("6-10", 6, false)]
    [InlineData("Adults", 6, false)]
    public void Young_children_get_fewer_steps_and_dots_to_trace(string ages, int steps, bool young)
    {
        Assert.Equal(steps, HowToDraw.Steps(ages));
        Assert.Equal(young, HowToDraw.ForYoungChildren(ages));
    }

    [Fact]
    public void The_sheet_is_two_panels_across()
    {
        Assert.Equal((2, 2), HowToDraw.Grid(4));
        Assert.Equal((2, 3), HowToDraw.Grid(6));
    }

    /// <summary>A step sheet like the AI makes: in each panel a circle, plus one more line per step.</summary>
    private static GreyBitmap Sheet(int steps)
    {
        var (columns, rows) = HowToDraw.Grid(steps);
        var sheet = new GreyBitmap(1024, 1536);
        var (w, h) = (1024 / columns, 1536 / rows);
        for (var i = 0; i < steps; i++)
        {
            var (x, y) = (i % columns * w, i / columns * h);
            sheet.DrawEllipse(x + w / 2f, y + h / 2f, 120, 120, 8);
            for (var line = 0; line < i; line++)
            {
                sheet.DrawLine(x + w / 2f - 150, y + h / 2f - 100 + line * 40, x + w / 2f + 150, y + h / 2f - 100 + line * 40, 6);
            }
        }

        return sheet;
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    public void A_sheet_is_cut_into_equal_steps_in_reading_order(int steps)
    {
        var cells = StepSheet.Cut(Sheet(steps), steps);

        Assert.Equal(steps, cells.Count);
        Assert.All(cells, c => Assert.Equal((cells[0].Width, cells[0].Height), (c.Width, c.Height)));
        var ink = cells.Select(c => c.InkShare()).ToList();
        for (var i = 1; i < steps; i++)
        {
            Assert.True(ink[i] > ink[i - 1], $"step {i + 1} should have more lines than step {i}");
        }

        // The box is cut close to the drawing, not the whole panel.
        Assert.True(cells[0].Width < 1024 / 2);
    }

    [Fact]
    public void The_trace_copy_is_light_grey_dots()
    {
        var drawing = StepSheet.Cut(Sheet(4), 4)[^1];
        var trace = StepSheet.Trace(drawing);

        Assert.Equal((drawing.Width, drawing.Height), (trace.Width, trace.Height));
        Assert.DoesNotContain(trace.Pixels, p => p < 128);
        var dots = trace.Pixels.Count(p => p < 255);
        var lines = drawing.Pixels.Count(p => p < 128);
        Assert.InRange(dots, lines / 4, lines * 3 / 4);
    }

    [Fact]
    public void A_how_to_draw_book_uses_its_own_printed_words()
    {
        var texts = new BookTexts();
        var draw = texts.For(BookType.HowToDraw);
        Assert.Equal("How to draw Happy Elephant", draw.HeadingFor("Happy Elephant"));
        Assert.Equal("HOW TO DRAW", draw.CoverLabel);
        Assert.Same(texts, texts.For(BookType.Colouring));
        Assert.NotNull((texts with { DrawHeading = "Draw it" }).Problem());
    }

    [Fact]
    public void The_layout_prints_step_pages()
    {
        var sheet = Sheet(4).ToPng();
        var book = new LayoutBook("Draw Animals", null, "Pen", "3-5", 2026, new(), [sheet, sheet], "Back text") { Steps = new StepLayout(4, Trace: true) };
        foreach (var pdf in new[] { ColouringBookLayout.Interior(book), ColouringBookLayout.Printable(book) })
        {
            Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));
        }
    }

    private sealed class Recording : IImageModel, IVisionModel, ITextModel
    {
        private readonly FakeImageModel images = new();
        private readonly FakeVisionModel vision = new();
        private readonly FakeTextModel text = new();

        public string Provider => "fake";

        public string Model => "recording";

        public List<ImageRequest> Images { get; } = [];

        public List<VisionRequest> Checks { get; } = [];

        public List<TextRequest> Texts { get; } = [];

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

        public Task<VisionResult> ReviewAsync(VisionRequest request, CancellationToken cancellationToken = default)
        {
            lock (Checks)
            {
                Checks.Add(request);
            }

            return vision.ReviewAsync(request, cancellationToken);
        }

        public Task<TextResult> CompleteAsync(TextRequest request, CancellationToken cancellationToken = default)
        {
            lock (Texts)
            {
                Texts.Add(request);
            }

            return text.CompleteAsync(request, cancellationToken);
        }
    }

    [Fact]
    public async Task A_how_to_draw_book_is_planned_drawn_checked_and_laid_out_through_the_three_gates()
    {
        var models = new Recording();
        await using var services = new TestServices(database, configure: s =>
        {
            s.AddScoped<IImageModel>(_ => models);
            s.AddScoped<IVisionModel>(_ => models);
            s.AddScoped<ITextModel>(_ => models);
        });
        Guid id;
        using (var scope = services.Scope())
        {
            await services.Get<PromptLibrary>(scope).SeedAsync();
            var book = await services.Get<BookWorkflow>(scope).CreateIdeaAsync(
                new NewIdea(BookType.HowToDraw, "Draw farm animals", "", "farm animals", "6-10", 10, null, null, Superheroes: true), "owner");
            id = book.Id;
            Assert.Equal(HeroPresence.CoverOnly, book.HeroPresence);
            Assert.False(book.Superheroes);
            await services.Get<ColouringGenerator>(scope).PrepareIdeaAsync(id, null);
            await services.Get<BookWorkflow>(scope).ApproveIdeaAsync(id, "owner", null);
            await services.Get<ColouringGenerator>(scope).GenerateAsync(id);
        }

        var plan = Assert.Single(models.Texts, r => r.PromptKey == "colouring.page-list");
        Assert.Contains("\"how to draw\" book", plan.Prompt);
        Assert.Contains("in 6 easy steps", plan.Prompt);

        var sheets = models.Images.Where(r => r.PromptKey == "howtodraw.steps").ToList();
        Assert.Equal(10, sheets.Count);
        Assert.DoesNotContain(models.Images, r => r.PromptKey == "colouring.line-art");
        Assert.All(sheets, r =>
        {
            Assert.Contains("grid of 6 equal square panels, 2 panels across and 3 panels down", r.Prompt);
            Assert.Contains(HeroPresenceRules.NoPeopleLine, r.Prompt);
            Assert.Null(r.References);
            Assert.DoesNotContain("{{", r.Prompt);
        });

        var checks = models.Checks.Where(c => c.PromptKey == "howtodraw.vision-check").ToList();
        Assert.Equal(10, checks.Count);
        Assert.All(checks, c => Assert.DoesNotContain("{{", c.Question));
        Assert.All(checks, c => Assert.Contains("guide line is rubbed out", c.Question));

        using (var scope = services.Scope())
        {
            var book = await services.Db(scope).Books.Include(b => b.Versions).FirstAsync(b => b.Id == id);
            Assert.Equal(BookStatus.DraftReady, book.Status);
            Assert.Equal("How to draw book", book.TypeLabel);
            Assert.True(File.Exists(Path.Combine(services.FilesRoot, book.CurrentVersion!.InteriorPdfPath!)));
            Assert.True(File.Exists(Path.Combine(services.FilesRoot, book.CurrentVersion.PrintablePdfPath!)));
        }
    }
}
