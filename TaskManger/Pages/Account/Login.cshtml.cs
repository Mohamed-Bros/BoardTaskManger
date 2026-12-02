using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using TaskManger.Data;
using TaskManger.Services;

namespace TaskManger.Pages.Account;

public sealed class LoginModel(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signInManager,
    AccountStore accounts) : PageModel
{
    [BindProperty]
    public string Email { get; set; } = "";

    [BindProperty]
    public string Password { get; set; } = "";

    [BindProperty]
    public string DisplayName { get; set; } = "";

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public bool ShowRegistration { get; private set; }

    public IActionResult OnGet()
    {
        if (User.Identity?.IsAuthenticated == true)
            return LocalRedirect(GetReturnUrl());
        return Page();
    }

    public async Task<IActionResult> OnPostSignInAsync()
    {
        if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password))
        {
            ModelState.AddModelError(string.Empty, "يرجى إدخال البريد الإلكتروني وكلمة المرور.");
            return Page();
        }

        var user = await users.FindByEmailAsync(Email.Trim());
        var result = user is null
            ? Microsoft.AspNetCore.Identity.SignInResult.Failed
            : await signInManager.PasswordSignInAsync(user, Password, isPersistent: true, lockoutOnFailure: true);
        if (result.Succeeded)
            return LocalRedirect(GetReturnUrl());

        ModelState.AddModelError(
            string.Empty,
            result.IsLockedOut
                ? "تم إيقاف تسجيل الدخول مؤقتاً. حاول مرة أخرى لاحقاً."
                : "البريد الإلكتروني أو كلمة المرور غير صحيحة.");
        return Page();
    }

    public async Task<IActionResult> OnPostRegisterAsync()
    {
        ShowRegistration = true;
        var result = await accounts.RegisterAsync(Email, DisplayName, Password);
        if (result.User is null)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return Page();
        }

        await signInManager.SignInAsync(result.User, isPersistent: true);
        return LocalRedirect(GetReturnUrl());
    }

    private string GetReturnUrl() =>
        !string.IsNullOrWhiteSpace(ReturnUrl) && Url.IsLocalUrl(ReturnUrl)
            ? ReturnUrl
            : "/";
}
