using BookStudio.Core.Kids;
using BookStudio.Infrastructure.Kids;

namespace BookStudio.Web.Kids;

/// <summary>The games in the kids' app. Their pictures are pages of books that are in the app.</summary>
public static class GameApi
{
    public static void MapKidsGames(this IEndpointRouteBuilder api)
    {
        var games = api.MapGroup("").ForNewEnoughApps();
        games.MapGet("/activities", async (HttpContext http, GameService service, CancellationToken cancellationToken) =>
            LibraryApi.Answer(http, new { Games = (await service.PlayableAsync(cancellationToken)).Select(Card) }));
        games.MapGet("/activities/{id:guid}", OneAsync);
    }

    private static string Word(GameKind kind) => kind.ToString().ToLowerInvariant();

    private static object Card(PlayableGame g) => new
    {
        g.Game.Id, Kind = Word(g.Game.Kind), g.Copy.Name, g.Copy.Language, g.Copy.AgeFrom, g.Copy.AgeTo, Books = g.Copy.Setup.Pictures().Select(p => p.Title).Distinct(), Picture = g.Copy.Setup.Pictures().FirstOrDefault() is { } first ? g.Pages[first].Picture.Small : null,
    };

    private static async Task<IResult> OneAsync(Guid id, HttpContext http, GameService service, CancellationToken cancellationToken)
    {
        var all = await service.PlayableAsync(cancellationToken);
        if (all.FirstOrDefault(g => g.Game.Id == id) is not { } game)
        {
            return KidsApi.Problem(StatusCodes.Status404NotFound, "gone", "This game isn't in the app any more.");
        }

        var setup = game.Copy.Setup;
        KidsPicture? Picture(GamePicture? picture) => picture is null ? null : game.Pages[picture].Picture;
        return LibraryApi.Answer(http, new
        {
            game.Game.Id, Kind = Word(game.Game.Kind), game.Copy.Name, game.Copy.Language, game.Copy.AgeFrom, game.Copy.AgeTo, setup.Across, setup.Level, setup.Rounds, Picture = Picture(setup.Picture),
            Things = setup.Things.Select(t => new { t.Word, Picture = Picture(t.Picture), t.Place }), Questions = setup.Questions.Select(q => new { q.Text, q.Answers, Picture = Picture(q.Picture) }), setup.Places,
            Spots = game.Game.Kind == GameKind.Hidden ? GameService.HiddenIn(game.Pages[setup.Picture!]).Select(s => new { s.X, s.Y, s.R, s.Label }) : [],
            Games = setup.Games.Select(g => Card(all.First(a => a.Game.Id == g))),
        });
    }
}
