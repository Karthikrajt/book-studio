using BookStudio.Core.Ai;

namespace BookStudio.Infrastructure.Ai.Fake;

/// <summary>A stand-in vision model that passes every image. The pixel checks in code still run.</summary>
public sealed class FakeVisionModel(decimal costUsd = 0m) : IVisionModel
{
    public string Provider => "fake";
    public string Model => "fake-vision";

    public decimal EstimateCostUsd(VisionRequest request) => costUsd;

    public Task<VisionResult> ReviewAsync(VisionRequest request, CancellationToken cancellationToken = default) =>
        Task.FromResult(new VisionResult(true, "Fake vision check: not really looked at.", Model, new AiUsage(0, 0, 0, costUsd)));
}
