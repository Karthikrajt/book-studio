using BookStudio.Infrastructure.Identity;
using BookStudio.Infrastructure.Imaging;
using Microsoft.Extensions.Logging;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace BookStudio.Infrastructure.Publishing;

/// <summary>One step of the test upload.</summary>
/// <param name="Problem">What went wrong, or null when the step worked.</param>
public sealed record GumroadTestStep(string Name, string? Problem);

/// <summary>What the last test upload did.</summary>
/// <param name="Holds">The names of what Gumroad keeps for a product, for comparing with what the app expects.</param>
public sealed record GumroadTestReport(DateTimeOffset At, List<GumroadTestStep> Steps, string? Holds)
{
    public bool Passed => Steps.Count > 0 && Steps.All(s => s.Problem is null);
}

/// <summary>Tries every upload call with a tiny test product before any book depends on them. The product is never put
/// on sale and is deleted at the end, also when a step fails.</summary>
public sealed class GumroadUploadTest(GumroadConnection connection, GumroadClient gumroad, Admins admins, TimeProvider clock, ILogger<GumroadUploadTest> logger)
{
    public const string ProductName = "Book Studio test (safe to delete)";

    /// <summary>Runs the test. The report is saved and shown in Settings.</summary>
    public async Task<GumroadTestReport> RunAsync(string userId, CancellationToken cancellationToken = default)
    {
        if (!await admins.IsAdminAsync(userId, cancellationToken))
        {
            throw new InvalidOperationException(GumroadConnection.OnlyOwner);
        }

        if (await connection.TokenAsync(cancellationToken) is null)
        {
            throw new InvalidOperationException("Save your Gumroad token first.");
        }

        var steps = new List<GumroadTestStep>();
        string? productId = null;
        string? fileUrl = null;
        string? holds = null;

        // A step runs only when everything before it worked.
        async Task StepAsync(string name, Func<Task> work)
        {
            if (steps.Any(s => s.Problem is not null))
            {
                return;
            }

            try
            {
                await work();
                steps.Add(new(name, null));
            }
            catch (Exception ex) when (GumroadConnection.IsStoreProblem(ex))
            {
                logger.LogWarning("Gumroad test, {Step}: {Reason}", name, ex.Message);
                steps.Add(new(name, GumroadConnection.Plain(ex)));
            }
        }

        await StepAsync("Make a draft product", async () => productId = await gumroad.CreateAsync(ProductName, "A test by Book Studio.", 5m, ["test"], cancellationToken));
        await StepAsync("Upload a PDF", async () => fileUrl = await gumroad.UploadFileAsync("book-studio-test.pdf", Pdf(), cancellationToken));
        await StepAsync("Add the PDF to the product", () => gumroad.SetFilesAsync(productId!, [(fileUrl!, "book-studio-test")], cancellationToken));
        await StepAsync("Add a cover picture", () => gumroad.AddCoverAsync(productId!, "test-cover.png", Picture(1280, 720), cancellationToken));
        await StepAsync("Add the small square picture", () => gumroad.SetThumbnailAsync(productId!, "test-square.png", Picture(600, 600), cancellationToken));
        await StepAsync("Read the product back", async () =>
        {
            var product = await gumroad.GetAsync(productId!, cancellationToken);
            holds = GumroadClient.Fields(product);
            if (product["published"] is { } published && published.ToString() == "true")
            {
                throw new InvalidOperationException("The test product was on sale. It should have been a draft.");
            }
        });

        if (productId is not null)
        {
            // Runs whatever happened above, and also when the page was closed meanwhile.
            try
            {
                await gumroad.DeleteAsync(productId, CancellationToken.None);
                steps.Add(new("Delete the test product", null));
            }
            catch (Exception ex) when (GumroadConnection.IsStoreProblem(ex))
            {
                logger.LogWarning("Gumroad test, delete: {Reason}", ex.Message);
                steps.Add(new("Delete the test product", $"{GumroadConnection.Plain(ex)} Delete \"{ProductName}\" yourself in Gumroad → Products."));
            }
        }

        var report = new GumroadTestReport(clock.GetUtcNow(), steps, holds);
        await connection.SaveTestAsync(report, CancellationToken.None);
        return report;
    }

    private static byte[] Pdf()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        return Document.Create(d => d.Page(p => p.Content().Text("Book Studio test"))).GeneratePdf();
    }

    private static byte[] Picture(int width, int height)
    {
        var pixels = new byte[width * height * 3];
        for (var i = 0; i < pixels.Length; i += 3)
        {
            (pixels[i], pixels[i + 1], pixels[i + 2]) = (0x4F, 0x3B, 0xD1);
        }

        return PngWriter.WriteRgb(width, height, pixels, 72);
    }
}
