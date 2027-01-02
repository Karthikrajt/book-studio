using BookStudio.Core.Stories;

namespace BookStudio.Core.Books;

/// <summary>One stage of background work, such as "Drawing the pages". Done and Total are real counts from the
/// stored pages, or null when the stage has nothing to count.</summary>
public sealed record ActivityStage(string Name, StepState State, string? Detail = null, int? Done = null, int? Total = null)
{
    public int? Percent => Done is { } d && Total is { } t && t > 0 ? (int)Math.Round(100.0 * d / t) : null;
}

/// <summary>What the app is doing for a book right now, stage by stage, worked out only from stored data (status,
/// status note, pages, files), so it stays right after a restart and never invents a percentage.</summary>
/// <param name="Title">The heading, such as "Making your book".</param>
/// <param name="Stages">Every stage in order.</param>
/// <param name="Problem">Why the work stopped, when it did (the book's note).</param>
public sealed record BookActivity(string Title, IReadOnlyList<ActivityStage> Stages, string? Problem)
{
    public bool Stopped => Problem is not null;

    /// <summary>The stage being worked on (or the one that failed), if any.</summary>
    public ActivityStage? Current => Stages.FirstOrDefault(s => s.State is StepState.Working or StepState.Failed);

    /// <summary>Null when nothing runs in the background for the book.</summary>
    /// <param name="book">The book, loaded with its versions and pages.</param>
    /// <param name="expectSample">Settings asks for a sample drawing at Gate 1.</param>
    /// <param name="expectCoverArt">Settings asks for a colour cover picture.</param>
    public static BookActivity? For(Book book, bool expectSample = false, bool expectCoverArt = false)
    {
        var version = book.CurrentVersion;
        var problem = BookJourney.IsStopped(book.StatusNote) ? book.StatusNote : null;
        var stages = book.Status switch
        {
            BookStatus.Idea => PlanStages(book, version, expectSample),
            BookStatus.IdeaApproved or BookStatus.Generating or BookStatus.ChecksFailed when version is not null && IsOwnerRedo(version) => RedoStages(version),
            BookStatus.IdeaApproved or BookStatus.Generating or BookStatus.ChecksFailed => DrawingStages(book, version, expectCoverArt),
            BookStatus.DraftApproved =>
            [
                new ActivityStage("Draft approved", StepState.Done),
                new ActivityStage("Writing the store listing", StepState.Working, "Description, keywords and categories for each store"),
                new ActivityStage("Ready for you at Gate 3", StepState.Pending),
            ],
            BookStatus.DraftReady when BookLook.IsUpdating(book) =>
            [
                new ActivityStage("Your pictures and words kept", StepState.Done),
                new ActivityStage("Putting the newest look on the cover and the pages", StepState.Working),
                new ActivityStage("Ready for your review at Gate 2", StepState.Pending),
            ],
            _ => null,
        };

        if (stages is null)
        {
            return null;
        }

        if (problem is not null)
        {
            // The running stage is the one that stopped.
            var i = stages.FindIndex(s => s.State == StepState.Working);
            if (i >= 0)
            {
                stages[i] = stages[i] with { State = StepState.Failed, Detail = problem };
            }
        }

        var title = book.Status switch
        {
            BookStatus.Idea => "Planning your book",
            BookStatus.DraftApproved => "Writing the listing",
            BookStatus.DraftReady => "Updating your book",
            _ when version is not null && IsOwnerRedo(version) => "Redrawing your pages",
            _ => "Making your book",
        };
        return new BookActivity(problem is null ? title : "Stopped: " + char.ToLowerInvariant(title[0]) + title[1..], stages, problem);
    }

    /// <summary>The version was made for the owner's Gate 2 redraws ("Redo: page 3 (…)").</summary>
    public static bool IsOwnerRedo(BookVersion version) =>
        version.Notes?.StartsWith("Redo:", StringComparison.Ordinal) == true || version.Pages.Any(p => p.RedoRequested);

