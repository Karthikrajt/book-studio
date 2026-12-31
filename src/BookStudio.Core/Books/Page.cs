namespace BookStudio.Core.Books;

/// <summary>One page of a book version: a drawing for colouring books, or text plus art for stories.</summary>
public sealed class Page
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid BookVersionId { get; set; }
    public int Number { get; set; }

    /// <summary>What the drawing shows, such as "a cow in a meadow".</summary>
    public string Subject { get; set; } = "";

    /// <summary>A short friendly name for the picture, such as "Happy Elephant", printed as the page heading.</summary>
    public string? Name { get; set; }

    /// <summary>One simple, true fact for children about the picture, printed in a "Did you know?" box.</summary>
    public string? Fact { get; set; }

    public const int MaxNameLength = 80;
    public const int MaxFactLength = 300;

    /// <summary>True when the brand's heroes are drawn on this page (see <see cref="HeroPresence"/>). A page
    /// without them shows only the theme, with no people.</summary>
    public bool WithHeroes { get; set; } = true;

    /// <summary>The page's words (story books). Empty for colouring pages.</summary>
    public string Text { get; set; } = "";

    /// <summary>Where a story page's words sit on its picture: <see cref="StoryRules.Top"/> or
    /// <see cref="StoryRules.Bottom"/>. Null for colouring pages.</summary>
    public string? TextPlacement { get; set; }

    /// <summary>In a story collection, the story this page belongs to (its <see cref="StoryPart.Number"/>). Null for
    /// other books.</summary>
    public int? StoryNumber { get; set; }

    public Guid? ImageAssetId { get; set; }
    public Asset? Image { get; set; }

    /// <summary>A locked page is kept as it is when the book is regenerated.</summary>
    public bool Locked { get; set; }

    /// <summary>How many times the owner had this page redrawn. At most the owner's limit, never more than <see cref="MaxRedos"/>.
    /// Automatic redraws after a failed check are counted in <see cref="AutoRedoCount"/> instead.</summary>
    public int RedoCount { get; set; }

    /// <summary>How many times the app redrew this page by itself after a failed check. These don't use up the owner's
    /// redraws; they are capped at <see cref="MaxAutoRedos"/>.</summary>
    public int AutoRedoCount { get; set; }

    /// <summary>The owner's note for the next redraw, such as "make the elephant smaller".</summary>
    public string? RedoNote { get; set; }

    /// <summary>Set when the owner asked for this page to be redrawn and it hasn't been yet.</summary>
    public bool RedoRequested { get; set; }

    /// <summary>A new description of what the page shows, from the owner, used by the next redraw.
    /// The subject only changes on the new version, so old versions keep matching their drawings.</summary>
    public string? RedoSubject { get; set; }

    /// <summary>Results of the automatic checks.</summary>
    public List<PageCheck> Checks { get; set; } = [];

    /// <summary>The hard ceiling on redraws per page (CLAUDE.md, hard rule 2). Settings can lower it, never raise it.</summary>
    public const int MaxRedos = 3;

    /// <summary>True when any automatic check failed.</summary>
    public bool Flagged => Checks.Any(c => c.Failed);

    /// <summary>True when the page isn't locked and has redraws left under <paramref name="maxRedos"/>
    /// (the Settings value, which is capped at <see cref="MaxRedos"/>).</summary>
    public bool CanRedo(int maxRedos) => !Locked && RedoCount < Math.Clamp(maxRedos, 0, MaxRedos);

    /// <summary>The most automatic redraws of one page after failed checks, on top of the owner's own redraws.</summary>
    public const int MaxAutoRedos = 1;

    /// <summary>True when the app may redraw this page by itself after a failed check: it isn't locked, it has had
    /// fewer than <see cref="MaxAutoRedos"/> automatic redraws, and the owner allows redraws at all
    /// (<paramref name="maxRedos"/> above 0). It never uses up the owner's redraws.</summary>
    public bool CanAutoRedo(int maxRedos) => !Locked && maxRedos > 0 && AutoRedoCount < MaxAutoRedos;

    /// <summary>The app's own children's-safety check found something on this page.</summary>
    public bool SafetyFailed => Checks.Any(c => c is { Name: "Safe subject", Failed: true });

    /// <summary>The picture on this page failed its check for a reason that may be unsafe for children, and nobody can
    /// accept that: it must be redrawn or replaced before the page can be approved (hard rule 5).</summary>
    public bool PictureUnsafe => Checks.Any(c => c.Failed && c.MayBeUnsafePicture);

    /// <summary>The page can't be approved at Gate 2 as it is: its words or its picture failed a children's-safety check.</summary>
    public bool BlocksApproval => SafetyFailed || PictureUnsafe;

    /// <summary>The AI has judged the picture that is on the page now. Checking it again would cost money and could
    /// undo the owner's "accept anyway", so only a new picture is checked.</summary>
    public bool PictureChecked => ImageAssetId is not null && Checks.Any(c => c.Name == PageCheck.Vision && (c.Overridden || !c.Unanswered));

    public Page Copy() => new()
    {
        Number = Number,
        Subject = Subject,
        Name = Name,
        Fact = Fact,
        Text = Text,
        TextPlacement = TextPlacement,
        StoryNumber = StoryNumber,
        ImageAssetId = ImageAssetId,
        Locked = Locked,
        RedoCount = RedoCount,
        AutoRedoCount = AutoRedoCount,
        RedoNote = RedoNote,
        RedoRequested = RedoRequested,
        RedoSubject = RedoSubject,
        WithHeroes = WithHeroes,
        Checks = Checks.Select(c => c with { }).ToList(),
    };
}

