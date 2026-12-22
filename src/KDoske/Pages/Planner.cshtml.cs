using KDoske.Data;
using KDoske.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace KDoske.Pages;

public class PlannerModel(AppDb db, Clock clock) : PageModel
{
    public DateOnly Today => clock.Today;
    public List<StudyTask> Tasks { get; private set; } = [];
    public List<IGrouping<DateOnly, StudyStep>> Days { get; private set; } = [];
    public bool Late { get; private set; }
    public string? Error { get; private set; }
    public string? Subject { get; private set; }
    public string? TaskTitle { get; private set; }
    private int UserId => User.UserId()!.Value;

    public async Task OnGetAsync()
    {
        Tasks = await db.StudyTasks.Include(t => t.Steps).Where(t => t.UserId == UserId && t.DueDate >= Today)
            .OrderBy(t => t.DueDate).ThenBy(t => t.Id).ToListAsync();
        var steps = Tasks.SelectMany(t => t.Steps).ToList();
        Late = steps.Any(s => s.Date < Today && !s.Done);
        Days = steps.Where(s => s.Date >= Today || !s.Done).OrderBy(s => s.Date).ThenBy(s => s.Id).GroupBy(s => s.Date).ToList();
    }

    public async Task<IActionResult> OnPostAddAsync(TaskKind kind, string? subject, string? title, DateOnly due, int minutes)
    {
        (Subject, TaskTitle) = (subject?.Trim(), title?.Trim());
        Error = string.IsNullOrEmpty(Subject) || string.IsNullOrEmpty(TaskTitle) ? "Напиши предмет и задание."
            : Subject.Length > 40 || TaskTitle.Length > 120 ? "Слишком длинный текст."
            : due < Today ? "Этот день уже прошёл. Выбери другой."
            : due > Today.AddDays(90) ? "Можно планировать не дальше чем на 90 дней."
            : minutes is < 30 or > 360 || !Enum.IsDefined(kind) ? "Выбери время из списка."
            : await db.StudyTasks.CountAsync(t => t.UserId == UserId && t.DueDate >= Today) >= 40 ? "Заданий уже 40. Удали лишние." : null;
        if (Error is not null) { await OnGetAsync(); return Page(); }

        db.StudyTasks.Add(new StudyTask
        {
            UserId = UserId, Kind = kind, Subject = Subject!, Title = TaskTitle!, DueDate = due, TotalMinutes = minutes,
            CreatedAt = clock.Now, Steps = Planner.Build(kind, minutes, Today, due, await Load())
        });
        await db.SaveChangesAsync();
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostToggleAsync(int id)
    {
        var step = await db.StudySteps.FirstOrDefaultAsync(s => s.Id == id && s.StudyTask!.UserId == UserId);
        if (step is null) return NotFound();
        step.Done = !step.Done;
        await db.SaveChangesAsync();
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        await db.StudyTasks.Where(t => t.Id == id && t.UserId == UserId).ExecuteDeleteAsync();
        return RedirectToPage();
    }

    /// <summary>Несделанное из прошлых дней снова раскладывается от сегодняшнего дня до срока.</summary>
    public async Task<IActionResult> OnPostReplanAsync()
    {
        var tasks = await db.StudyTasks.Include(t => t.Steps)
            .Where(t => t.UserId == UserId && t.DueDate >= Today && t.Steps.Any(s => !s.Done && s.Date < Today)).ToListAsync();
        var load = await Load();
        foreach (var task in tasks.OrderBy(t => t.DueDate))
        {
            var open = task.Steps.Where(s => !s.Done).ToList();
            foreach (var s in open)
            {
                if (load.ContainsKey(s.Date)) load[s.Date] -= s.Minutes;
                task.Steps.Remove(s);
            }
            var fresh = Planner.Build(task.Kind, open.Sum(s => s.Minutes), Today, task.DueDate, load);
            foreach (var s in fresh) load[s.Date] = load.GetValueOrDefault(s.Date) + s.Minutes;
            task.Steps.AddRange(fresh);
        }
        await db.SaveChangesAsync();
        return RedirectToPage();
    }

    private Task<Dictionary<DateOnly, int>> Load() =>
        db.StudySteps.Where(s => s.StudyTask!.UserId == UserId && s.Date >= Today && !s.Done)
            .GroupBy(s => s.Date).ToDictionaryAsync(g => g.Key, g => g.Sum(s => s.Minutes));
}
