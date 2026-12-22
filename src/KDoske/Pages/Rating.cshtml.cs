using KDoske.Games;
using KDoske.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace KDoske.Pages;

public class RatingModel(GameService games, GameCatalog catalog) : PageModel
{
    public string? Game { get; private set; }
    public List<RatingRow> Rows { get; private set; } = [];

    public async Task OnGetAsync(string? game)
    {
        Game = catalog.Find(game ?? "")?.Kind;
        Rows = await games.Rating(Game);
    }
}
