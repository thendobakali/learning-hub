using Lms.Data;
using Lms.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Lms.Controllers;

[Authorize]
public class AttendanceController(AppDbContext db, UserManager<ApplicationUser> um, DemoDirectory dir) : Controller
{
    public async Task<IActionResult> Index(int? cohortId)
    {
        var vm = new AttendanceVm { CohortId = cohortId, Names = await dir.ByIdAsync() };
        var uid = um.GetUserId(User)!;

        if (User.IsInRole(Roles.Learner))
        {
            vm.MyRecords = await db.Attendance.Include(a => a.ClassSession).ThenInclude(s => s!.Cohort)
                .Where(a => a.LearnerId == uid).OrderByDescending(a => a.ClassSession!.Start).ToListAsync();
            vm.OverallRate = Ui.Rate(vm.MyRecords.Select(a => a.Status));
            return View("Mine", vm);
        }

        vm.Cohorts = await db.Cohorts.OrderBy(c => c.Name).ToListAsync();
        var records = db.Attendance.AsQueryable();
        var sessions = db.ClassSessions.Include(s => s.Cohort).AsQueryable();
        if (cohortId != null) { records = records.Where(a => a.ClassSession!.CohortId == cohortId); sessions = sessions.Where(s => s.CohortId == cohortId); }

        var raw = await records.Select(a => new { a.LearnerId, a.Status, Cohort = a.ClassSession!.Cohort!.Name }).ToListAsync();
        vm.OverallRate = Ui.Rate(raw.Select(r => r.Status));
        vm.Rows = raw.GroupBy(r => new { r.LearnerId, r.Cohort }).Select(g => new AttendanceRow(
                g.Key.LearnerId, Ui.NameOf(vm.Names, g.Key.LearnerId), g.Key.Cohort,
                g.Count(x => x.Status == AttendanceStatus.Present), g.Count(x => x.Status == AttendanceStatus.Late),
                g.Count(x => x.Status == AttendanceStatus.Absent), g.Count(x => x.Status == AttendanceStatus.Excused),
                Ui.Rate(g.Select(x => x.Status))))
            .OrderBy(r => r.Rate ?? 101).ThenBy(r => r.Name).ToList();

        var now = DateTime.Now;
        vm.Outstanding = await sessions.Where(s => s.Start <= now && !s.Attendance.Any()).OrderByDescending(s => s.Start).ToListAsync();
        vm.Recent = await sessions.Include(s => s.Attendance).Where(s => s.Start <= now && s.Attendance.Any())
            .OrderByDescending(s => s.Start).Take(8).ToListAsync();
        return View(vm);
    }

    /// <summary>The register for one class: session details + every enrolled learner.</summary>
    public async Task<IActionResult> Register(int id)
    {
        var s = await db.ClassSessions.Include(x => x.Cohort).ThenInclude(c => c!.Programme).FirstOrDefaultAsync(x => x.Id == id);
        if (s == null) return NotFound();
        var uid = um.GetUserId(User)!;
        if (User.IsInRole(Roles.Learner) && !await db.Enrolments.AnyAsync(e => e.LearnerId == uid && e.CohortId == s.CohortId)) return Forbid();

        var learnerIds = await db.Enrolments.Where(e => e.CohortId == s.CohortId).Select(e => e.LearnerId).ToListAsync();
        if (User.IsInRole(Roles.Learner)) learnerIds = [uid];
        return View(new RegisterVm
        {
            Session = s,
            Learners = await db.Users.Where(u => learnerIds.Contains(u.Id)).OrderBy(u => u.FullName).ToListAsync(),
            Records = await db.Attendance.Where(a => a.ClassSessionId == id).ToDictionaryAsync(a => a.LearnerId),
            Names = await dir.ByIdAsync(),
            CanEdit = Ui.CanTakeRegister(User) && s.Start <= DateTime.Now.AddHours(1),
        });
    }

    [HttpPost, Authorize(Roles = $"{Roles.Admin},{Roles.Facilitator}")]
    public async Task<IActionResult> Register(int id, Dictionary<string, AttendanceStatus> status, Dictionary<string, string?> note)
    {
        var s = await db.ClassSessions.FindAsync(id);
        if (s == null) return NotFound();
        if (s.Start > DateTime.Now.AddHours(1)) return BadRequest("Registers open when the class starts.");
        var enrolled = await db.Enrolments.Where(e => e.CohortId == s.CohortId).Select(e => e.LearnerId).ToListAsync();
        var existing = await db.Attendance.Where(a => a.ClassSessionId == id).ToDictionaryAsync(a => a.LearnerId);
        var uid = um.GetUserId(User);
        foreach (var (learnerId, st) in status.Where(kv => enrolled.Contains(kv.Key)))
        {
            if (!existing.TryGetValue(learnerId, out var rec))
                db.Attendance.Add(rec = new AttendanceRecord { ClassSessionId = id, LearnerId = learnerId });
            rec.Status = st;
            rec.Note = note.GetValueOrDefault(learnerId) is { Length: > 0 } n ? n.Trim() : null;
            rec.RecordedById = uid; rec.RecordedAt = DateTime.UtcNow;
        }
        await db.SaveChangesAsync();
        TempData["Flash"] = $"Register saved for “{s.Title}” – {status.Count(kv => kv.Value is AttendanceStatus.Present or AttendanceStatus.Late)} of {status.Count} attended.";
        return RedirectToAction(nameof(Register), new { id });
    }
}
