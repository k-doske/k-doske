namespace KDoske.Games;

public class NightState
{
    /// <summary>Минуты от 18:00.</summary>
    public int Minute { get; set; }
    public int Energy { get; set; } = 60;
    public int Knowledge { get; set; } = 20;
    public int Calm { get; set; } = 50;
    public List<string> Done { get; set; } = [];
    public string? Event { get; set; }
    public string PlannedEvent { get; set; } = "";
    public int EventAfter { get; set; }
    public int SleepMinutes { get; set; }
}

/// <summary>«Ночь перед контрольной»: распредели вечер между учёбой, отдыхом и сном.</summary>
public class NightGame : GameEngine<NightState>
{
    public const string Id = "night";
    private const int Morning = 13 * 60;       // 07:00
    private const int LatestBedtime = 8 * 60;  // 02:00

    private record Act(string Id, string Title, int Minutes, int Energy, int Knowledge, int Calm, bool Once = false);
    private record Option(string Id, string Title, int Minutes, int Energy, int Knowledge, int Calm, string Reply);
    private record Surprise(string Text, Option[] Options);

    private static readonly Act[] Acts =
    [
        new("hard", "Разобрать трудную тему", 60, -18, 18, -5),
        new("tasks", "Решить примеры", 45, -14, 14, 2),
        new("notes", "Перечитать конспект", 30, -7, 7, 1),
        new("ask", "Спросить у одноклассника непонятное", 15, -2, 9, 6, true),
        new("dinner", "Поужинать", 30, 16, 0, 6, true),
        new("walk", "Пройтись или размяться", 30, 12, 0, 10),
        new("phone", "Полистать ленту в телефоне", 30, -3, 0, 2),
        new("bag", "Собрать рюкзак и поставить будильник", 15, 0, 0, 10, true)
    ];

    private static readonly Dictionary<string, Surprise> Events = new()
    {
        ["call"] = new("Друг зовёт созвониться и поиграть.",
        [
            new("later", "Предложить завтра после контрольной", 0, 0, 0, 5, "Друг не обиделся, а вечер остался твоим."),
            new("play", "Поиграть «десять минут»", 60, -6, 0, 4, "Десять минут превратились в час. Так бывает почти всегда.")
        ]),
        ["panic"] = new("В чате класса пишут: «Мы всё завалим!»",
        [
            new("mute", "Выключить уведомления", 0, 0, 0, 8, "Стало тише, и думать легче."),
            new("read", "Читать, что пишут", 30, -6, 0, -12, "Тревога заразна: знаний не прибавилось, а спокойствия меньше.")
        ]),
        ["stuck"] = new("Одна тема никак не понимается.",
        [
            new("mark", "Записать вопрос и спросить утром", 5, 0, 5, 6, "Записанный вопрос уже не крутится в голове."),
            new("push", "Сидеть, пока не поймёшь", 60, -18, 7, -8, "Немного понял, но сил ушло много.")
        ])
    };

    public override string Kind => Id;
    public override string Title => "Ночь перед контрольной";
    public override string Summary => "Распредели вечер так, чтобы утром были и знания, и силы.";
    public override string[] Rules =>
    [
        "Сейчас 18:00, завтра контрольная. Каждое дело занимает время и меняет силы, знания и спокойствие.",
        "Когда сил мало, учёба почти не даёт знаний.",
        "Ложиться можно до 02:00. Подъём в 07:00, и сон решает, сколько ты вспомнишь."
    ];

    protected override NightState NewState(Random random, DateTimeOffset now) => new()
    {
        PlannedEvent = Events.Keys.ElementAt(random.Next(Events.Count)),
        EventAfter = random.Next(2, 5)
    };

