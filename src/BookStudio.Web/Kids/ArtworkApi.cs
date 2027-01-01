using BookStudio.Core.Kids;
using BookStudio.Infrastructure.Kids;
using Microsoft.AspNetCore.Mvc;

namespace BookStudio.Web.Kids;

/// <summary>A child's own pictures on the phones of one account. A picture of somebody else answers like one that doesn't exist.</summary>
public static class ArtworkApi
{
    private const int MostBytes = 4 * 1024 * 1024;

    /// <summary>The steps and the small picture come as base64. Kind: "colouring" with a book and a page, or "free".</summary>
    public sealed record SaveRequest(int BasedOn, Guid? Book, int? Page, string? Name, bool Finished, bool Favourite, byte[]? Steps, byte[]? Thumb);

    public static void MapKidsArtworks(this IEndpointRouteBuilder api)
    {
        var mine = api.MapGroup("/artworks").NeedsAccount();
        mine.MapGet("", async (HttpContext http, ArtworkService works, CancellationToken ct) => Results.Ok(new { Artworks = (await works.ListAsync(http.Session().UserId, ct)).Select(Line) }));
        mine.MapPut("/{id:guid}", SaveAsync).WithMetadata(new RequestSizeLimitAttribute(MostBytes)).RequireRateLimiting(KidsApi.SaveLimit);
        mine.MapDelete("/{id:guid}", ThrowAwayAsync).RequireRateLimiting(KidsApi.SaveLimit);
        mine.MapGet("/{id:guid}/steps", (Guid id, HttpContext http, ArtworkService works, CancellationToken ct) => FileAsync(id, thumb: false, http, works, ct));
        mine.MapGet("/{id:guid}/thumb", (Guid id, HttpContext http, ArtworkService works, CancellationToken ct) => FileAsync(id, thumb: true, http, works, ct));
    }

    private static object Line(Artwork a) => new { a.Id, Book = a.TitleId, a.Page, a.Name, a.Finished, a.Favourite, a.Version, a.ChangedAt, a.DeletedAt };

    private static async Task<IResult> SaveAsync(Guid id, SaveRequest request, HttpContext http, ArtworkService works, CancellationToken cancellationToken)
    {
        if (request.Steps is null || request.Thumb is null || request.Book is null != request.Page is null || request.Page is < 1 or > 2000)
        {
            return Unreadable();
        }

        var (answer, now) = await works.SaveAsync(http.Session().UserId, new ArtworkToSave(id, request.BasedOn, request.Book, request.Page, request.Name ?? "", request.Finished, request.Favourite, request.Steps, request.Thumb), cancellationToken);
        return answer switch
        {
            ArtworkAnswer.Saved => Results.Ok(new { now!.Version }),
            ArtworkAnswer.Newer => Newer(now!),
            ArtworkAnswer.Full => KidsApi.Problem(StatusCodes.Status413PayloadTooLarge, "full", $"There is room for {ArtworkRules.MostPictures} pictures online. Put some into the bin to save new ones."),
            _ => Unreadable(),
        };
    }

    private static async Task<IResult> ThrowAwayAsync(Guid id, int basedOn, HttpContext http, ArtworkService works, CancellationToken cancellationToken) =>
        await works.ThrowAwayAsync(http.Session().UserId, id, basedOn, cancellationToken) switch
        {
            null => Gone(),
            { Done: true } gone => Results.Ok(new { gone.Now.Version }),
            { } stays => Newer(stays.Now),
        };

    private static async Task<IResult> FileAsync(Guid id, bool thumb, HttpContext http, ArtworkService works, CancellationToken cancellationToken) =>
        await works.FileAsync(http.Session().UserId, id, thumb, cancellationToken) is { } path
            ? Results.File(path, thumb ? "image/webp" : "application/octet-stream")
            : Gone();

    private static IResult Newer(Artwork now) => Results.Problem("Another phone changed this picture.", statusCode: StatusCodes.Status409Conflict,
        extensions: new Dictionary<string, object?> { ["code"] = "newer_version", ["current"] = new { now.Version, SavedAt = now.ChangedAt, now.Finished } });

    private static IResult Gone() => KidsApi.Problem(StatusCodes.Status404NotFound, "not_found", "There is no such picture.");

    private static IResult Unreadable() => KidsApi.Problem(StatusCodes.Status400BadRequest, "invalid", "This picture can't be read.");
}
