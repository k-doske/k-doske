namespace KDoske.Services;

/// <summary>Время Казахстана (UTC+5), чтобы «сегодня» совпадало с днём ученика, а не сервера.</summary>
public class Clock
{
    public virtual DateTimeOffset Now => DateTimeOffset.UtcNow;
    public DateOnly Today => DateOnly.FromDateTime(Now.ToOffset(TimeSpan.FromHours(5)).DateTime);
}