    private static List<ActivityStage>? PlanStages(Book book, BookVersion? version, bool expectSample)
    {
        var sample = version?.Pages.OrderBy(p => p.Number).FirstOrDefault();
        if (version is not null && (BookJourney.IsRewriting(book) || (BookJourney.IsStopped(book.StatusNote) && BookJourney.PendingRewrite(book) is not null)))
        {
            return RewriteStages(book);
        }

        var samplePending = expectSample && version is not null && sample?.ImageAssetId is null;
        if (version is not null && book.StatusNote == Stories.StoryReview.CheckingNote)
        {
            return
            [
                new("Story written", StepState.Done, $"{version.Pages.Count} pages"),
                new("Checking safety and quality", StepState.Working),
                new("Ready for your decision at Gate 1", StepState.Pending),
            ];
        }

        if (version is not null && !samplePending)
        {
            return null; // Waiting for the owner, nothing running.
        }

        var stages = new List<ActivityStage>
        {
            new("Idea saved", StepState.Done),
            version is null
                ? new("Writing the page list and the look of the book", StepState.Working, book.StatusNote)
                : new("Page list and look of the book written", StepState.Done, $"{version.Pages.Count} pages planned"),
        };
        if (expectSample)
        {
            stages.Add(new("Drawing a sample page", version is null ? StepState.Pending : StepState.Working));
        }

        stages.Add(new("Ready for your decision at Gate 1", StepState.Pending));
        return stages;
    }

    /// <summary>What the AI writes at Gate 1, in the owner's words.</summary>
    public static string PlanName(BookType type) => type switch
    {
        BookType.Comic => "script",
        BookType.PictureStory => "story",
        BookType.StoryCollection => "story ideas",
        _ => "page list",
    };

    /// <summary>The owner asked for a new script, story or page list. The version on the screen is still the earlier one.</summary>
    private static List<ActivityStage> RewriteStages(Book book)
    {
        var stages = new List<ActivityStage>
        {
            new("Your note saved", StepState.Done),
            new($"Writing the new {PlanName(book.Type)}", StepState.Working, "It takes a few minutes. Until then you see the earlier one below."),
        };
        if (book.Type is BookType.PictureStory or BookType.Comic)
        {
            stages.Add(new("Checking safety and quality", StepState.Pending));
        }

        stages.Add(new("Ready for your decision at Gate 1", StepState.Pending));
        return stages;
    }

