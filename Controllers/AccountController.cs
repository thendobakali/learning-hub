using System.ComponentModel.DataAnnotations;
using Lms.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
namespace Lms.Controllers;

public class LoginForm
{
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required, DataType(DataType.Password)] public string Password { get; set; } = "";
    [Display(Name = "Keep me signed in")] public bool RememberMe { get; set; }
    public string? ReturnUrl { get; set; }
}

public class ChangePasswordForm
{
    [Required, DataType(DataType.Password), Display(Name = "Current password")] public string Current { get; set; } = "";
    [Required, DataType(DataType.Password), StringLength(100, MinimumLength = 10), Display(Name = "New password")] public string New { get; set; } = "";
    [Required, DataType(DataType.Password), Compare(nameof(New), ErrorMessage = "The passwords don't match."), Display(Name = "Confirm new password")] public string Confirm { get; set; } = "";
}

public class AccountController(SignInManager<ApplicationUser> signIn, UserManager<ApplicationUser> um, IConfiguration config) : Controller
{
    bool Demo => config.GetValue<bool>("DemoMode");

    [AllowAnonymous]
    public IActionResult Login(string? returnUrl)
    {
        if (Demo || User.Identity?.IsAuthenticated == true) return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : "/");
        return View(new LoginForm { ReturnUrl = returnUrl });
    }

    [HttpPost, AllowAnonymous]
    public async Task<IActionResult> Login(LoginForm f)
    {
        if (Demo) return Redirect("/");
        if (!ModelState.IsValid) return View(f);
        var user = await um.FindByEmailAsync(f.Email);
        var result = user == null ? Microsoft.AspNetCore.Identity.SignInResult.Failed
            : await signIn.PasswordSignInAsync(user, f.Password, f.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded) return LocalRedirect(Url.IsLocalUrl(f.ReturnUrl) ? f.ReturnUrl! : "/");
        ModelState.AddModelError("", result.IsLockedOut
            ? "This account is locked for 15 minutes after too many attempts, or was disabled by an administrator."
            : "Email or password is incorrect.");
        f.Password = "";
        return View(f);
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        if (!Demo) await signIn.SignOutAsync();
        return Redirect(Demo ? "/" : "/Account/Login");
    }

    public IActionResult ChangePassword() => Demo ? Redirect("/") : View(new ChangePasswordForm());

    [HttpPost]
    public async Task<IActionResult> ChangePassword(ChangePasswordForm f)
    {
        if (Demo) return Redirect("/");
        if (!ModelState.IsValid) return View(f);
        var user = await um.GetUserAsync(User);
        if (user == null) return Challenge();
        var res = await um.ChangePasswordAsync(user, f.Current, f.New);
        if (!res.Succeeded)
        {
            foreach (var e in res.Errors) ModelState.AddModelError("", e.Description);
            return View(new ChangePasswordForm());
        }
        if (user.MustChangePassword) { user.MustChangePassword = false; await um.UpdateAsync(user); }
        await signIn.RefreshSignInAsync(user);
        TempData["Flash"] = "Your password has been changed.";
        return Redirect("/");
    }

    [AllowAnonymous]
    public IActionResult Denied() => View("~/Views/Demo/Denied.cshtml");
}
