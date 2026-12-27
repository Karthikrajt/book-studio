namespace BookStudio.Core.Books;

/// <summary>The state of one step of a book's journey or of one stage of background work.</summary>
public enum StepState
{
    /// <summary>Not reached yet.</summary>
    Pending,

    /// <summary>Finished.</summary>
    Done,

    /// <summary>The app is working on it in the background.</summary>
    Working,

    /// <summary>Waiting for the owner's decision or edits.</summary>
    YourTurn,

    /// <summary>Stopped: the AI service refused, a spending limit was reached, or the book was rejected here.</summary>
    Failed,

    /// <summary>Will not happen (the book was rejected earlier).</summary>
    Skipped,
}

/// <summary>One step of a book's journey: Idea, Plan, Drawings, Pages, Cover, Listing, Publish.</summary>
/// <param name="Key">A stable name, such as "pages".</param>
/// <param name="Label">The words shown on the step.</param>
/// <param name="State">Where the step is.</param>
/// <param name="Note">A short line under the label, such as "Your turn" or "Drawing 4 of 30".</param>
/// <param name="Href">Where the step opens, relative to the site root; null when there is nothing to open yet.</param>
public sealed record JourneyStep(string Key, string Label, StepState State, string Note, string? Href);

/// <summary>Works out a book's whole journey from its status and stored data, so every book screen can show the
/// owner where the book is and what comes next. Reads only; never changes the book.</summary>
public static class BookJourney
{
    public static IReadOnlyList<JourneyStep> For(Book book)
    {
        var id = book.Id;
        var version = book.CurrentVersion;
        var stopped = IsStopped(book.StatusNote);
        var drawing = DrawingProgress.For(book);
        var s = book.Status;

        // How far the book got: 0 = idea, 1 = plan approved, 2 = draft approved, 3 = listing approved, 4 = live.
        var reached = s switch
        {
            BookStatus.Idea => 0,
            BookStatus.IdeaApproved or BookStatus.Generating or BookStatus.ChecksFailed or BookStatus.DraftReady => 1,
            BookStatus.DraftApproved or BookStatus.ListingReady => 2,
            BookStatus.ListingApproved or BookStatus.Queued or BookStatus.Publishing or BookStatus.InStoreReview => 3,
            BookStatus.Live or BookStatus.Retired => 4,
            _ => ApprovedGates(book),
        };

        var steps = new List<JourneyStep>
        {
            new("idea", "Idea", StepState.Done, "Written", $"books/{id}"),
            Plan(),
            Drawings(),
            new("pages", "Pages", Gate2State(), Gate2Note("Review and edit"), reached >= 1 ? $"books/{id}/review" : null),
            new("cover", "Cover", Gate2State(), Gate2Note("Front and back"), s == BookStatus.DraftReady || reached >= 2 ? $"books/{id}/cover" : null),
            Listing(),
            Publish(),
        };

        if (s == BookStatus.Rejected)
        {
            // Everything after the last approved gate: the first open step is where it was rejected.
            var failedOne = false;
            for (var i = 1; i < steps.Count; i++)
            {
                if (steps[i].State == StepState.Done)
                {
                    continue;
                }

                steps[i] = steps[i] with { State = failedOne ? StepState.Skipped : StepState.Failed, Note = failedOne ? "" : "Rejected", Href = failedOne ? null : steps[i].Href };
                failedOne = true;
            }
        }

        return steps;

        JourneyStep Plan() => s switch
        {
            BookStatus.Idea when stopped => new("plan", "Plan", StepState.Failed, "Stopped", $"books/{id}/idea"),
            BookStatus.Idea when version is null => new("plan", "Plan", StepState.Working, "Writing the page list", $"books/{id}/idea"),
            BookStatus.Idea when IsRewriting(book) => new("plan", "Plan", StepState.Working, $"Writing the new {BookActivity.PlanName(book.Type)}", $"books/{id}/idea"),
            BookStatus.Idea => new("plan", "Plan", StepState.YourTurn, "Your turn", $"books/{id}/idea"),
            _ => new("plan", "Plan", reached >= 1 ? StepState.Done : StepState.Pending, reached >= 1 ? "Approved" : "", null),
        };

        JourneyStep Drawings() => s switch
        {
            BookStatus.IdeaApproved or BookStatus.Generating or BookStatus.ChecksFailed when stopped =>
                new("drawings", "Drawings", StepState.Failed, "Stopped", $"books/{id}"),
            BookStatus.IdeaApproved or BookStatus.Generating or BookStatus.ChecksFailed =>
                new("drawings", "Drawings", StepState.Working, drawing is { Total: > 1 } d && d.Done < d.Total ? $"{d.Done} of {d.Total}" : "Working", $"books/{id}"),
            _ when reached >= 1 && (s != BookStatus.Rejected || AllDrawn()) => new("drawings", "Drawings", StepState.Done, "Done", null),
            _ => new("drawings", "Drawings", StepState.Pending, "", null),
        };

        bool AllDrawn() => version is { Pages.Count: > 0 } v && v.Pages.All(p => p.ImageAssetId is not null);

        StepState Gate2State() => s switch
        {
            BookStatus.DraftReady => StepState.YourTurn,
            _ when reached >= 2 => StepState.Done,
            _ => StepState.Pending,
        };

        string Gate2Note(string yourTurn) => s switch
        {
            BookStatus.DraftReady => "Your turn",
            _ when reached >= 2 => "Approved",
            _ => "",
        };

        JourneyStep Listing() => s switch
        {
            BookStatus.DraftApproved when stopped => new("listing", "Listing", StepState.Failed, "Stopped", $"books/{id}"),
            BookStatus.DraftApproved => new("listing", "Listing", StepState.Working, "Writing the listing", $"books/{id}/listing"),
            BookStatus.ListingReady => new("listing", "Listing", StepState.YourTurn, "Your turn", $"books/{id}/listing"),
            _ when reached >= 3 => new("listing", "Listing", StepState.Done, "Approved", $"books/{id}/listing"),
            _ => new("listing", "Listing", StepState.Pending, "", null),
        };

        JourneyStep Publish() => s switch
        {
            BookStatus.ListingApproved or BookStatus.Queued => new("publish", "Publish", StepState.Working, "Waiting for its slot", $"books/{id}/kdp"),
            BookStatus.Publishing => new("publish", "Publish", StepState.YourTurn, "Your turn", $"books/{id}/kdp"),
            BookStatus.InStoreReview => new("publish", "Publish", StepState.Working, "Store review", $"books/{id}"),
            BookStatus.Live => new("publish", "Publish", StepState.Done, "Live", $"books/{id}/kdp"),
            BookStatus.Retired => new("publish", "Publish", StepState.Done, "Retired", null),
            _ => new("publish", "Publish", StepState.Pending, "", null),
        };
    }

