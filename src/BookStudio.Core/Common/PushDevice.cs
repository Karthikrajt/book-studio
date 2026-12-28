namespace BookStudio.Core.Common;

/// <summary>A phone or computer that asked for notifications (specs/049-notifications). Book Studio and the shop's admin
/// each keep their own list. The address and the two keys are made by the browser; only this device can read what is sent.</summary>
public sealed class PushDevice
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string UserId { get; set; } = "";
    public string Endpoint { get; set; } = "";
    public string PublicKey { get; set; } = "";
    public string AuthSecret { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
