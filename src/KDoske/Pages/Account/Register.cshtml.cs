using KDoske.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace KDoske.Pages.Account;

public class RegisterModel(AccountService accounts) : PageModel
{
    public string? Error { get; private set; }
    public string? Nick { get; private set; }
    public string? Code { get; private set; }
    public string ReturnUrl { get; private set; } = "/profile";

    public void OnGet(string? returnUrl) => SetReturn(returnUrl);

    public async Task OnPostAsync(string nick, string password, string? returnUrl)
    {
        SetReturn(returnUrl);
        Nick = nick;
        var result = await accounts.Register(nick, password);
        if (result.User is null) { Error = result.Error; return; }
        await AccountService.SignIn(HttpContext, result.User);
        Code = result.RecoveryCode;
    }

    private void SetReturn(string? url) => ReturnUrl = Url.IsLocalUrl(url) ? url! : "/profile";
}
