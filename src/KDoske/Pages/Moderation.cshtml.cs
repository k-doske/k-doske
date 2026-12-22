using KDoske.Data;
using KDoske.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace KDoske.Pages;

public class ModerationModel(AppDb db, AccountService accounts) : PageModel
{
    public List<Tip> Tips { get; private set; } = [];

    public override void OnPageHandlerExecuting(PageHandlerExecutingContext context)
    {
        if (!accounts.IsModerator(User)) context.Result = NotFound();
    }

    public async Task OnGetAsync() => Tips = await db.Tips.Include(t => t.User).Include(t => t.Reports)
        .Where(t => t.Hidden || (!t.Approved && t.Reports.Count > 0)).OrderByDescending(t => t.Reports.Count).ToListAsync();

    public async Task<IActionResult> OnPostKeepAsync(int id)
    {
        await db.Tips.Where(t => t.Id == id).ExecuteUpdateAsync(s => s.SetProperty(t => t.Approved, true).SetProperty(t => t.Hidden, false));
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostRemoveAsync(int id)
    {
        await db.Tips.Where(t => t.Id == id).ExecuteDeleteAsync();
        return RedirectToPage();
    }
}
