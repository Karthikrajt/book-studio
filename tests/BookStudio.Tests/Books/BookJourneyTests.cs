using BookStudio.Core.Books;

namespace BookStudio.Tests.Books;

/// <summary>Phase 13: the journey stepper and the stage tracker, worked out from stored data only.</summary>
public sealed class BookJourneyTests
{
    private static Book BookAt(params BookStatus[] path)
    {
        var book = new Book { Title = "Cows" };
        foreach (var gate in new[] { 1, 2, 3 })
        {
            book.Approvals.Add(new Approval { Gate = gate, Decision = ApprovalDecision.Approved });
        }

        foreach (var status in path)
        {
            book.MoveTo(status);
        }

        return book;
    }

    private static BookVersion Version(int pages, int drawn, string? notes = null) => new()
    {
        Number = 1,
        Notes = notes,
        Pages = Enumerable.Range(1, pages).Select(n => new Page { Number = n, ImageAssetId = n <= drawn ? Guid.NewGuid() : null }).ToList(),
    };

    private static StepState State(Book book, string key) => BookJourney.For(book).Single(s => s.Key == key).State;

    [Fact]
    public void A_new_idea_is_writing_its_plan_then_waits_for_the_owner()
    {
        var book = new Book();
        Assert.Equal(StepState.Done, State(book, "idea"));
        Assert.Equal(StepState.Working, State(book, "plan"));
        Assert.Equal(StepState.Pending, State(book, "drawings"));

        book.Versions.Add(Version(10, 0));
        Assert.Equal(StepState.YourTurn, State(book, "plan"));
        Assert.Equal($"books/{book.Id}/idea", BookJourney.For(book).Single(s => s.Key == "plan").Href);
    }

    [Fact]
    public void Drawing_shows_the_real_count()
    {
        var book = BookAt(BookStatus.IdeaApproved, BookStatus.Generating);
        book.Versions.Add(Version(10, 4));
        var drawings = BookJourney.For(book).Single(s => s.Key == "drawings");
        Assert.Equal(StepState.Working, drawings.State);
        Assert.Equal("4 of 10", drawings.Note);
        Assert.Equal(StepState.Done, State(book, "plan"));
        Assert.Equal(StepState.Pending, State(book, "listing"));
    }

    [Fact]
    public void A_stop_shows_as_failed()
    {
        var book = BookAt(BookStatus.IdeaApproved, BookStatus.Generating);
        book.Versions.Add(Version(10, 4));
        book.StatusNote = "Stopped: the AI service refused the key";
        Assert.Equal(StepState.Failed, State(book, "drawings"));

        var activity = BookActivity.For(book)!;
        Assert.True(activity.Stopped);
        Assert.Equal(StepState.Failed, activity.Current!.State);
        Assert.Equal(book.StatusNote, activity.Current.Detail);
    }

    [Fact]
    public void Draft_review_opens_pages_and_cover()
    {
        var book = BookAt(BookStatus.IdeaApproved, BookStatus.Generating, BookStatus.DraftReady);
        book.Versions.Add(Version(10, 10));
        Assert.Equal(StepState.Done, State(book, "drawings"));
        Assert.Equal(StepState.YourTurn, State(book, "pages"));
        Assert.Equal(StepState.YourTurn, State(book, "cover"));
        Assert.Equal($"books/{book.Id}/cover", BookJourney.For(book).Single(s => s.Key == "cover").Href);
        Assert.Null(BookActivity.For(book));
    }

    [Theory]
    [InlineData(BookStatus.ListingReady, "listing", StepState.YourTurn)]
    [InlineData(BookStatus.Queued, "publish", StepState.Working)]
    [InlineData(BookStatus.Publishing, "publish", StepState.YourTurn)]
    [InlineData(BookStatus.Live, "publish", StepState.Done)]
    public void Later_steps_follow_the_status(BookStatus to, string key, StepState expected)
    {
        var path = new List<BookStatus> { BookStatus.IdeaApproved, BookStatus.Generating, BookStatus.DraftReady, BookStatus.DraftApproved, BookStatus.ListingReady };
        var rest = new[] { BookStatus.ListingApproved, BookStatus.Queued, BookStatus.Publishing, BookStatus.InStoreReview, BookStatus.Live };
        foreach (var s in rest)
        {
            if (path[^1] == to)
            {
                break;
            }

            path.Add(s);
        }

        var book = BookAt([.. path]);
        Assert.Equal(expected, State(book, key));
        Assert.Equal(StepState.Done, State(book, "pages"));
    }

    [Fact]
    public void A_rejected_idea_marks_the_plan_failed_and_skips_the_rest()
    {
        var book = BookAt(BookStatus.Rejected);
        book.Approvals.Clear();
        var steps = BookJourney.For(book);
        Assert.Equal(StepState.Failed, steps.Single(s => s.Key == "plan").State);
        Assert.All(steps.SkipWhile(s => s.Key != "drawings"), s => Assert.Equal(StepState.Skipped, s.State));
    }

