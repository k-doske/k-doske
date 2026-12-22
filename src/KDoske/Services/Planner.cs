using KDoske.Data;

namespace KDoske.Services;

/// <summary>Раскладывает подготовку по дням: каждая часть идёт в самый свободный день до срока.</summary>
public static class Planner
{
    public const int BlockMinutes = 30;
    public const int DayLimit = 120;

    /// <param name="load">Сколько минут уже занято в каждый день другими делами.</param>
    public static List<StudyStep> Build(TaskKind kind, int totalMinutes, DateOnly today, DateOnly due,
        IReadOnlyDictionary<DateOnly, int> load)
    {
        if (due < today) throw new ArgumentException("Срок уже прошёл", nameof(due));
        // Готовимся до дня сдачи. Если сдавать сегодня, остаётся только сегодня.
        var lastDay = due == today ? today : due.AddDays(-1);
        var days = Enumerable.Range(0, lastDay.DayNumber - today.DayNumber + 1).Select(today.AddDays).ToList();
        var busy = days.ToDictionary(d => d, d => load.GetValueOrDefault(d));

        var blocks = new List<int>();
        for (var left = totalMinutes; left > 0; left -= BlockMinutes) blocks.Add(Math.Min(left, BlockMinutes));

        var chosen = new List<(DateOnly Date, int Minutes)>();
        // Перед контрольной последний день оставляем на повторение.
        var hasReview = kind == TaskKind.Test && days.Count > 1 && blocks.Count > 1;
        if (hasReview)
        {
            chosen.Add((lastDay, blocks[^1]));
            busy[lastDay] += blocks[^1];
            blocks.RemoveAt(blocks.Count - 1);
        }
        var studyDays = hasReview ? days.Where(d => d != lastDay).ToList() : days;
        foreach (var minutes in blocks)
        {
            var day = studyDays.OrderBy(d => busy[d]).ThenBy(d => d).First();
            chosen.Add((day, minutes));
            busy[day] += minutes;
        }

        // Части одного дня склеиваем и нумеруем по порядку дат.
        var grouped = chosen.GroupBy(c => c.Date).OrderBy(g => g.Key)
            .Select(g => (Date: g.Key, Minutes: g.Sum(x => x.Minutes))).ToList();
        var parts = hasReview ? grouped.Count - 1 : grouped.Count;
        return grouped.Select((g, i) => new StudyStep
        {
            Date = g.Date,
            Minutes = g.Minutes,
            Title = hasReview && i == grouped.Count - 1 ? "Повторить всё и собраться"
                : parts == 1 ? (kind == TaskKind.Test ? "Подготовиться" : "Сделать") : $"Часть {i + 1} из {parts}"
        }).ToList();
    }
}
