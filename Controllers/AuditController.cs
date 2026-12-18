using Lms.Data;
using Lms.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Lms.Controllers;

[Authorize(Roles = $"{Roles.Admin},{Roles.Moderator},{Roles.ProjectManager}")]
public class AuditController(AppDbContext db, DemoDirectory dir) : Controller
{
    public async Task<IActionResult> Index(string? q)
    {
        var logs = db.AuditLogs.Include(a => a.Submission).ThenInclude(s => s!.Learner).AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
            logs = logs.Where(a => a.Action.Contains(q) || a.Submission!.Title.Contains(q) || a.Submission.Learner!.FullName.Contains(q));
        return View(new AuditVm
        {
            Items = await logs.OrderByDescending(a => a.At).Take(200).ToListAsync(),
            Names = await dir.ByIdAsync(),
            Q = q,
        });
    }
}
