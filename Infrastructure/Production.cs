using System.Security.Claims;
using System.Security.Cryptography;
using Lms.Data;
using Lms.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
namespace Lms.Infrastructure;

/// <summary>Adds a claim when the user must change their password, so every request can check it without a database hit.</summary>
public class LmsClaimsFactory(UserManager<ApplicationUser> um, RoleManager<IdentityRole> rm, IOptions<IdentityOptions> o)
    : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole>(um, rm, o)
{
    public const string MustChangePassword = "lms:must_change_password";
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var id = await base.GenerateClaimsAsync(user);
        if (user.MustChangePassword) id.AddClaim(new Claim(MustChangePassword, "1"));
        return id;
    }
}

/// <summary>Sends users with a temporary password to the change-password page before anything else.</summary>
public class MustChangePasswordFilter : IAsyncActionFilter
{
    public Task OnActionExecutionAsync(ActionExecutingContext ctx, ActionExecutionDelegate next)
    {
        var controller = ctx.RouteData.Values["controller"]?.ToString();
        if (ctx.HttpContext.User.HasClaim(c => c.Type == LmsClaimsFactory.MustChangePassword) && controller != "Account")
        {
            ctx.Result = new RedirectToActionResult("ChangePassword", "Account", null);
            return Task.CompletedTask;
        }
        return next();
    }
}

public static class Passwords
{
    /// <summary>A random temporary password that satisfies the password rules (upper, lower, digit, symbol).</summary>
    public static string Temporary()
    {
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ", lower = "abcdefghijkmnopqrstuvwxyz", digits = "23456789", symbols = "!@#$%*?";
        var all = upper + lower + digits;
        var chars = new List<char>
        {
            upper[RandomNumberGenerator.GetInt32(upper.Length)], lower[RandomNumberGenerator.GetInt32(lower.Length)],
            digits[RandomNumberGenerator.GetInt32(digits.Length)], symbols[RandomNumberGenerator.GetInt32(symbols.Length)],
        };
        while (chars.Count < 14) chars.Add(all[RandomNumberGenerator.GetInt32(all.Length)]);
        return new string(chars.OrderBy(_ => RandomNumberGenerator.GetInt32(1000)).ToArray());
    }
}

/// <summary>
/// Production start-up: applies database migrations (never drops anything), creates the roles,
/// and – only while the database has no users at all – creates the first admin from configuration.
/// </summary>
public static class ProductionSetup
{
    public static async Task RunAsync(IServiceProvider sp, IConfiguration config, ILogger logger)
    {
        var db = sp.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();

        var rm = sp.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var r in Roles.All)
            if (!await rm.RoleExistsAsync(r)) await rm.CreateAsync(new IdentityRole(r));

        if (await db.Users.AnyAsync()) return;
        var email = config["Bootstrap:AdminEmail"];
        var password = config["Bootstrap:AdminPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("No users exist yet. Set Bootstrap__AdminEmail and Bootstrap__AdminPassword in the app settings and restart to create the first admin.");
            return;
        }
        var um = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var admin = new ApplicationUser
        {
            UserName = email, Email = email, EmailConfirmed = true, MustChangePassword = true,
            FullName = config["Bootstrap:AdminName"] ?? "Administrator",
        };
        var res = await um.CreateAsync(admin, password);
        if (!res.Succeeded)
        {
            logger.LogError("Could not create the first admin: {Errors}", string.Join("; ", res.Errors.Select(e => e.Description)));
            return;
        }
        await um.AddToRoleAsync(admin, Roles.Admin);
        logger.LogInformation("First admin {Email} created. Remove Bootstrap__AdminPassword from the app settings now.", email);
    }
}