    private static List<ActivityStage> DrawingStages(Book book, BookVersion? version, bool expectCoverArt)
    {
        var pages = version?.Pages ?? [];
        var total = pages.Count;
        var drawn = pages.Count(p => p.ImageAssetId is not null);
        var allDrawn = total > 0 && drawn == total;
        var note = book.StatusNote ?? "";
        var ordered = note.Contains(Ai.PictureOrder.WaitingWords, StringComparison.Ordinal);
        var wantsCover = expectCoverArt || version?.CoverArtAssetId is not null;
        var coverDone = version?.CoverArtAssetId is not null;
        var redrawing = book.Status == BookStatus.ChecksFailed || note.Contains("redraw", StringComparison.OrdinalIgnoreCase);

        var stages = new List<ActivityStage> { new("Plan approved at Gate 1", StepState.Done) };

        // Picture stories: the story picture chart comes first and waits for the owner's OK.
        if (BookTypes.IsStory(book.Type))
        {
            var chartDrawn = version?.StoryChartAssetId is not null;
            var chartApproved = version?.StoryChartApprovedAt is not null;
            stages.Add(new("Story picture chart",
                chartApproved ? StepState.Done : chartDrawn ? StepState.YourTurn : StepState.Working,
                chartApproved ? "Approved by you" : chartDrawn ? "Waiting for you: approve it or redraw it with a note" : "Drawing the characters, places and things"));
            if (!chartApproved)
            {
                stages.Add(book.Type == BookType.StoryCollection
                    ? new("Writing and drawing the stories, one at a time", StepState.Pending, null, 0, version?.StoryParts.Count ?? 0)
                    : new("Drawing the pages", StepState.Pending, null, 0, total));
                stages.Add(new("Painting the colour cover picture", StepState.Pending));
                stages.Add(new("Checking every page and laying out the print files", StepState.Pending));
                stages.Add(new("Ready for your review at Gate 2", StepState.Pending));
                return stages;
            }
        }

        // Story collections: one story at a time, each waiting for the owner twice (words, then pictures).
        if (book.Type == BookType.StoryCollection && version is not null)
        {
            var parts = version.StoryParts;
            var approved = parts.Count(p => p.State == StoryPartState.Approved);
            var current = StoryPartRules.Current(parts);
            stages.Add(new("Writing and drawing the stories, one at a time",
                current is null ? StepState.Done : StoryPartRules.WaitsForOwner(current) || FactsWait(book, current) ? StepState.YourTurn : StepState.Working,
                current is null ? $"All {parts.Count} stories approved by you"
                    : StoryPartRules.WaitsForOwner(current) ? StoryPartRules.WaitingNote(current)
                    : FactsWait(book, current) ? HistoryRules.FactsWaitingNote(current.Number)
                    : current.State == StoryPartState.DrawingPictures ? $"Drawing story {current.Number}'s pictures"
                    : $"Writing story {current.Number}",
                approved, parts.Count));
            stages.Add(new("Painting the colour cover picture", current is null && !coverDone ? StepState.Working : coverDone ? StepState.Done : StepState.Pending));
            stages.Add(new("Laying out the print files", current is null && coverDone ? StepState.Working : StepState.Pending));
            stages.Add(new("Ready for your review at Gate 2", StepState.Pending));
            return stages;
        }

        stages.AddRange(
        [
            new("Drawing the pages",
                book.Status == BookStatus.IdeaApproved && drawn == 0 ? StepState.Working : allDrawn ? StepState.Done : StepState.Working,
                allDrawn ? $"{total} drawings" : book.Status == BookStatus.IdeaApproved && drawn == 0 ? "Starting shortly" : ordered ? note : $"Drawing page {drawn + 1} of {total}",
                drawn, total),
        ]);

        if (wantsCover)
        {
            stages.Add(new("Painting the colour cover picture",
                coverDone ? StepState.Done : allDrawn && !redrawing ? StepState.Working : StepState.Pending));
        }

        var checking = allDrawn && (!wantsCover || coverDone);
        if (redrawing)
        {
            var failedPages = pages.Count(p => p.Flagged);
            stages.Add(new("Checking every page", StepState.Done));
            stages.Add(new("Redrawing pages that failed a check", StepState.Working, ordered ? note : failedPages > 0 ? $"{failedPages} page(s) failed a check" : null));
            stages.Add(new("Checking again and laying out the print files", StepState.Pending));
        }
        else
        {
            stages.Add(new("Checking every page and laying out the print files", checking ? StepState.Working : StepState.Pending,
                checking ? "Safety, line and print checks, then the PDFs" : null));
        }

        stages.Add(new("Ready for your review at Gate 2", StepState.Pending));
        return stages;
    }

    /// <summary>A history story whose new facts the owner still has to tick.</summary>
    private static bool FactsWait(Book book, StoryPart current) => book.StatusNote == HistoryRules.FactsWaitingNote(current.Number);

    private static List<ActivityStage> RedoStages(BookVersion version)
    {
        var waiting = version.Pages.Count(p => p.RedoRequested);
        // The version's note lists the pages asked for: "Redo: page 3 (note); page 7".
        var listed = version.Notes is { } n && n.StartsWith("Redo:", StringComparison.Ordinal)
            ? System.Text.RegularExpressions.Regex.Matches(n, @"(?:^Redo: |; )page \d+").Count
            : 0;
        var asked = Math.Max(waiting, listed);
        return
        [
            new("Your redraw requests saved", StepState.Done, $"{asked} page(s)"),
            new("Redrawing the pages", waiting > 0 ? StepState.Working : StepState.Done,
                waiting > 0 ? $"{waiting} still to draw" : "All redrawn", asked - waiting, asked),
            new("Checking the pages and laying out the print files", waiting > 0 ? StepState.Pending : version.InteriorPdfPath is null ? StepState.Working : StepState.Done),
            new("Back to you for review", StepState.Pending),
        ];
    }
}
