namespace KDoske.Games;

public class MemoryState
{
    public int Level { get; set; } = 1;
    public int Lives { get; set; } = 2;
    public int Passed { get; set; }
    public int[] Sequence { get; set; } = [];
}

/// <summary>«Шпаргалка для мозга»: запомни порядок карточек и повтори его.</summary>
public class MemoryGame : GameEngine<MemoryState>
{
    public const string Id = "memory";
    public const int Levels = 10;
    public static readonly string[] Cards =
        ["Формула", "Дата", "Правило", "Карта", "Схема", "Стих", "Глагол", "Опыт", "Дробь"];

    public override string Kind => Id;
    public override string Title => "Шпаргалка для мозга";
    public override string Summary => "Запомни порядок карточек и повтори. С каждым уровнем их больше.";
    public override string[] Rules =>
    [
        "Карточки загораются по очереди. Повтори порядок по памяти.",
        "Десять уровней, за каждый 10 очков. Одну ошибку можно исправить, вторая заканчивает игру.",
        "Подсказка: свяжи карточки в смешной рассказ, так запоминается легче."
    ];

    protected override MemoryState NewState(Random random, DateTimeOffset now) => new() { Sequence = Next(1, random) };

    protected override object View(MemoryState s) => new
    {
        level = Math.Min(s.Level, Levels), levels = Levels, lives = s.Lives, points = s.Passed * 10,
        cards = Cards, sequence = s.Sequence, showMs = Math.Max(450, 900 - s.Level * 45)
    };

    protected override (bool, int, string?, bool) Apply(MemoryState s, GameMove move, Random random, DateTimeOffset now)
    {
        var answer = move.Sequence ?? throw new BadMoveException("Нет ответа.");
        if (answer.Length > 20) throw new BadMoveException("Слишком длинный ответ.");
        if (answer.SequenceEqual(s.Sequence))
        {
            s.Passed++;
            s.Level++;
            if (s.Level > Levels) return (true, s.Passed * 10, "Все десять уровней! Память у тебя отличная.", true);
            s.Sequence = Next(s.Level, random);
            return (false, 0, "Верно! Дальше карточек больше.", true);
        }
        s.Lives--;
        if (s.Lives <= 0) return (true, s.Passed * 10, "Игра окончена. Короткий отдых, и память снова готова.", false);
        s.Sequence = Next(s.Level, random);
        return (false, 0, "Порядок был другой. Есть ещё одна попытка на этом уровне.", false);
    }

    /// <summary>На уровне N показываем N + 2 карточки, соседние не повторяются.</summary>
    private static int[] Next(int level, Random random)
    {
        var list = new List<int>();
        while (list.Count < level + 2)
        {
            var card = random.Next(Cards.Length);
            if (list.Count == 0 || list[^1] != card) list.Add(card);
        }
        return [.. list];
    }
}