    [Fact]
    public void A_draft_rejected_at_gate_2_keeps_its_drawings_done()
    {
        var book = BookAt(BookStatus.IdeaApproved, BookStatus.Generating, BookStatus.DraftReady, BookStatus.Rejected);
        book.Approvals.Clear();
        book.Versions.Add(Version(5, 5));
        book.Approvals.Add(new Approval { Gate = 1, Decision = ApprovalDecision.Approved });
        Assert.Equal(StepState.Done, State(book, "plan"));
        Assert.Equal(StepState.Done, State(book, "drawings"));
        Assert.Equal(StepState.Failed, State(book, "pages"));
        Assert.Equal(StepState.Skipped, State(book, "publish"));
    }

    [Fact]
    public void Activity_lists_drawing_cover_and_checks()
    {
        var book = BookAt(BookStatus.IdeaApproved, BookStatus.Generating);
        book.Versions.Add(Version(10, 4));
        var activity = BookActivity.For(book, expectCoverArt: true)!;
        var names = activity.Stages.Select(s => s.Name).ToList();
        Assert.Equal(["Plan approved at Gate 1", "Drawing the pages", "Painting the colour cover picture", "Checking every page and laying out the print files", "Ready for your review at Gate 2"], names);
        var drawing = activity.Stages[1];
        Assert.Equal((StepState.Working, 4, 10, 40), (drawing.State, drawing.Done!.Value, drawing.Total!.Value, drawing.Percent!.Value));
        Assert.Equal(StepState.Pending, activity.Stages[2].State);

        // All drawn: the cover is being painted.
        foreach (var p in book.CurrentVersion!.Pages)
        {
            p.ImageAssetId ??= Guid.NewGuid();
        }

        activity = BookActivity.For(book, expectCoverArt: true)!;
        Assert.Equal(StepState.Working, activity.Stages[2].State);

        // Cover painted: checks and layout run.
        book.CurrentVersion.CoverArtAssetId = Guid.NewGuid();
        activity = BookActivity.For(book, expectCoverArt: true)!;
        Assert.Equal(StepState.Done, activity.Stages[2].State);
        Assert.Equal(StepState.Working, activity.Stages[3].State);
    }

    [Fact]
    public void Activity_shows_automatic_redraws()
    {
        var book = BookAt(BookStatus.IdeaApproved, BookStatus.Generating, BookStatus.ChecksFailed);
        book.Versions.Add(Version(4, 4));
        var activity = BookActivity.For(book)!;
        Assert.Contains(activity.Stages, s => s.Name == "Redrawing pages that failed a check" && s.State == StepState.Working);
    }

    [Fact]
    public void Activity_counts_the_owners_redraws()
    {
        var book = BookAt(BookStatus.IdeaApproved, BookStatus.Generating, BookStatus.DraftReady, BookStatus.Generating);
        var version = Version(6, 6, "Redo: page 2 (bigger cow); page 5");
        version.Pages[1].RedoRequested = true;
        book.Versions.Add(version);
        var activity = BookActivity.For(book)!;
        Assert.Equal("Redrawing your pages", activity.Title);
        var redraw = activity.Stages[1];
        Assert.Equal((StepState.Working, 1, 2), (redraw.State, redraw.Done!.Value, redraw.Total!.Value));

        version.Pages[1].RedoRequested = false;
        activity = BookActivity.For(book)!;
        Assert.Equal(StepState.Done, activity.Stages[1].State);
        Assert.Equal(StepState.Working, activity.Stages[2].State);
    }

    [Fact]
    public void Activity_at_gate_1_waits_for_the_sample_only_when_asked()
    {
        var book = new Book();
        Assert.Equal(StepState.Working, BookActivity.For(book)!.Stages[1].State);
        book.Versions.Add(Version(10, 0));
        Assert.Null(BookActivity.For(book));
        var withSample = BookActivity.For(book, expectSample: true)!;
        Assert.Contains(withSample.Stages, s => s.Name == "Drawing a sample page" && s.State == StepState.Working);
    }

    [Theory]
    [InlineData(BookType.Comic, "Writing the new script")]
    [InlineData(BookType.Colouring, "Writing the new page list")]
    public void Activity_shows_a_rewrite_at_once_and_why_it_stopped(BookType type, string stage)
    {
        var book = new Book { Type = type, StatusNote = BookJourney.NewPlanNote };
        book.Versions.Add(Version(10, 0));
        book.Approvals.Add(new Approval { Gate = 1, Decision = ApprovalDecision.Redo, Note = "no wrapper", VersionNumber = book.CurrentVersion!.Number });
        Assert.Equal((stage, StepState.Working), (BookActivity.For(book)!.Current!.Name, BookActivity.For(book)!.Current!.State));

        Assert.Contains(BookJourney.For(book), s => s.Key == "plan" && s.State == StepState.Working);

        book.StatusNote = "Waiting: the limit is reached";
        var stopped = BookActivity.For(book)!;
        Assert.True(stopped.Stopped);
        Assert.Equal((stage, book.StatusNote), (stopped.Current!.Name, stopped.Current.Detail));

        // Answered by a newer version: nothing is left to write.
        book.Approvals[0].VersionNumber--;
        Assert.Null(BookJourney.PendingRewrite(book));
        Assert.Null(BookActivity.For(book));
    }

    [Fact]
    public void Nothing_runs_for_a_live_book() =>
        Assert.Null(BookActivity.For(BookAt(BookStatus.Rejected)));
}
