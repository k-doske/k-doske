using KDoske.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace KDoske.Pages;

public class ProfileModel(AchievementService achievements, AccountService accounts) : PageModel
{
    public ProfileStats Stats { get; private set; } = null!;
    public string? Error { get; private set; }

    public async Task OnGetAsync() => Stats = await achievements.For(User.UserId()!.Value);

    public async Task<IActionResult> OnPostLogoutAsync()
    {
        await HttpContext.SignOutAsync();
        return Redirect("/");
    }

    public async Task<IActionResult> OnPostDeleteAsync(string password)
    {
        if (!await accounts.Delete(User.UserId()!.Value, password))
        {
            Error = "Пароль не подходит, аккаунт остался на месте.";
            await OnGetAsync();
            return Page();
        }
        await HttpContext.SignOutAsync();
        return Redirect("/");
    }
}
