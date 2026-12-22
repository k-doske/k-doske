using KDoske.Content;
using KDoske.Data;
using KDoske.Games;
using KDoske.Services;

namespace KDoske.Tests;

public class PlannerTests
{
    static readonly DateOnly Today = new(2026, 12, 22);
    static readonly Dictionary<DateOnly, int> Free = [];

    [Theory]
    [InlineData(30, 1)] [InlineData(90, 2)] [InlineData(240, 7)] [InlineData(360, 30)]
    public void AllMinutesArePlacedBeforeDueDate(int minutes, int days)
    {
        var due = Today.AddDays(days);
        foreach (var kind in Enum.GetValues<TaskKind>())
        {
            var steps = Planner.Build(kind, minutes, Today, due, Free);
            Assert.Equal(minutes, steps.Sum(s => s.Minutes));
            Assert.All(steps, s => Assert.InRange(s.Date, Today, due.AddDays(-1)));
        }
    }

    [Fact]
    public void TestKeepsLastDayForReview()
    {
        var steps = Planner.Build(TaskKind.Test, 180, Today, Today.AddDays(5), Free);
        Assert.Equal(Today.AddDays(4), steps[^1].Date);
        Assert.StartsWith("Повторить", steps[^1].Title);
    }

    [Fact]
    public void BusyDaysAreAvoided()
    {
        var load = new Dictionary<DateOnly, int> { [Today] = 120 };
        var steps = Planner.Build(TaskKind.Homework, 60, Today, Today.AddDays(3), load);
        Assert.DoesNotContain(steps, s => s.Date == Today);
    }

    [Fact]
    public void DueTodayGoesToToday() =>
        Assert.Equal(Today, Assert.Single(Planner.Build(TaskKind.Test, 120, Today, Today, Free)).Date);

    [Fact]
    public void PastDateIsRejected() =>
        Assert.Throws<ArgumentException>(() => Planner.Build(TaskKind.Homework, 30, Today, Today.AddDays(-1), Free));
}

public class GameTests
{
    static readonly DateTimeOffset Now = new(2026, 12, 22, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void SleepMattersForTheSameKnowledge() => Assert.True(NightGame.Score(80, 60, 480) > NightGame.Score(80, 60, 300));

    [Fact]
    public void GoingToBedAtOnceDoesNotWin()
    {
        var game = new NightGame();
        var (state, _) = game.Start(new Random(1), Now);
        var r = game.Play(state, new(0, "sleep", null), new Random(1), Now);
        Assert.True(r.Finished);
        Assert.True(r.Score < 40);
    }

    [Fact]
    public void BoardGivesHundredForBestAnswersAndZeroWhenLate()
    {
        var game = new BoardGame();
        foreach (var late in new[] { false, true })
        {
            var (state, _) = game.Start(new Random(5), Now);
            var time = Now;
            MoveResult r;
            do
            {
                var s = System.Text.Json.JsonSerializer.Deserialize<BoardState>(state)!;
                var answers = BoardQuestions.All[s.Questions[s.Index]].Answers;
                var best = Array.FindIndex(s.Orders[s.Index], i => answers[i].Points == 20);
                time = time.AddSeconds(late ? 40 : 5);
                r = game.Play(state, new(0, best.ToString(), null), new Random(), time);
                state = r.State;
                if (!r.Finished) state = game.Play(state, new(0, "next", null), new Random(), time).State;
            } while (!r.Finished);
            Assert.Equal(late ? 0 : 100, r.Score);
        }
    }

    [Fact]
    public void MemoryCountsLevelsAndEndsAfterSecondMistake()
    {
        var game = new MemoryGame();
        var (state, _) = game.Start(new Random(3), Now);
        int[] Right(string json) => System.Text.Json.JsonSerializer.Deserialize<MemoryState>(json)!.Sequence;
        for (var i = 0; i < 3; i++) state = game.Play(state, new(i, null, Right(state)), new Random(i), Now).State;
        var first = game.Play(state, new(3, null, [0]), new Random(3), Now);
        Assert.False(first.Finished);
        var second = game.Play(first.State, new(4, null, [0]), new Random(3), Now);
        Assert.True(second.Finished);
        Assert.Equal(30, second.Score);
    }

    [Fact]
    public void UnknownMovesAreRejected()
    {
        foreach (GameEngine game in new GameEngine[] { new NightGame(), new BoardGame(), new MemoryGame() })
        {
            var (state, _) = game.Start(new Random(1), Now);
            Assert.Throws<BadMoveException>(() => game.Play(state, new(0, "score=100", null), new Random(1), Now));
        }
    }
}

public class ContentTests
{
    [Fact]
    public void EveryStoryPathEndsAndEveryEndingIsReachable()
    {
        foreach (var story in Stories.All)
        {
            var found = new HashSet<string>();
            void Go(string id, HashSet<string> way)
            {
                if (story.Endings.Any(e => e.Id == id)) { found.Add(id); return; }
                var scene = story.Scenes.Single(s => s.Id == id);
                if (!way.Add(id)) return;
                foreach (var c in scene.Choices) Go(c.Next, [.. way]);
            }
            Go(story.Scenes[0].Id, []);
            Assert.Equal(3, story.Endings.Length);
            Assert.Equal(3, found.Count);
            Assert.Null(story.Walk([99]));
            Assert.NotNull(Problems.Find(story.ProblemSlug));
        }
    }

    [Fact]
    public void ThereAreEightProblemsWithLessons()
    {
        Assert.Equal(8, Problems.All.Count);
        Assert.All(Problems.All, p => { Assert.InRange(p.Lesson.Minutes, 35, 45); Assert.True(p.Lesson.Questions.Length >= 3); });
    }
}

public class TipFilterTests
{
    [Theory]
    [InlineData("Мне помогло рассказывать тему вслух коту, а потом маме.", TipVerdict.Ok)]
    [InlineData("Перед ответом я медленно выдыхаю. Учитель сам предложил начать с места.", TipVerdict.Ok)]
    [InlineData("Меня обижал Иван Петров, я рассказал учителю.", TipVerdict.FullName)]
    [InlineData("Сидоров всё время мешает, но я пересел.", TipVerdict.FullName)]
    [InlineData("Пиши мне в телеграм @someone, помогу", TipVerdict.Contacts)]
    [InlineData("Звони +7 701 123 45 67, поговорим", TipVerdict.Contacts)]
    [InlineData("Иногда я не хочу жить", TipVerdict.NeedsHelp)]
    public void Check(string text, TipVerdict expected) => Assert.Equal(expected, TipFilter.Check(text));
}

public class ConnectionTests
{
    [Fact]
    public void PostgresAddressIsConverted()
    {
        var b = new Npgsql.NpgsqlConnectionStringBuilder(ConnectionStrings.Normalize("postgresql://u:p%40ss@ep-x.neon.tech/db?sslmode=require"));
        Assert.Equal(("ep-x.neon.tech", 5432, "db", "u", "p@ss", Npgsql.SslMode.VerifyFull), (b.Host, b.Port, b.Database, b.Username, b.Password, b.SslMode));
    }

    [Theory]
    [InlineData("1234567", false)] [InlineData("aaaaaaaa", false)] [InlineData("мел-и-доска", true)] [InlineData("xxTester1", false)]
    public void PasswordRules(string password, bool ok) => Assert.Equal(ok, AccountService.PasswordError(password, "tester") is null);
}
