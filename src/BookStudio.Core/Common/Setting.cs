namespace BookStudio.Core.Common;

/// <summary>A value the owner can change from Settings, such as a spending limit.
/// Defaults come from configuration; a row here overrides them.</summary>
public sealed class Setting
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public enum AlertLevel
{
    Info,
    Warning,
    Stop,
}

/// <summary>A message for the owner shown on the Today screen, such as "monthly AI limit reached".</summary>
public sealed class Alert
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public AlertLevel Level { get; set; }
    public string Message { get; set; } = "";
    public Guid? BookId { get; set; }
    public DateTimeOffset At { get; set; } = DateTimeOffset.UtcNow;
    public bool Dismissed { get; set; }

    /// <summary>Whether it was handed to the owner's phone and computer (<see cref="PushDevice"/>).</summary>
    public bool Pushed { get; set; }
}
