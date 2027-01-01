using BookStudio.Core.Ai;
using BookStudio.Core.Money;
using BookStudio.Infrastructure.Colouring;
using BookStudio.Infrastructure.Prompts;

namespace BookStudio.Infrastructure.Ai;

/// <summary>One line of the AI service test: which kind of call, whether it worked, and the provider's own words if not.</summary>
public sealed record AiTestLine(string Name, string Model, bool Passed, string Detail);

/// <summary>Settings → AI service → Test: one tiny text call and one small picture from each
/// drawing service with a key, through the
/// <see cref="AiGateway"/> so the spending guards apply and each call that works writes its Cost row.</summary>
public sealed class AiServiceTester(AiGateway ai, PromptLibrary prompts)
{
    public async Task<List<AiTestLine>> RunAsync(CancellationToken cancellationToken = default)
    {
        var lines = new List<AiTestLine>();
        var empty = new Dictionary<string, string>();

        var text = await prompts.GetAsync("ai.test-text", cancellationToken);
        lines.Add(await TryAsync("Text", ai.TextModel, async () =>
        {
            var result = await ai.TextAsync(null, "AI service test", new TextRequest(text.Key, text.Render(empty), empty, Json: false, MaxOutputTokens: 20), cancellationToken);
            return $"Answered \"{Short(result.Text)}\" · ₹{ai.ToInr(result.Usage.CostUsd):0.00}";
        }));

        var picture = await prompts.GetAsync("ai.test-picture", cancellationToken);
        lines.Add(await TryAsync("Drawing", ai.ImageModel, async () =>
        {
            var result = await ai.ImageAsync(null, "AI service test", new ImageRequest(picture.Key, picture.Render(empty), ColouringGenerator.ImageWidth, ColouringGenerator.ImageHeight, ImageQuality.Low), cancellationToken);
            return $"Drew a {result.Png.Length / 1024} KB picture · ₹{ai.ToInr(result.Usage.CostUsd):0.00}";
        }));

        if (ai.OffersGoogle)
        {
            lines.Add(await TryAsync("Google drawing", ai.GoogleModel, async () =>
            {
                var result = await ai.ImageAsync(null, "AI service test", new ImageRequest(picture.Key, picture.Render(empty), 1024, 1024) { Service = DrawingServices.Google }, cancellationToken);
                return $"Drew a {result.Png.Length / 1024} KB picture · ₹{ai.ToInr(result.Usage.CostUsd):0.00}";
            }));
        }

        return lines;
    }

    private static async Task<AiTestLine> TryAsync(string name, string model, Func<Task<string>> call)
    {
        try
        {
            return new AiTestLine(name, model, true, await call());
        }
        catch (AiServiceException ex)
        {
            return new AiTestLine(name, model, false, ex.Message);
        }
        catch (SpendLimitException ex)
        {
            return new AiTestLine(name, model, false, ex.Message);
        }
    }

    private static string Short(string text) => text.Trim().Length <= 60 ? text.Trim() : text.Trim()[..60] + "…";
}
