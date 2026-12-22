using KDoske.Content;

namespace KDoske.Games;

public class BoardState
{
    public List<int> Questions { get; set; } = [];
    public List<int[]> Orders { get; set; } = [];
    public int Index { get; set; }
    public int Score { get; set; }
    public DateTimeOffset AskedAt { get; set; }
    /// <summary>Игрок читает разбор ответа, таймер стоит.</summary>
    public bool Paused { get; set; }
}

/// <summary>«Ответ у доски»: выбери, что сказать, пока идёт таймер.</summary>
public class BoardGame : GameEngine<BoardState>
{
    public const string Id = "board";
    public const int Rounds = 5;
    public const int Seconds = 25;
    private const int NetworkGrace = 3;

    public override string Kind => Id;
    public override string Title => "Ответ у доски";
    public override string Summary => "Тебя вызвали. Выбери, что сказать, пока идёт таймер.";
    public override string[] Rules =>
    [
        $"Пять ситуаций у доски, на каждую {Seconds} секунд.",
        "Лучший ответ даёт 20 очков, терпимый 10. За скорость очков нет: спокойно подумать полезнее.",
        "Незнание не ошибка. Важно, что ты скажешь дальше."
    ];

    protected override BoardState NewState(Random random, DateTimeOffset now)
    {
        var picked = Enumerable.Range(0, BoardQuestions.All.Count).ToArray();
        random.Shuffle(picked);
        var state = new BoardState { Questions = picked.Take(Rounds).ToList(), AskedAt = now };
        foreach (var q in state.Questions)
        {
            var order = Enumerable.Range(0, BoardQuestions.All[q].Answers.Length).ToArray();
            random.Shuffle(order); // порядок ответов каждый раз другой
            state.Orders.Add(order);
        }
        return state;
    }

    protected override object View(BoardState s)
    {
        if (s.Paused || s.Index >= s.Questions.Count) return new { round = Math.Min(s.Index, Rounds), rounds = Rounds, points = s.Score };
        var q = BoardQuestions.All[s.Questions[s.Index]];
        return new
        {
            round = s.Index + 1, rounds = Rounds, points = s.Score, seconds = Seconds,
            text = q.Text, answers = s.Orders[s.Index].Select(i => q.Answers[i].Text).ToArray()
        };
    }

    protected override (bool, int, string?, bool) Apply(BoardState s, GameMove move, Random random, DateTimeOffset now)
    {
        if (s.Paused)
        {
            if (move.Choice != "next") throw new BadMoveException("Сначала нажми «Дальше».");
            s.Paused = false;
            s.AskedAt = now;
            return (false, 0, null, true);
        }
        var q = BoardQuestions.All[s.Questions[s.Index]];
        var late = (now - s.AskedAt).TotalSeconds > Seconds + NetworkGrace;
        string feedback;
        var points = 0;
        if (late || move.Choice == "timeout")
        {
            feedback = "Время вышло. В жизни можно попросить: «Дайте мне минуту подумать».";
        }
        else
        {
            if (!int.TryParse(move.Choice, out var shown) || shown < 0 || shown >= q.Answers.Length)
                throw new BadMoveException("Такого ответа нет.");
            var answer = q.Answers[s.Orders[s.Index][shown]];
            points = answer.Points;
            feedback = answer.Why;
        }
        s.Score += points;
        s.Index++;
        s.Paused = true;
        return (s.Index >= s.Questions.Count, s.Score, feedback, points >= 10);
    }
}
