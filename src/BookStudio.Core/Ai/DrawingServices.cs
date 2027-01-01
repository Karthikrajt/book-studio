namespace BookStudio.Core.Ai;

/// <summary>Who draws a book's pictures (Phase 59). The choice is kept on the book, so all of its pictures, from the sample to
/// the cover, come from one service.</summary>
public static class DrawingServices
{
    /// <summary>Google's Nano Banana models, with the owner's Google AI Studio key. A book without this value is drawn by
    /// the AI service in Settings, as every book was before.</summary>
    public const string Google = "google";

    public const int MaxLength = 20;

    public static bool IsGoogle(string? service) => service == Google;

    /// <summary>The name shown to the owner.</summary>
    public static string Label(string? service) => IsGoogle(service) ? "Google Nano Banana" : "OpenAI";
}
