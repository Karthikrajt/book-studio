using BookStudio.Core.Ai;
using BookStudio.Infrastructure.Ai.Fake;

namespace BookStudio.Tests.Support;

/// <summary>The fake AI models, keeping every request so a test can read what was asked.</summary>
internal sealed class RecordingModels : IImageModel, IVisionModel, ITextModel
{
    private readonly FakeImageModel images = new();
    private readonly FakeVisionModel vision = new();
    private readonly FakeTextModel text = new();

    public string Provider => "fake";

    public string Model => "recording";

    public List<ImageRequest> Images { get; } = [];

    public List<VisionRequest> Checks { get; } = [];

    public List<TextRequest> Texts { get; } = [];

    public decimal EstimateCostUsd(ImageRequest request) => 0m;

    public decimal EstimateCostUsd(VisionRequest request) => 0m;

    public decimal EstimateCostUsd(TextRequest request) => 0m;

    public Task<ImageResult> GenerateAsync(ImageRequest request, CancellationToken cancellationToken = default)
    {
        Images.Add(request);
        return images.GenerateAsync(request, cancellationToken);
    }

    public Task<VisionResult> ReviewAsync(VisionRequest request, CancellationToken cancellationToken = default)
    {
        Checks.Add(request);
        return vision.ReviewAsync(request, cancellationToken);
    }

    public Task<TextResult> CompleteAsync(TextRequest request, CancellationToken cancellationToken = default)
    {
        Texts.Add(request);
        return text.CompleteAsync(request, cancellationToken);
    }
}
