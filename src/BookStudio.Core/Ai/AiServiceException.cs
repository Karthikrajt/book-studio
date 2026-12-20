namespace BookStudio.Core.Ai;

/// <summary>The AI service could not do a call: it refused it (for example a wrong model name, a key without
/// access to a model, or an organisation that isn't verified), timed out, or couldn't be reached. The message
/// is the provider's own explanation in plain words, and never contains the key. Nothing was charged.</summary>
public sealed class AiServiceException(string message, Exception? inner = null) : InvalidOperationException(message, inner);
