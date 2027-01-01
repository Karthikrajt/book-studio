namespace BookStudio.Core.Kids;

/// <summary>What the kids' app knows about a grown-up's account. Name and email stay in the shop's users.</summary>
public sealed class KidsAccount
{
    public string UserId { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>When someone last said "I am 18 or older" while signing in. The year of birth itself is never sent.</summary>
    public DateTimeOffset AdultConfirmedAt { get; set; }

    /// <summary>Which privacy text was shown then.</summary>
    public string ConsentVersion { get; set; } = "";

    public string PreferencesJson { get; set; } = "{}";
}

/// <summary>One phone that is signed in. Its renewal key works once; only fingerprints of keys are kept.</summary>
public sealed class KidsSession
{
    public static readonly TimeSpan Unused = TimeSpan.FromDays(60), Longest = TimeSpan.FromDays(365), KeptAfterEnd = TimeSpan.FromDays(30);

    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string UserId { get; set; } = "";
    public string KeyHash { get; set; } = "";
    public string? OldKeyHash { get; set; }

    /// <summary>Goes up with every new pair of keys.</summary>
    public int Turn { get; set; } = 1;

    /// <summary>The phone has used the newest pair, so it surely arrived there.</summary>
    public bool TurnSeen { get; set; }

    /// <summary>Fingerprint of Google's statement that opened this session: each opens one only.</summary>
    public string StatementHash { get; set; } = "";

    public string DeviceName { get; set; } = "";
    public string Platform { get; set; } = "";
    public string AppVersion { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset LastUsedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public string? EndReason { get; set; }

    public bool IsOpenAt(DateTimeOffset now) => EndedAt is null && now - LastUsedAt < Unused && now - CreatedAt < Longest;
}
