using System.Security.Cryptography;
using KDoske.Data;
using KDoske.Games;
using Microsoft.EntityFrameworkCore;

namespace KDoske.Services;

public record RatingRow(string Nick, int Points, int Played);

public class GameService(AppDb db, GameCatalog catalog, Clock clock)
{
    public async Task<object?> Start(string kind, int? userId)
    {
        var game = catalog.Find(kind);
        if (game is null) return null;
        var now = clock.Now;
        // Чистим брошенные партии и партии гостей старше суток.
        var old = now.AddDays(-1);
        await db.GameSessions.Where(g => g.StartedAt < old && (g.UserId == null || g.FinishedAt == null)).ExecuteDeleteAsync();

        var (state, view) = game.Start(NewRandom(), now);
        var session = new GameSession { Id = Guid.NewGuid(), Kind = kind, UserId = userId, State = state, StartedAt = now };
        db.GameSessions.Add(session);
        await db.SaveChangesAsync();
        return new { id = session.Id, step = 0, view };
    }

    public async Task<object?> Move(Guid id, GameMove move, int? userId)
    {
        var session = await db.GameSessions.FindAsync(id);
        if (session is null || session.UserId != userId) return null;
        if (session.FinishedAt is not null) throw new BadMoveException("Эта игра уже закончена.");
        if (session.Step != move.Step) throw new BadMoveException("Этот ход уже сделан.");

        var now = clock.Now;
        var result = catalog.Find(session.Kind)!.Play(session.State, move, NewRandom(), now);
        session.State = result.State;
        session.Step++;
        if (result.Finished)
        {
            session.Score = result.Score;
            session.FinishedAt = now;
        }
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { throw new BadMoveException("Этот ход уже сделан."); }
        return new
        {
            id, step = session.Step, view = result.View, finished = result.Finished,
            score = result.Score, feedback = result.Feedback, good = result.Good, saved = result.Finished && userId is not null
        };
    }

    /// <summary>Рейтинг: сумма лучших результатов по играм или лучший результат в одной игре.</summary>
    public async Task<List<RatingRow>> Rating(string? kind)
    {
        var best = await db.GameSessions
            .Where(g => g.UserId != null && g.FinishedAt != null && (kind == null || g.Kind == kind))
            .GroupBy(g => new { g.User!.Nick, g.Kind })
            .Select(g => new { g.Key.Nick, Max = g.Max(x => x.Score), Count = g.Count() })
            .ToListAsync();
        return best.GroupBy(b => b.Nick)
            .Select(g => new RatingRow(g.Key, g.Sum(x => x.Max), g.Sum(x => x.Count)))
            .OrderByDescending(r => r.Points).ThenBy(r => r.Played).ThenBy(r => r.Nick).ToList();
    }

    private static Random NewRandom() => new(RandomNumberGenerator.GetInt32(int.MaxValue));
}
