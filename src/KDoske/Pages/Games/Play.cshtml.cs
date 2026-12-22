using KDoske.Data;
using KDoske.Games;
using KDoske.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace KDoske.Pages.Games;

public class PlayModel(GameCatalog catalog, AppDb db) : PageModel
{
    public GameEngine Game { get; private set; } = null!;
    public int? Best { get; private set; }

    public async Task<IActionResult> OnGetAsync(string kind)
    {
        if (catalog.Find(kind) is not { } game) return NotFound();
        Game = game;
        if (User.UserId() is { } id)
            Best = await db.GameSessions.Where(g => g.UserId == id && g.Kind == kind && g.FinishedAt != null).MaxAsync(g => (int?)g.Score);
        return Page();
    }
}
