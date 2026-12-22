using System.Text.Json.Nodes;
using BookStudio.Core.Ai;
using BookStudio.Core.Books;
using BookStudio.Core.Common;
using BookStudio.Core.Money;
using BookStudio.Core.Prompts;
using BookStudio.Infrastructure.Ai;
using BookStudio.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BookStudio.Infrastructure.Prompts;

/// <summary>
/// "Try it" in Settings → AI prompts: runs one prompt (saved or not yet saved) with its sample fill-ins, through
/// <see cref="AiGateway"/> like every paid call (spending guard, cost row with no book), and reports the filled-in
/// prompt, the answer, whether it has the expected shape, and the cost. It never touches a book.
/// </summary>
public sealed class PromptTrial(AiGateway ai, BookStudioDbContext db, IFileStore files)
{
    public const int PictureWidth = 1024;
    public const int PictureHeight = 1536;

    /// <summary>Prompts that are only a piece of another prompt (such as the automatic redraw note) can't be tried
    /// on their own.</summary>
    public static bool CanTry(PromptTemplate template) => template.OutputFormat switch
    {
        PromptOutputFormats.Json or PromptOutputFormats.Image or PromptOutputFormats.Vision => true,
        PromptOutputFormats.Text => template.Key == "ai.test-text",
        _ => false,
    };

    /// <summary>The prompt's sample fill-ins, with an empty value for any fill-in the samples don't cover.</summary>
    public static Dictionary<string, string> Samples(PromptTemplate template)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(template.SampleValues) && JsonNode.Parse(template.SampleValues) is JsonObject samples)
        {
            foreach (var (name, value) in samples)
            {
                values[name] = value is JsonValue v && v.TryGetValue<string>(out var s) ? s : value?.ToJsonString() ?? "";
            }
        }

        foreach (var name in PromptTemplate.Placeholders(template.Text + " " + template.SystemText))
        {
            values.TryAdd(name, "");
        }

        return values;
    }

    /// <summary>The most this try could cost, in rupees, shown before the owner confirms.</summary>
    public async Task<decimal> EstimateInrAsync(PromptTemplate template, CancellationToken cancellationToken = default)
    {
        var values = Samples(template);
        return template.OutputFormat switch
        {
            PromptOutputFormats.Image => ai.EstimateInr(PictureRequest(template, values)),
            PromptOutputFormats.Vision => ai.EstimateInr(new VisionRequest(template.Key, template.Render(values), await SamplePictureAsync(template, cancellationToken) ?? [])),
            _ => ai.EstimateInr(TextRequestFor(template, values)),
        };
    }

    public async Task<PromptTrialResult> RunAsync(PromptTemplate template, CancellationToken cancellationToken = default)
    {
        if (!CanTry(template))
        {
            throw new InvalidOperationException("This prompt is part of another prompt, so it can't be tried on its own.");
        }

        var values = Samples(template);
        var filled = template.Render(values);
        const string purpose = "prompt test";
        try
        {
            switch (template.OutputFormat)
            {
                case PromptOutputFormats.Image:
                {
                    var result = await ai.ImageAsync(null, $"{purpose}: {template.Key}", PictureRequest(template, values), cancellationToken);
                    var path = $"prompt-tests/{Guid.CreateVersion7():N}.png";
                    await files.SaveAsync(path, result.Png, cancellationToken);
                    return new PromptTrialResult(filled, null, [], ai.ToInr(result.Usage.CostUsd)) { PicturePath = path };
                }

                case PromptOutputFormats.Vision:
                {
                    var picture = await SamplePictureAsync(template, cancellationToken)
                        ?? throw new InvalidOperationException("There is no picture to check yet. Make a book first, then try this check.");
                    var result = await ai.VisionAsync(null, $"{purpose}: {template.Key}", new VisionRequest(template.Key, filled, picture), cancellationToken);
                    return new PromptTrialResult(filled, (result.Passed ? "Passed. " : "Failed. ") + result.Notes, [], ai.ToInr(result.Usage.CostUsd));
                }

                default:
                {
                    var request = TextRequestFor(template, values);
                    var result = await ai.TextAsync(null, $"{purpose}: {template.Key}", request, cancellationToken);
                    return new PromptTrialResult(filled, result.Text, PromptLibrary.Validate(template, result.Text), ai.ToInr(result.Usage.CostUsd))
                    {
                        System = request.System,
                    };
                }
            }
        }
        catch (SpendLimitException ex)
        {
            throw new InvalidOperationException(ex.Message);
        }
        catch (AiServiceException ex)
        {
            throw new InvalidOperationException("The try didn't work: " + ex.Message, ex);
        }
    }

    private static TextRequest TextRequestFor(PromptTemplate template, Dictionary<string, string> values) =>
        new(template.Key, template.Render(values), values,
            Json: template.OutputFormat == PromptOutputFormats.Json,
            MaxOutputTokens: template.MaxOutputTokens ?? (template.OutputFormat == PromptOutputFormats.Json ? BookStudio.Infrastructure.Ai.AiGateway.DefaultJsonTokens : 200),
            System: template.RenderSystem(values),
            Temperature: template.Temperature);

    private static ImageRequest PictureRequest(PromptTemplate template, Dictionary<string, string> values) =>
        new(template.Key, template.Render(values).Trim(), PictureWidth, PictureHeight, ImageQuality.Medium);

    /// <summary>The newest picture of the kind the check looks at: a cover picture for cover checks, otherwise a
    /// page drawing. Null when the app has made none yet.</summary>
    private async Task<byte[]?> SamplePictureAsync(PromptTemplate template, CancellationToken cancellationToken)
    {
        var kind = template.Key.StartsWith("character.", StringComparison.Ordinal) ? AssetKind.CharacterReference
            : template.Key.Contains("cover", StringComparison.OrdinalIgnoreCase) ? AssetKind.Cover : AssetKind.LineArt;
        var paths = await db.Assets.AsNoTracking().Where(a => a.Kind == kind).OrderByDescending(a => a.CreatedAt)
            .Select(a => a.FilePath).Take(5).ToListAsync(cancellationToken);
        foreach (var path in paths.Where(files.Exists))
        {
            return await files.ReadAsync(path, cancellationToken);
        }

        return null;
    }
}

/// <summary>What one try showed: the filled-in prompt, the answer (or check result), any problems with its shape,
/// and what it cost in rupees.</summary>
public sealed record PromptTrialResult(string Prompt, string? Answer, IReadOnlyList<string> Problems, decimal CostInr)
{
    /// <summary>The filled-in system part, when the prompt has one.</summary>
    public string? System { get; init; }

    /// <summary>Where the picture is in the file store, for picture prompts.</summary>
    public string? PicturePath { get; init; }
}
