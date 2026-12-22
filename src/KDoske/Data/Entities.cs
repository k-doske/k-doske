using System.ComponentModel.DataAnnotations;

namespace KDoske.Data;

public class User
{
    public int Id { get; set; }
    [MaxLength(20)] public string Nick { get; set; } = "";
    /// <summary>Ник в нижнем регистре: «Мел» и «мел» считаются одним ником.</summary>
    [MaxLength(20)] public string NickKey { get; set; } = "";
    [MaxLength(200)] public string PasswordHash { get; set; } = "";
    [MaxLength(200)] public string RecoveryHash { get; set; } = "";
    /// <summary>Меняется при смене пароля, поэтому старые входы перестают работать.</summary>
    [MaxLength(40)] public string SecurityStamp { get; set; } = "";
    public int FailedLogins { get; set; }
    public DateTimeOffset? LockedUntil { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Одна партия игры. Состояние хранит сервер, браузер видит только то, что ему положено.</summary>
public class GameSession
{
    public Guid Id { get; set; }
    public int? UserId { get; set; }
    public User? User { get; set; }
    [MaxLength(20)] public string Kind { get; set; } = "";
    public string State { get; set; } = "{}";
    public int Step { get; set; }
    public int Score { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }
    [Timestamp] public uint Version { get; set; }
}

public class StoryResult
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    [MaxLength(40)] public string StoryId { get; set; } = "";
    [MaxLength(40)] public string EndingId { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}

public enum TaskKind { Homework = 0, Test = 1 }

public class StudyTask
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    [MaxLength(40)] public string Subject { get; set; } = "";
    [MaxLength(120)] public string Title { get; set; } = "";
    public TaskKind Kind { get; set; }
    public DateOnly DueDate { get; set; }
    public int TotalMinutes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public List<StudyStep> Steps { get; set; } = [];
}

public class StudyStep
{
    public int Id { get; set; }
    public int StudyTaskId { get; set; }
    public StudyTask? StudyTask { get; set; }
    public DateOnly Date { get; set; }
    [MaxLength(120)] public string Title { get; set; } = "";
    public int Minutes { get; set; }
    public bool Done { get; set; }
}

public class Tip
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    [MaxLength(40)] public string ProblemSlug { get; set; } = "";
    [MaxLength(600)] public string Text { get; set; } = "";
    public bool Anonymous { get; set; }
    public bool Hidden { get; set; }
    /// <summary>Модератор проверил совет и оставил его: новые жалобы его уже не скрывают.</summary>
    public bool Approved { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public List<TipReport> Reports { get; set; } = [];
}

public class TipReport
{
    public int Id { get; set; }
    public int TipId { get; set; }
    public Tip? Tip { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
