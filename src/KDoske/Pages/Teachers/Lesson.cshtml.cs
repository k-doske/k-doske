using KDoske.Content;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace KDoske.Pages.Teachers;

public class LessonModel : PageModel
{
    public Problem Problem { get; private set; } = null!;

    public IActionResult OnGet(string slug)
    {
        if (KDoske.Content.Problems.Find(slug) is not { } problem) return NotFound();
        Problem = problem;
        return Page();
    }
}
