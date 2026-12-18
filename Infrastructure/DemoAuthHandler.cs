using System.Security.Claims;
using System.Text.Encodings.Web;
using Lms.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
namespace Lms.Infrastructure;

/// <summary>
/// DEMO ONLY. Replaces login: every request is authenticated as the user whose email is in the
/// "demo_user" cookie (set from the "Viewing as" menu). Defaults to the demo learner.
/// </summary>
public class DemoAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder,
    UserManager<ApplicationUser> users, IUserClaimsPrincipalFactory<ApplicationUser> principals)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Demo";
    public const string Cookie = "demo_user";
    public const string DefaultEmail = "learner@lms.local";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var email = Request.Cookies[Cookie] ?? DefaultEmail;
        var user = await users.FindByEmailAsync(email) ?? await users.FindByEmailAsync(DefaultEmail);
        if (user == null) return AuthenticateResult.NoResult();
        var p = await principals.CreateAsync(user);
        var identity = new ClaimsIdentity(p.Claims, SchemeName);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        Response.Redirect("/Demo/Denied");
        return Task.CompletedTask;
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Redirect("/Demo/Denied");
        return Task.CompletedTask;
    }
}
