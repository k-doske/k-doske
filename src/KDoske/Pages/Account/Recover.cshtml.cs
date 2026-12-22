using KDoske.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace KDoske.Pages.Account;

public class RecoverModel(AccountService accounts) : PageModel
{
    public string? Error { get; private set; }
    public string? Nick { get; private set; }
    public string? NewCode { get; private set; }

    public async Task OnPostAsync(string nick, string code, string password)
    {
        Nick = nick;
        var result = await accounts.Recover(nick, code, password);
        if (result.User is null) { Error = result.Error; return; }
        await AccountService.SignIn(HttpContext, result.User);
        NewCode = result.RecoveryCode;
    }
}
