using KDoske.Data;
using KDoske.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace KDoske.Pages;

public record TipView(int Id, string ProblemSlug, string Text, string? Nick, bool Mine, bool Reported);

public class TipsModel(AppDb db, Clock clock) : PageModel
{
    public const int ReportsToHide = 3;
    public string? Topic { get; private set; }
    public string? FormTopic { get; private set; }
    public List<TipView> Tips { get; private set; } = [];
    public string? Error { get; private set; }
    public string? Text { get; private set; }
    public bool NeedsHelp { get; private set; }
    [TempData] public string? Message { get; set; }

    public async Task OnGetAsync(string? topic)
    {
        Topic = KDoske.Content.Problems.Find(topic)?.Slug;
        var me = User.UserId() ?? 0;
        Tips = await db.Tips.Where(t => !t.Hidden && (Topic == null || t.ProblemSlug == Topic))
            .OrderByDescending(t => t.CreatedAt).Take(60)
            .Select(t => new TipView(t.Id, t.ProblemSlug, t.Text, t.Anonymous ? null : t.User!.Nick,
                t.UserId == me, t.Reports.Any(r => r.UserId == me)))
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostAddAsync(string? topic, string? text, bool anonymous, bool agree)
    {
        if (User.UserId() is not { } me) return Challenge();
        Text = text?.Trim() ?? "";
        FormTopic = KDoske.Content.Problems.Find(topic)?.Slug;
        var dayAgo = clock.Now.AddDays(-1);
        if (FormTopic is null) Error = "Выбери тему.";
        else if (Text.Length is < 20 or > 600) Error = "Напиши от 20 до 600 знаков.";
        else if (!agree) Error = "Подтверди, что в тексте нет чужих имён и фамилий.";
        else if (await db.Tips.CountAsync(t => t.UserId == me && t.CreatedAt > dayAgo) >= 5) Error = "Можно публиковать до 5 советов в день.";
        else switch (TipFilter.Check(Text))
        {
            case TipVerdict.NeedsHelp: NeedsHelp = true; break;
            case TipVerdict.Contacts: Error = "Убери телефоны, почту и ссылки: здесь их публиковать нельзя."; break;
            case TipVerdict.FullName: Error = "Похоже, в тексте есть имя или фамилия. Напиши «одноклассник», «подруга» или «учитель»."; break;
        }
        if (Error is not null || NeedsHelp) { await OnGetAsync(null); return Page(); }

        db.Tips.Add(new Tip { UserId = me, ProblemSlug = FormTopic!, Text = Text, Anonymous = anonymous, CreatedAt = clock.Now });
        await db.SaveChangesAsync();
        Message = "Спасибо! Совет опубликован.";
        return RedirectToPage(new { topic = FormTopic });
    }

    public async Task<IActionResult> OnPostReportAsync(int id)
    {
        if (User.UserId() is not { } me) return Challenge();
        var tip = await db.Tips.Include(t => t.Reports).FirstOrDefaultAsync(t => t.Id == id && !t.Hidden);
        if (tip is null || tip.UserId == me) return NotFound();
        if (tip.Reports.All(r => r.UserId != me))
        {
            tip.Reports.Add(new TipReport { UserId = me, CreatedAt = clock.Now });
            if (tip.Reports.Count >= ReportsToHide && !tip.Approved) tip.Hidden = true;
            try { await db.SaveChangesAsync(); } catch (DbUpdateException) { /* повторная жалоба из второго окна */ }
        }
        Message = "Спасибо, жалоба отправлена.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        if (User.UserId() is not { } me) return Challenge();
        await db.Tips.Where(t => t.Id == id && t.UserId == me).ExecuteDeleteAsync();
        Message = "Совет удалён.";
        return RedirectToPage();
    }
}