/// <summary>The kinds of fault a picture can have, so a redraw can say what to correct (Phase 25).</summary>
public static class PictureIssues
{
    public const string Character = "character";
    public const string Scene = "scene";
    public const string Anatomy = "anatomy";
    public const string Text = "text";
    public const string WordsArea = "words-area";
    public const string Style = "style";
    public const string Panels = "panels";
    public const string Safety = "safety";

    /// <summary>True when a failed picture check found a safety fault, or didn't say which faults it found (so it may
    /// have found one).</summary>
    public static bool MayBeUnsafe(IReadOnlyCollection<string>? issues) => issues is not { Count: > 0 } || issues.Contains(Safety);

    /// <summary>The same, for kinds kept with commas between them (<see cref="Asset.CheckIssues"/>).</summary>
    public static bool MayBeUnsafe(string? issues) =>
        MayBeUnsafe((issues ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    /// <summary>Black-and-white pages only: grey shading, colour, or shapes that are not closed.</summary>
    public const string LineArt = "line-art";

    /// <summary>A character's reference picture: the background isn't plain white.</summary>
    public const string Background = "background";

    /// <summary>For a character's reference picture.</summary>
    public static readonly IReadOnlyList<string> ForCharacterSheet = [Character, Anatomy, Background, Text, Safety];

    /// <summary>For colour pictures of stories and comics.</summary>
    public static readonly IReadOnlyList<string> All = [Character, Scene, Anatomy, Text, WordsArea, Style, Panels, Safety];

    /// <summary>For colouring pages, step sheets and activity drawings.</summary>
    public static readonly IReadOnlyList<string> ForLineArt = [Character, Scene, Anatomy, Text, LineArt, Panels, Safety];

    /// <summary>For the coloured picture of a "colouring with example" page.</summary>
    public static readonly IReadOnlyList<string> ForColourExample = [Character, Scene, Anatomy, Text, Style, Safety];
}

/// <summary>The result of one automatic check on a page.</summary>
public sealed record PageCheck
{
    /// <summary>The detail of a picture check that got no answer from the AI. The owner looks at the page; it is not
    /// redrawn, because nothing is known to be wrong with it.</summary>
    public const string NoAnswer = "The AI gave no answer about this picture. Please look at it yourself.";

    [System.Text.Json.Serialization.JsonIgnore]
    public bool Unanswered => !Passed && Detail == NoAnswer;

    public string Name { get; set; } = "";
    public bool Passed { get; set; }
    public string? Detail { get; set; }

    /// <summary>The owner accepted a failed check at Gate 2 (logged as a HumanEdit). A redraw makes fresh checks,
    /// so an override never carries over to a new drawing.</summary>
    public bool Overridden { get; set; }

    public string? OverrideNote { get; set; }

    /// <summary>The kinds of fault the AI's picture check named: some of <see cref="PictureIssues.All"/>. Null for other
    /// checks and for pictures checked before Phase 25.</summary>
    public List<string>? Issues { get; set; }

    /// <summary>Children's-safety findings can never be accepted by an override (hard rule 5): the app's own safety
    /// check, the heroes check, and a picture check that may have found a safety fault. A failed picture check is only
    /// known to be safe when the AI named its faults and none of them is <see cref="PictureIssues.Safety"/>. A picture
    /// check the AI didn't answer found nothing, so the owner may look at the page and keep it.</summary>
    public bool CanOverride => !Passed && Name is not ("Safe subject" or "The brand's heroes") && !MayBeUnsafePicture;

    /// <summary>A failed picture check that found, or may have found, something unsafe for children.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool MayBeUnsafePicture => Name == Vision && !Passed && !Unanswered && PictureIssues.MayBeUnsafe(Issues);

    /// <summary>Failed and not accepted by the owner.</summary>
    public bool Failed => !Passed && !Overridden;

    /// <summary>The name of the AI's check of a picture. A new picture starts without it.</summary>
    public const string Vision = "Vision check";

    /// <summary>The mark of a page whose picture the drawing service refused to draw. The page has no picture yet.</summary>
    public const string Refused = "Refused by the drawing service";

    /// <summary>Fresh results that keep the owner's "accept anyway": only for the same check with the same finding,
    /// and never for a safety check.</summary>
    public static List<PageCheck> KeepAccepted(IEnumerable<PageCheck> before, IEnumerable<PageCheck> fresh)
    {
        var accepted = before.Where(c => c.Overridden).ToList();
        return [.. fresh.Select(c => c.CanOverride && accepted.FirstOrDefault(a => a.Name == c.Name && a.Detail == c.Detail) is { } old
            ? c with { Overridden = true, OverrideNote = old.OverrideNote }
            : c with { Overridden = false, OverrideNote = null })];
    }
}