    protected override object View(NightState s) => new
    {
        time = ClockText(s.Minute),
        s.Energy, s.Knowledge, s.Calm,
        sleepNow = Hours(Morning - s.Minute),
        slept = s.SleepMinutes > 0 ? Hours(s.SleepMinutes) : null,
        surprise = s.Event is null ? null : Events[s.Event].Text,
        actions = s.SleepMinutes > 0 ? [] : s.Event is null
            ? Acts.Where(a => !(a.Once && s.Done.Contains(a.Id)) && s.Minute + a.Minutes <= LatestBedtime)
                .Select(a => new { id = a.Id, title = a.Title, minutes = a.Minutes })
                .Append(new { id = "sleep", title = "Лечь спать", minutes = 0 }).ToArray()
            : Events[s.Event].Options.Select(o => new { id = o.Id, title = o.Title, minutes = o.Minutes }).ToArray()
    };

    protected override (bool, int, string?, bool) Apply(NightState s, GameMove move, Random random, DateTimeOffset now)
    {
        if (s.Event is not null)
        {
            var option = Events[s.Event].Options.FirstOrDefault(o => o.Id == move.Choice)
                ?? throw new BadMoveException("Такого варианта нет.");
            Change(s, option.Minutes, option.Energy, option.Knowledge, option.Calm);
            s.Event = null;
            return s.Minute >= LatestBedtime ? Sleep(s) : (false, 0, option.Reply, option.Calm > 4);
        }
        if (move.Choice == "sleep") return Sleep(s);

        var act = Acts.FirstOrDefault(a => a.Id == move.Choice) ?? throw new BadMoveException("Такого дела нет.");
        if (act.Once && s.Done.Contains(act.Id)) throw new BadMoveException("Это уже сделано.");
        if (s.Minute + act.Minutes > LatestBedtime) throw new BadMoveException("На это уже нет времени.");

        var tired = s.Energy < 35 && act.Knowledge > 0;
        var knowledge = tired ? act.Knowledge / 3 : act.Knowledge;
        Change(s, act.Minutes, act.Energy, knowledge, act.Calm);
        s.Done.Add(act.Id);
        if (s.Minute >= LatestBedtime) return Sleep(s);
        if (s.Done.Count == s.EventAfter) s.Event = s.PlannedEvent;
        return (false, 0, tired ? "Сил мало, поэтому запомнилось немногое. Может, отдохнуть?" : Reply(act, knowledge), !tired);
    }

    private static string Reply(Act a, int knowledge) =>
        knowledge > 0 ? $"Знания +{knowledge}, силы {a.Energy}." :
        a.Id == "phone" ? "Полчаса прошло, а сил не прибавилось." : $"Силы {a.Energy:+0;-0;0}, спокойствие +{a.Calm}.";

    private static (bool, int, string?, bool) Sleep(NightState s)
    {
        s.SleepMinutes = Morning - s.Minute;
        var score = Score(s.Knowledge, s.Calm, s.SleepMinutes);
        var hours = s.SleepMinutes / 60.0;
        var text = hours >= 8 ? "Ты выспался, и голова работает ясно."
            : hours >= 7 ? "Сна почти хватило."
            : "Сна мало: часть выученного утром не вспомнилась.";
        if (s.Knowledge < 45) text += " Но подготовки не хватило.";
        return (true, score, text, score >= 60);
    }

    /// <summary>Готовность утром: знания умножаются на качество сна, спокойствие добавляет до 25 очков.</summary>
    public static int Score(int knowledge, int calm, int sleepMinutes)
    {
        var rest = Math.Clamp(sleepMinutes / 60.0 / 8.0, 0.4, 1.0);
        return (int)Math.Round(knowledge * 0.75 * rest + calm * 0.25 * rest);
    }

    private static void Change(NightState s, int minutes, int energy, int knowledge, int calm)
    {
        s.Minute = Math.Min(s.Minute + minutes, LatestBedtime);
        s.Energy = Math.Clamp(s.Energy + energy, 0, 100);
        s.Knowledge = Math.Clamp(s.Knowledge + knowledge, 0, 100);
        s.Calm = Math.Clamp(s.Calm + calm, 0, 100);
    }

    private static string ClockText(int minute) => $"{(18 + minute / 60) % 24:00}:{minute % 60:00}";
    private static string Hours(int minutes) => minutes % 60 == 0 ? $"{minutes / 60} ч" : $"{minutes / 60} ч {minutes % 60} мин";
}
