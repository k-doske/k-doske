using KDoske.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace KDoske.Pages.Account;

public class LoginModel(AccountService accounts) : PageModel
{
    public string? Error { get; private set; }
    public string? Nick { get; private set; }
    public string? ReturnUrl { get; private set; }

    public void OnGet(string? returnUrl) => ReturnUrl = returnUrl;

    public async Task<IActionResult> OnPostAsync(string nick, string password, string? returnUrl)
    {
        (Nick, ReturnUrl) = (nick, returnUrl);
        var result = await accounts.Login(nick, password);
        if (result.User is null) { Error = result.Error; return Page(); }
        await AccountService.SignIn(HttpContext, result.User);
        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : "/profile");
    }
}
