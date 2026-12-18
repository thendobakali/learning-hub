using System.ComponentModel.DataAnnotations;
using Lms.Data;
using Lms.Infrastructure;
using Lms.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Lms.Controllers;

public class UserForm
{
    public string? Id { get; set; }
    [Required, StringLength(100), Display(Name = "Full name")] public string FullName { get; set; } = "";
    [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = "";
    public List<string> Roles { get; set; } = new();
    [Display(Name = "Account enabled")] public bool Enabled { get; set; } = true;
}

public record UserRow(string Id, string FullName, string Email, string[] Roles, bool Disabled, bool LockedOut, bool MustChangePassword);

/// <summary>Admin: create staff and learner accounts, set roles, reset passwords, disable accounts.</summary>
[Authorize(Roles = Roles.Admin)]
public class UsersController(AppDbContext db, UserManager<ApplicationUser> um, IConfiguration config) : Controller
{
    bool Demo => config.GetValue<bool>("DemoMode");

    public async Task<IActionResult> Index(string? q, string? role)
    {
        var users = db.Users.AsQueryable();
        if (!string.IsNullOrWhiteSpace(q)) users = users.Where(u => u.FullName.Contains(q) || u.Email!.Contains(q));
        var list = await users.OrderBy(u => u.FullName).ToListAsync();
        var roles = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id select new { ur.UserId, r.Name }).ToListAsync();
        var rows = list.Select(u => new UserRow(u.Id, u.FullName, u.Email!,
                roles.Where(r => r.UserId == u.Id).Select(r => r.Name!).OrderBy(r => Array.IndexOf(Models.Roles.All, r)).ToArray(),
                u.LockoutEnd == DateTimeOffset.MaxValue, u.LockoutEnd > DateTimeOffset.UtcNow && u.LockoutEnd != DateTimeOffset.MaxValue, u.MustChangePassword))
            .Where(r => role == null || r.Roles.Contains(role)).ToList();
        ViewBag.Q = q; ViewBag.Role = role;
        ViewBag.Counts = Models.Roles.All.ToDictionary(r => r, r => roles.Count(x => x.Name == r));
        return View(rows);
    }

    public IActionResult Create(string? role) => View("Edit", new UserForm { Roles = role != null ? [role] : [] });

    [HttpPost]
    public async Task<IActionResult> Create(UserForm f)
    {
        Validate(f);
        if (await um.FindByEmailAsync(f.Email) != null) ModelState.AddModelError(nameof(f.Email), "There is already an account with this email.");
        if (!ModelState.IsValid) return View("Edit", f);

        var user = new ApplicationUser { UserName = f.Email.Trim(), Email = f.Email.Trim(), EmailConfirmed = true, FullName = f.FullName.Trim(), MustChangePassword = !Demo };
        var password = Passwords.Temporary();
        var res = Demo ? await um.CreateAsync(user) : await um.CreateAsync(user, password);
        if (!res.Succeeded) { foreach (var e in res.Errors) ModelState.AddModelError("", e.Description); return View("Edit", f); }
        await um.AddToRolesAsync(user, f.Roles);
        return ShowPassword(user, Demo ? null : password, created: true);
    }

    public async Task<IActionResult> Edit(string id)
    {
        var u = await um.FindByIdAsync(id);
        if (u == null) return NotFound();
        return View(new UserForm { Id = u.Id, FullName = u.FullName, Email = u.Email!, Roles = (await um.GetRolesAsync(u)).ToList(), Enabled = u.LockoutEnd != DateTimeOffset.MaxValue });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(UserForm f)
    {
        var u = await um.FindByIdAsync(f.Id ?? "");
        if (u == null) return NotFound();
        Validate(f);
        var other = await um.FindByEmailAsync(f.Email);
        if (other != null && other.Id != u.Id) ModelState.AddModelError(nameof(f.Email), "There is already an account with this email.");
        var self = u.Id == um.GetUserId(User);
        if (self && (!f.Roles.Contains(Models.Roles.Admin) || !f.Enabled))
            ModelState.AddModelError("", "You can't remove your own admin role or disable your own account.");
        if (!ModelState.IsValid) return View(f);

        u.FullName = f.FullName.Trim();
        if (!string.Equals(u.Email, f.Email.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            await um.SetEmailAsync(u, f.Email.Trim());
            await um.SetUserNameAsync(u, f.Email.Trim());
            u.EmailConfirmed = true;
        }
        u.LockoutEnd = f.Enabled ? null : DateTimeOffset.MaxValue;
        await um.UpdateAsync(u);
        var current = await um.GetRolesAsync(u);
        await um.RemoveFromRolesAsync(u, current.Except(f.Roles));
        await um.AddToRolesAsync(u, f.Roles.Except(current));
        await um.UpdateSecurityStampAsync(u);   // signs them out of other sessions so new roles apply
        TempData["Flash"] = $"{u.FullName} saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> ResetPassword(string id)
    {
        if (Demo) { TempData["Flash"] = "Passwords aren't used in demo mode."; return RedirectToAction(nameof(Index)); }
        var u = await um.FindByIdAsync(id);
        if (u == null) return NotFound();
        var password = Passwords.Temporary();
        await um.RemovePasswordAsync(u);
        var res = await um.AddPasswordAsync(u, password);
        if (!res.Succeeded) { TempData["Flash"] = string.Join(" ", res.Errors.Select(e => e.Description)); return RedirectToAction(nameof(Index)); }
        u.MustChangePassword = true;
        u.LockoutEnd = u.LockoutEnd == DateTimeOffset.MaxValue ? u.LockoutEnd : null;   // clear a temporary lock-out, keep a disable
        await um.ResetAccessFailedCountAsync(u);
        await um.UpdateAsync(u);
        await um.UpdateSecurityStampAsync(u);
        return ShowPassword(u, password, created: false);
    }

    /// <summary>The temporary password is shown once, here, and never stored in readable form.</summary>
    IActionResult ShowPassword(ApplicationUser u, string? password, bool created)
    {
        Response.Headers.CacheControl = "no-store";   // keep the temporary password out of browser caches
        ViewBag.Created = created;
        ViewBag.Password = password;
        return View("Credentials", u);
    }

    void Validate(UserForm f)
    {
        f.Roles = f.Roles.Where(r => Models.Roles.All.Contains(r)).Distinct().ToList();
        if (f.Roles.Count == 0) ModelState.AddModelError(nameof(f.Roles), "Choose at least one role.");
        if (f.Roles.Contains(Models.Roles.Learner) && f.Roles.Count > 1)
            ModelState.AddModelError(nameof(f.Roles), "A learner account can't also have a staff role – create a separate staff account.");
    }
}
