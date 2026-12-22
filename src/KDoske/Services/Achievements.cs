using KDoske.Data;
using KDoske.Games;
using Microsoft.EntityFrameworkCore;

namespace KDoske.Services;

public record Achievement(string Title, string How, bool Earned);
public record ProfileStats(IReadOnlyDictionary<string, int> Best, int GamesPlayed, int Endings, int Stories,
    int StepsDone, int Tips, IReadOnlyList<Achievement> Achievements)
{
    public int Points => Best.Values.Sum();
}

/// <summary>Достижения считаются по записям в базе, отдельно их хранить и подделывать негде.</summary>
public class AchievementService(AppDb db, GameCatalog games)
{
    public async Task<ProfileStats> For(int userId)
    {
        var done = db.GameSessions.Where(g => g.UserId == userId && g.FinishedAt != null);
        var best = await done.GroupBy(g => g.Kind).Select(g => new { g.Key, Max = g.Max(x => x.Score) })
            .ToDictionaryAsync(x => x.Key, x => x.Max);
        var played = await done.CountAsync();
        var endings = await db.StoryResults.Where(r => r.UserId == userId).Select(r => r.StoryId).ToListAsync();
        var steps = await db.StudySteps.CountAsync(s => s.Done && s.StudyTask!.UserId == userId);
        var tips = await db.Tips.CountAsync(t => t.UserId == userId && !t.Hidden);
        var stories = endings.Distinct().Count();
        int B(string kind) => best.GetValueOrDefault(kind);

        return new ProfileStats(best, played, endings.Count, stories, steps, tips,
        [
            new("Первый мел", "Доиграть любую игру", played >= 1),
            new("Попробовал всё", "Доиграть все три игры", games.All.All(g => best.ContainsKey(g.Kind))),
            new("Выспался", "Набрать 70 очков в «Ночи перед контрольной»", B(NightGame.Id) >= 70),
            new("Спокойный голос", "Набрать 80 очков в «Ответе у доски»", B(BoardGame.Id) >= 80),
            new("Цепкая память", "Набрать 60 очков в «Шпаргалке для мозга»", B(MemoryGame.Id) >= 60),
            new("Другой финал", "Увидеть два конца одной истории", endings.Count > stories),
            new("Все истории", "Дойти до конца в каждой истории", stories >= Content.Stories.All.Count),
            new("Без аврала", "Отметить 5 шагов в планировщике", steps >= 5),
            new("Плечо рядом", "Поделиться советом", tips >= 1)
        ]);
    }
}
