using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace KDoske.Data;

public class AppDb(DbContextOptions<AppDb> options) : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<User> Users => Set<User>();
    public DbSet<GameSession> GameSessions => Set<GameSession>();
    public DbSet<StoryResult> StoryResults => Set<StoryResult>();
    public DbSet<StudyTask> StudyTasks => Set<StudyTask>();
    public DbSet<StudyStep> StudySteps => Set<StudyStep>();
    public DbSet<Tip> Tips => Set<Tip>();
    public DbSet<TipReport> TipReports => Set<TipReport>();
    /// <summary>Ключи шифрования cookie лежат в базе, поэтому вход не слетает при перезапуске сервера.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>().HasIndex(u => u.NickKey).IsUnique();
        b.Entity<GameSession>().HasIndex(g => new { g.Kind, g.UserId, g.Score });
        // Без этого аккаунт с сыгранными играми нельзя удалить: у гостей UserId пустой, и EF не ставит каскад сам.
        b.Entity<GameSession>().HasOne(g => g.User).WithMany().HasForeignKey(g => g.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<StoryResult>().HasIndex(r => new { r.UserId, r.StoryId, r.EndingId }).IsUnique();
        b.Entity<StudyTask>().HasIndex(t => new { t.UserId, t.DueDate });
        b.Entity<Tip>().HasIndex(t => new { t.ProblemSlug, t.CreatedAt });
        b.Entity<TipReport>().HasIndex(r => new { r.TipId, r.UserId }).IsUnique();
    }
}

public static class ConnectionStrings
{
    /// <summary>Neon и Render дают адрес базы вида postgresql://…, а Npgsql ждёт пары «ключ=значение».</summary>
    public static string Normalize(string raw)
    {
        raw = raw.Trim();
        if (!raw.StartsWith("postgres://") && !raw.StartsWith("postgresql://")) return raw;
        var uri = new Uri(raw);
        var login = uri.UserInfo.Split(':', 2);
        var local = uri.IsLoopback;
        return new Npgsql.NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(login[0]),
            Password = login.Length > 1 ? Uri.UnescapeDataString(login[1]) : null,
            SslMode = local ? Npgsql.SslMode.Disable : Npgsql.SslMode.VerifyFull,
            MaxPoolSize = 20,
            Timeout = 30
        }.ConnectionString;
    }
}
