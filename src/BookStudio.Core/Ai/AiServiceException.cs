namespace BookStudio.Core.Ai;

/// <summary>The AI service could not do a call: it refused it (for example a wrong model name, a key without
/// access to a model, or an organisation that isn't verified), timed out, or couldn't be reached. The message
/// is the provider's own explanation in plain words, and never contains the key. Nothing was charged.</summary>
/// <param name="transient">True when the error is short-lived (the service was busy, answered with a server error,
/// timed out or couldn't be reached), so the same call may work if tried again a little later.</param>
public sealed class AiServiceException(string message, Exception? inner = null, bool transient = false)
    : InvalidOperationException(message, inner)
{
    /// <summary>True for short-lived errors that are worth trying again; false for refusals that need a fix.</summary>
    public bool Transient { get; } = transient;
}
