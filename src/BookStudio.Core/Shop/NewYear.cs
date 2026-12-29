namespace BookStudio.Core.Shop;

/// <summary>What the shop front shows at this moment.</summary>
public enum NewYearPhase
{
    Off,
    Countdown,
    Celebration,
}

/// <summary>The New Year countdown and celebration on the shop front (specs/051-new-year). Kept as JSON beside the store
/// settings. It only ever changes the look of the storefront: nothing here closes the shop or touches the admin portal.</summary>
public sealed class NewYearSettings
{
    /// <summary>Everyone the scene can show, by the short name the page knows.</summary>
    public static readonly IReadOnlyList<string> Everyone = ["brothers", "grandpa", "little", "grandma", "girl", "boy"];

    public bool Enabled { get; set; } = true;

    /// <summary>Only the team sees it, through the admin portal.</summary>
    public bool PreviewOnly { get; set; }

    /// <summary>The shop isn't open yet: visitors get the countdown, then the New Year's wish, and nothing else, until the owner takes this out.
    /// It holds whatever the other settings say, so no date and no switch can open the shop by accident. The team sees the whole shop.</summary>
    public bool OnlyCountdown { get; set; } = true;

    /// <summary>Clock times in <see cref="TimeZone"/>, as the owner types them.</summary>
    public DateTime Start { get; set; } = new(2026, 12, 28, 0, 0, 0);
    public DateTime Target { get; set; } = new(2027, 1, 1, 0, 0, 0);
    public string TimeZone { get; set; } = "Asia/Kolkata";
    public int CelebrationHours { get; set; } = 72;

    public string CountdownHeading { get; set; } = "New Year 2027 is coming!";
    public string Announcement { get; set; } = "New joy, new smiles and new stories are on the way. Let’s count down together!";
    public string Heading { get; set; } = "Happy New Year 2027!";
    public string Text { get; set; } = "Wishing you and your family joy, good health and lots of smiles!\nMay 2027 be full of happy stories and new adventures.";

    public List<string> Characters { get; set; } = [.. Everyone];
    public bool Fireworks { get; set; } = true;
    public bool Confetti { get; set; } = true;
    public bool BackgroundMoves { get; set; } = true;
    public bool CharactersMove { get; set; } = true;

    /// <summary>Takes every colour from the shop. Off: its own violet and gold.</summary>
    public bool MatchTheme { get; set; } = true;
    public bool OnComputers { get; set; } = true;
    public bool OnPhones { get; set; } = true;

    public DateTimeOffset StartsAt => At(Start);
    public DateTimeOffset TargetAt => At(Target);
    public DateTimeOffset EndsAt => TargetAt.AddHours(CelebrationHours);

    /// <summary>What visitors see at this moment.</summary>
    public NewYearPhase PhaseAt(DateTimeOffset now) =>
        !Enabled || PreviewOnly || now < StartsAt || now >= EndsAt ? NewYearPhase.Off : now < TargetAt ? NewYearPhase.Countdown : NewYearPhase.Celebration;

    /// <summary>What the page of the closed shop shows: the countdown, and from midnight on the wish.</summary>
    public NewYearPhase ClosedPhaseAt(DateTimeOffset now) => now < TargetAt ? NewYearPhase.Countdown : NewYearPhase.Celebration;

    /// <summary>Cleans what was typed, and says what is wrong with it.</summary>
    public void Check()
    {
        TimeZone = (TimeZone ?? "").Trim();
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(TimeZone, out _)) throw new ShopRuleException("Choose a time zone from the list.", "timeZone");
        if (Target.Year is < 2020 or > 2100 || Start.Year is < 2020 or > 2100) throw new ShopRuleException("Choose the date and time of the New Year.", "target");
        if (StartsAt >= TargetAt) throw new ShopRuleException("The countdown has to start before the New Year does.", "start");
        if (CelebrationHours is < 1 or > 720) throw new ShopRuleException("The celebration lasts 1 to 720 hours (30 days).", "celebrationHours");
        CountdownHeading = Words(CountdownHeading, 80, "countdownHeading", true);
        Heading = Words(Heading, 60, "heading", true);
        Announcement = Words(Announcement, 160, "announcement", false);
        Text = Words(Text, 240, "text", false);
        Characters = [.. Everyone.Where((Characters ?? []).Contains)];
    }

    /// <summary>The moment a clock in the chosen time zone shows this time.</summary>
    private DateTimeOffset At(DateTime clock)
    {
        clock = DateTime.SpecifyKind(clock, DateTimeKind.Unspecified);
        var zone = TimeZoneInfo.TryFindSystemTimeZoneById(TimeZone, out var found) ? found : TimeZoneInfo.Utc;
        return new DateTimeOffset(clock, zone.GetUtcOffset(clock)).ToUniversalTime();
    }

    private static string Words(string? text, int most, string field, bool needed)
    {
        text = (text ?? "").ReplaceLineEndings("\n").Trim();
        if (needed && text.Length == 0) throw new ShopRuleException("Please write something here.", field);
        return text.Length <= most ? text : throw new ShopRuleException($"This can have at most {most} letters.", field);
    }
}
