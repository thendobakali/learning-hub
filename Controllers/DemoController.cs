using Lms.Data;
using Lms.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
namespace Lms.Controllers;

/// <summary>DEMO ONLY: switch the "signed-in" user without a password, and reset the dummy data.
/// Every action returns 404 unless DemoMode is on (which is only allowed in Development).</summary>
[AllowAnonymous]
public class DemoController(IConfiguration config) : Controller
{
    public override void OnActionExecuting(ActionExecutingContext ctx)
    {
        if (!config.GetValue<bool>("DemoMode")) ctx.Result = NotFound();
    }

    // Antiforgery tokens are tied to the current user, so a tab opened as someone else would fail here.
    [HttpPost, IgnoreAntiforgeryToken]
    public IActionResult SwitchUser(string email)
    {
        Response.Cookies.Append(DemoAuthHandler.Cookie, email,
            new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Lax, Expires = DateTimeOffset.UtcNow.AddDays(30) });
        return Redirect("/");
    }

    [HttpPost]
    public async Task<IActionResult> Reset()
    {
        await DemoData.EnsureSeededAsync(HttpContext.RequestServices, reset: true);
        TempData["Flash"] = "Demo data has been reset.";
        return Redirect("/");
    }

    public IActionResult Denied() => View();
}
