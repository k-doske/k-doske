using KDoske.Content;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace KDoske.Pages.Problems;

public class DetailsModel : PageModel
{
    public Problem Problem { get; private set; } = null!;

    public IActionResult OnGet(string slug)
    {
        if (KDoske.Content.Problems.Find(slug) is not { } problem) return NotFound();
        Problem = problem;
        return Page();
    }
}
