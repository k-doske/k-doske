using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using KDoske.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace KDoske.Services;

public record AccountResult(User? User, string? Error, string? RecoveryCode = null);

public partial class AccountService(AppDb db, IPasswordHasher<User> hasher, Clock clock, IConfiguration config)
{
    private const int MaxFails = 8;
    private static readonly string DummyHash = new PasswordHasher<User>().HashPassword(new User(), "нет такого");

    [GeneratedRegex(@"^[\p{L}\p{Nd}_\-]{3,20}$")] private static partial Regex NickRegex();

    public async Task<AccountResult> Register(string nick, string password)
    {
        nick = (nick ?? "").Trim();
        if (!NickRegex().IsMatch(nick))
            return new(null, "Ник: от 3 до 20 знаков, только буквы, цифры, «_» и «-».");
        if (PasswordError(password, nick) is { } error) return new(null, error);
        var key = nick.ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.NickKey == key)) return new(null, "Такой ник уже занят. Придумай другой.");

        var code = NewRecoveryCode();
        var user = new User { Nick = nick, NickKey = key, CreatedAt = clock.Now, SecurityStamp = NewStamp() };
        user.PasswordHash = hasher.HashPassword(user, password);
        user.RecoveryHash = hasher.HashPassword(user, code);
        db.Users.Add(user);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return new(null, "Такой ник уже занят. Придумай другой."); }
        return new(user, null, code);
    }

    public async Task<AccountResult> Login(string nick, string password)
    {
        const string wrong = "Ник или пароль не подходят.";
        var user = await Find(nick);
        if (user is null)
        {
            // Проверяем пустышку, чтобы по времени ответа нельзя было узнать, есть ли такой ник.
            hasher.VerifyHashedPassword(new User(), DummyHash, password ?? "");
            return new(null, wrong);
        }
        if (Locked(user)) return new(null, "Слишком много попыток. Подожди 5 минут и попробуй снова.");
        if (hasher.VerifyHashedPassword(user, user.PasswordHash, password ?? "") == PasswordVerificationResult.Failed)
        {
            await CountFail(user);
            return new(null, wrong);
        }
        user.FailedLogins = 0;
        user.LockedUntil = null;
        await db.SaveChangesAsync();
        return new(user, null);
    }

    /// <summary>Смена пароля по секретному коду. Старый код сгорает, взамен выдаётся новый.</summary>
    public async Task<AccountResult> Recover(string nick, string code, string newPassword)
    {
        const string wrong = "Ник или код не подходят.";
        var user = await Find(nick);
        if (user is null) return new(null, wrong);
        if (Locked(user)) return new(null, "Слишком много попыток. Подожди 5 минут и попробуй снова.");
        code = (code ?? "").Trim().ToUpperInvariant();
        if (hasher.VerifyHashedPassword(user, user.RecoveryHash, code) == PasswordVerificationResult.Failed)
        {
            await CountFail(user);
            return new(null, wrong);
        }
        if (PasswordError(newPassword, user.Nick) is { } error) return new(null, error);
        var fresh = NewRecoveryCode();
        user.PasswordHash = hasher.HashPassword(user, newPassword);
        user.RecoveryHash = hasher.HashPassword(user, fresh);
        user.SecurityStamp = NewStamp();
        user.FailedLogins = 0;
        await db.SaveChangesAsync();
        return new(user, null, fresh);
    }

    public async Task<bool> Delete(int userId, string password)
    {
        var user = await db.Users.FindAsync(userId);
        if (user is null || Locked(user)) return false;
        if (hasher.VerifyHashedPassword(user, user.PasswordHash, password ?? "") == PasswordVerificationResult.Failed)
        {
            await CountFail(user);
            return false;
        }
        db.Users.Remove(user); // результаты, планы и советы удаляются вместе с аккаунтом
        await db.SaveChangesAsync();
        return true;
    }

    public static Task SignIn(HttpContext http, User user)
    {
        var id = new ClaimsIdentity(
        [
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Nick),
            new("stamp", user.SecurityStamp)
        ], CookieAuthenticationDefaults.AuthenticationScheme);
        return http.SignInAsync(new ClaimsPrincipal(id), new AuthenticationProperties { IsPersistent = true });
    }

    /// <summary>Ник модератора задаётся в настройках сервера (MODERATOR_NICK), в коде его нет.</summary>
    public bool IsModerator(ClaimsPrincipal p)
    {
        var nick = config["MODERATOR_NICK"];
        return p.Identity?.IsAuthenticated == true && !string.IsNullOrWhiteSpace(nick)
            && string.Equals(p.Identity.Name, nick.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private Task<User?> Find(string? nick)
    {
        var key = (nick ?? "").Trim().ToLowerInvariant();
        return db.Users.FirstOrDefaultAsync(u => u.NickKey == key);
    }

    private bool Locked(User u) => u.LockedUntil > clock.Now;

    private async Task CountFail(User user)
    {
        user.FailedLogins++;
        if (user.FailedLogins >= MaxFails)
        {
            user.LockedUntil = clock.Now.AddMinutes(5);
            user.FailedLogins = 0;
        }
        await db.SaveChangesAsync();
    }

    public static string? PasswordError(string? password, string nick)
    {
        if (password is null || password.Length < 8) return "Пароль: не меньше 8 знаков.";
        if (password.Length > 100) return "Пароль слишком длинный: до 100 знаков.";
        if (password.Contains(nick, StringComparison.OrdinalIgnoreCase)) return "Пароль не должен содержать ник.";
        if (password.Distinct().Count() < 4) return "Пароль слишком простой: добавь разные знаки.";
        return null;
    }

    private static string NewStamp() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

    private static string NewRecoveryCode()
    {
        // Без похожих знаков: 0 и O, 1 и I.
        var s = RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZ23456789", 12);
        return $"{s[..4]}-{s[4..8]}-{s[8..]}";
    }
}

public static class UserExtensions
{
    public static int? UserId(this ClaimsPrincipal p) =>
        int.TryParse(p.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
}
