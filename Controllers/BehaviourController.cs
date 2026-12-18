using Lms.Data;
using Lms.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Lms.Controllers;

[Authorize]
public class BehaviourController(AppDbContext db, UserManager<ApplicationUser> um, DemoDirectory dir) : Controller
{
    const string Reporters = $"{Roles.Admin},{Roles.Facilitator},{Roles.Mentor},{Roles.ProjectManager}";

    public async Task<IActionResult> Index(BehaviourType? type, string? state, string? learnerId)
    {
        var q = db.BehaviourReports.AsQueryable();
        if (User.IsInRole(Roles.Learner)) { var uid = um.GetUserId(User); q = q.Where(r => r.LearnerId == uid); learnerId = null; }
        if (learnerId != null) q = q.Where(r => r.LearnerId == learnerId);

        var counts = await q.GroupBy(r => r.Type).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        var open = await q.CountAsync(r => !r.Resolved);
        if (type != null) q = q.Where(r => r.Type == type);
        if (state == "open") q = q.Where(r => !r.Resolved);
        if (state == "resolved") q = q.Where(r => r.Resolved && r.Type != BehaviourType.Commendation);

        return View(new BehaviourVm
        {
            Items = await q.Include(r => r.Learner).Include(r => r.Cohort).OrderBy(r => r.Resolved).ThenByDescending(r => r.Date).ToListAsync(),
            Counts = counts, Open = open, Type = type, State = state, LearnerId = learnerId,
            Learners = (await dir.WithRoleAsync(Roles.Learner)).OrderBy(u => u.FullName).ToList(),
            Names = await dir.ByIdAsync(),
        });
    }

    [Authorize(Roles = Reporters)]
    public async Task<IActionResult> Create(string? learnerId, BehaviourType? type)
    {
        await FillLists();
        return View(new BehaviourForm { LearnerId = learnerId ?? "", Type = type ?? BehaviourType.Concern });
    }

    [HttpPost, Authorize(Roles = Reporters)]
    public async Task<IActionResult> Create(BehaviourForm f)
    {
        if (!await db.Enrolments.AnyAsync(e => e.LearnerId == f.LearnerId)) ModelState.AddModelError(nameof(f.LearnerId), "Choose an enrolled learner.");
        if (f.Date > DateTime.Today) ModelState.AddModelError(nameof(f.Date), "The date can't be in the future.");
        if (!ModelState.IsValid) { await FillLists(); return View(f); }

        var cohortId = await db.Enrolments.Where(e => e.LearnerId == f.LearnerId)
            .OrderBy(e => e.Cohort!.StartDate > DateTime.Today).ThenByDescending(e => e.Cohort!.StartDate).Select(e => (int?)e.CohortId).FirstOrDefaultAsync();
        db.BehaviourReports.Add(new BehaviourReport
        {
            LearnerId = f.LearnerId, CohortId = cohortId, ReportedById = um.GetUserId(User), Date = f.Date.Date,
            Type = f.Type, Category = f.Category, Severity = f.Type == BehaviourType.Commendation ? Severity.Low : f.Severity,
            Description = f.Description, ActionTaken = f.ActionTaken, Resolved = f.Type == BehaviourType.Commendation,
        });
        await db.SaveChangesAsync();
        TempData["Flash"] = f.Type == BehaviourType.Commendation ? "Commendation recorded." : $"{f.Type} report logged and left open for follow-up.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, Authorize(Roles = Reporters)]
    public async Task<IActionResult> Resolve(int id, string resolution)
    {
        var r = await db.BehaviourReports.FindAsync(id);
        if (r == null) return NotFound();
        r.Resolved = true; r.Resolution = resolution; r.ResolvedById = um.GetUserId(User); r.ResolvedOn = DateTime.Today;
        await db.SaveChangesAsync();
        TempData["Flash"] = "Report marked as resolved.";
        return RedirectToAction(nameof(Index));
    }

    async Task FillLists() =>
        ViewBag.Learners = (await dir.WithRoleAsync(Roles.Learner)).OrderBy(u => u.FullName).ToList();
}
