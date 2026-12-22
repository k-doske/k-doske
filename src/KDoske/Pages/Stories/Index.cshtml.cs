using KDoske.Data;
using KDoske.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace KDoske.Pages.Stories;

public class IndexModel(AppDb db) : PageModel
{
    public Dictionary<string, int> Seen { get; private set; } = [];

    public async Task OnGetAsync()
    {
        if (User.UserId() is { } id)
            Seen = await db.StoryResults.Where(r => r.UserId == id).GroupBy(r => r.StoryId)
                .ToDictionaryAsync(g => g.Key, g => g.Count());
    }
}