    /// <summary>True when the book's note says the work stopped: the AI service refused ("Stopped:") or a spending
    /// limit was reached ("Waiting:").</summary>
    public static bool IsStopped(string? note) =>
        note is not null && (note.StartsWith("Stopped:", StringComparison.Ordinal) || note.StartsWith("Waiting:", StringComparison.Ordinal));

    /// <summary>The note on an idea while the AI writes it again with the owner's note.</summary>
    public const string NewPlanNote = "Making a new page list";

    /// <summary>The AI is writing the idea again (a new script, story or page list) with the owner's note.</summary>
    public static bool IsRewriting(Book book) => book.Status == BookStatus.Idea && book.StatusNote == NewPlanNote;

    /// <summary>The owner's last request at Gate 1 for a new script, story or page list, while no newer version has
    /// answered it. Null when there is none, or the approvals are not loaded.</summary>
    public static Approval? PendingRewrite(Book book) =>
        book.Status == BookStatus.Idea && LastRewrite(book) is { } last && last.VersionNumber == (book.CurrentVersion?.Number ?? 0) ? last : null;

    /// <summary>The owner's last request at Gate 1 for a new script, story or page list, answered or not.</summary>
    public static Approval? LastRewrite(Book book) =>
        book.Approvals.Where(a => a is { Gate: 1, Decision: ApprovalDecision.Redo }).OrderBy(a => a.At).ThenBy(a => a.VersionNumber).LastOrDefault();

    /// <summary>The highest gate approved, from the approval log (0 when none or not loaded).</summary>
    private static int ApprovedGates(Book book) =>
        book.Approvals.Where(a => a.Decision == ApprovalDecision.Approved).Select(a => a.Gate).DefaultIfEmpty(0).Max();
}
