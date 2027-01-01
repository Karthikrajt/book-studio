namespace BookStudio.Core.Ai;

/// <summary>The AI service could not do a call: it refused it (for example a wrong model name, a key without
/// access to a model, or an organisation that isn't verified), timed out, or couldn't be reached. The message
/// is the provider's own explanation in plain words, and never contains the key. Nothing was charged,
/// except for a <paramref name="badAnswer"/> and perhaps for <see cref="TimedOutCalls"/>.</summary>
/// <param name="transient">True when the error is short-lived (the service was busy, answered with a server error,
/// timed out or couldn't be reached), so the same call may work if tried again a little later.</param>
/// <param name="badAnswer">True when the service answered (and charged) but the answer didn't have the expected
/// shape, even after one more try.</param>
public sealed class AiServiceException(string message, Exception? inner = null, bool transient = false, bool badAnswer = false)
    : InvalidOperationException(message, inner)
{
    /// <summary>True for short-lived errors that are worth trying again; false for refusals that need a fix.</summary>
    public bool Transient { get; } = transient;

    /// <summary>True when the calls were made and charged, but their answers couldn't be used.</summary>
    public bool BadAnswer { get; } = badAnswer;

    /// <summary>How many tries got no answer in time. The provider may have finished them and charged for them.</summary>
    public int TimedOutCalls { get; init; }

    /// <summary>What the service charged, in US dollars, for a call that gave nothing usable. 0 when it charged nothing.</summary>
    public decimal ChargedUsd { get; init; }

    /// <summary>The service's HTTP status, when it answered with an error.</summary>
    public int? Status { get; init; }

    /// <summary>True when the service can't follow the exact answer format that was sent with the call.</summary>
    public bool FormatRefused { get; init; }

    /// <summary>True when the service's safety filter refused what the request asks for (see <see cref="PictureRefusal"/>).
    /// The key and the settings are fine; the words of the request must change.</summary>
    public bool SafetyRefused { get; init; }
}
