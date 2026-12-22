using System.Text.Json;
using KDoske.Content;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace KDoske.Pages.Stories;

public class PlayModel : PageModel
{
    public Story Story { get; private set; } = null!;
    public string Json { get; private set; } = "";

    public IActionResult OnGet(string id)
    {
        if (KDoske.Content.Stories.Find(id) is not { } story) return NotFound();
        Story = story;
        // Обычный JsonSerializer экранирует «<», поэтому текст безопасно вставить в страницу.
        Json = JsonSerializer.Serialize(new { story.Scenes, story.Endings }, JsonSerializerOptions.Web);
        return Page();
    }
}
