using System.Text.Json;

namespace KDoske.Games;

/// <summary>Ход игрока. Очков в нём нет: их считает только сервер.</summary>
public record GameMove(int Step, string? Choice, int[]? Sequence);
public record MoveResult(string State, object View, bool Finished, int Score, string? Feedback, bool Good);

/// <summary>Общий вид любой игры сайта.</summary>
public abstract class GameEngine
{
    public abstract string Kind { get; }
    public abstract string Title { get; }
    public abstract string Summary { get; }
    public abstract string[] Rules { get; }
    public const int MaxScore = 100;

    public abstract (string State, object View) Start(Random random, DateTimeOffset now);
    public abstract MoveResult Play(string state, GameMove move, Random random, DateTimeOffset now);
}

/// <summary>Берёт на себя сохранение состояния, а наследники описывают только правила.</summary>
public abstract class GameEngine<TState> : GameEngine where TState : class
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = false };

    protected abstract TState NewState(Random random, DateTimeOffset now);
    protected abstract object View(TState state);
    protected abstract (bool Finished, int Score, string? Feedback, bool Good) Apply(TState state, GameMove move, Random random, DateTimeOffset now);

    public sealed override (string State, object View) Start(Random random, DateTimeOffset now)
    {
        var state = NewState(random, now);
        return (JsonSerializer.Serialize(state, Json), View(state));
    }

    public sealed override MoveResult Play(string json, GameMove move, Random random, DateTimeOffset now)
    {
        var state = JsonSerializer.Deserialize<TState>(json, Json)!;
        var (finished, score, feedback, good) = Apply(state, move, random, now);
        return new(JsonSerializer.Serialize(state, Json), View(state), finished,
            Math.Clamp(score, 0, MaxScore), feedback, good);
    }
}

/// <summary>Ход не по правилам: сервер его не принимает.</summary>
public class BadMoveException(string message) : Exception(message);

public class GameCatalog(IEnumerable<GameEngine> engines)
{
    public IReadOnlyList<GameEngine> All { get; } = engines.ToList();
    public GameEngine? Find(string kind) => All.FirstOrDefault(g => g.Kind == kind);
}
