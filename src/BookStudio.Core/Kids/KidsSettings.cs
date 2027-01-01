namespace BookStudio.Core.Kids;

/// <summary>Whether the kids' app asks for an account.</summary>
public enum AccountRule
{
    /// <summary>A grown-up may sign in; nobody has to. The owner's choice of 2027-01-01.</summary>
    Optional,

    /// <summary>Nobody gets in without an account. Google doesn't allow this in a children's app.</summary>
    Required,

    /// <summary>Signing in isn't offered.</summary>
    Off,
}

/// <summary>What the owner can change in the kids' app without a new app. Every phone asks for it at the start.</summary>
public sealed class KidsSettings
{
    /// <summary>The screens that may show an ad at all. A story, a picture, a game and My creative world never do.</summary>
    public static readonly IReadOnlyList<string> AdPlaces = ["stories_list", "colouring_list"];

    public AccountRule AccountRule { get; set; } = AccountRule.Optional;

    /// <summary>Older apps are asked to update. Empty: every version may stay.</summary>
    public string MinAppVersion { get; set; } = "";

    /// <summary>Whether an app of this version has to be updated first. An app that doesn't say its version may stay.</summary>
    public bool IsTooOld(string? appVersion) =>
        Version.TryParse(MinAppVersion, out var least) && Version.TryParse(appVersion, out var has) && has < least;

    /// <summary>A story nobody has read aloud yet may be read by the phone's own voice, without a server and without cost.</summary>
    public bool PhoneVoice { get; set; } = true;

    public bool AdsOn { get; set; }
    public List<string> AdsIn { get; set; } = [];
    public int SecondsBetweenAds { get; set; } = 120;

    /// <summary>The owner's public number at AdMob, such as pub-1234567890123456. Empty: no account yet.</summary>
    public string AdPublisher { get; set; } = "";

    public static bool IsPublisher(string value) =>
        value.Length == 20 && value.StartsWith("pub-", StringComparison.Ordinal) && value[4..].All(char.IsAsciiDigit);

    /// <summary>What /app-ads.txt says: only Google may sell places in this app (the last part is Google's own mark). Null: nothing to say.</summary>
    public string? AppAds => IsPublisher(AdPublisher) ? $"google.com, {AdPublisher}, DIRECT, f08c47fec0942fa0\n" : null;

    /// <summary>The places that show an ad now: none while ads are off, and never one outside <see cref="AdPlaces"/>.</summary>
    public IReadOnlyList<string> AdPlacesNow => AdsOn ? [.. AdPlaces.Where(AdsIn.Contains)] : [];
}

/// <summary>A named JSON value of the kids' app.</summary>
public sealed class KidsSetting
{
    public string Key { get; set; } = "";
    public string Json { get; set; } = "{}";
    public DateTimeOffset UpdatedAt { get; set; }
    public string UpdatedBy { get; set; } = "";
}
