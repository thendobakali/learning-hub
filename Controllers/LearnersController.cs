using Lms.Data;
using Lms.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Lms.Controllers;

/// <summary>One place to see a learner's whole picture: submissions, attendance, behaviour and mentorship.</summary>
[Authorize]
public class LearnersController(AppDbContext db, UserManager<ApplicationUser> um, DemoDirectory dir) : Controller
{
    public async Task<IActionResult> Index(string? filter)
    {
        if (User.IsInRole(Roles.Learner)) return RedirectToAction(nameof(Me));
        var learners = (await dir.WithRoleAsync(Roles.Learner)).ToList();
        var enrol = await db.Enrolments.Select(e => new { e.LearnerId, e.Cohort!.Name }).ToListAsync();
        var att = await db.Attendance.Select(a => new { a.LearnerId, a.Status }).ToListAsync();
        var subs = await db.Submissions.Select(s => new { s.LearnerId, s.Status, s.Outcome }).ToListAsync();
        var beh = await db.BehaviourReports.Select(b => new { b.LearnerId, b.Type, b.Resolved }).ToListAsync();
        var men = await db.MentorshipLogs.Select(m => new { m.LearnerId, m.Date, m.MentorId }).ToListAsync();

        var rows = learners.Select(l => new LearnerSummary(
            l.Id, l.FullName, l.Email,
            string.Join(", ", enrol.Where(e => e.LearnerId == l.Id).Select(e => e.Name)),
            Ui.Rate(att.Where(a => a.LearnerId == l.Id).Select(a => a.Status)),
            subs.Count(s => s.LearnerId == l.Id),
            subs.Count(s => s.LearnerId == l.Id && s.Status == SubmissionStatus.Verified && s.Outcome == Outcome.Competent),
            beh.Count(b => b.LearnerId == l.Id && !b.Resolved && b.Type != BehaviourType.Commendation),
            beh.Count(b => b.LearnerId == l.Id && b.Type == BehaviourType.Commendation),
            men.Where(m => m.LearnerId == l.Id).Select(m => (DateTime?)m.Date).Max(),
            men.Where(m => m.LearnerId == l.Id).OrderByDescending(m => m.Date).Select(m => m.MentorId).FirstOrDefault()))
            .OrderByDescending(r => r.AtRisk).ThenBy(r => r.Name).ToList();
        if (filter == "risk") rows = rows.Where(r => r.AtRisk).ToList();
        ViewBag.Filter = filter;
        ViewBag.Names = await dir.ByIdAsync();
        return View(rows);
    }

    public IActionResult Me() => User.IsInRole(Roles.Learner)
        ? RedirectToAction(nameof(Details), new { id = um.GetUserId(User) })
        : RedirectToAction(nameof(Index));

    public async Task<IActionResult> Details(string id)
    {
        if (User.IsInRole(Roles.Learner) && id != um.GetUserId(User)) return Forbid();
        var l = await db.Users.FindAsync(id);
        if (l == null || !await db.Enrolments.AnyAsync(e => e.LearnerId == id)) return NotFound();
        var cohortIds = await db.Enrolments.Where(e => e.LearnerId == id).Select(e => e.CohortId).ToListAsync();
        return View(new LearnerProfileVm
        {
            Learner = l,
            Cohorts = await db.Cohorts.Include(c => c.Programme).Where(c => cohortIds.Contains(c.Id)).OrderBy(c => c.StartDate).ToListAsync(),
            Submissions = await db.Submissions.Include(s => s.Cohort).Where(s => s.LearnerId == id).OrderByDescending(s => s.SubmittedOn).ToListAsync(),
            Attendance = await db.Attendance.Include(a => a.ClassSession).Where(a => a.LearnerId == id).OrderByDescending(a => a.ClassSession!.Start).ToListAsync(),
            Behaviour = await db.BehaviourReports.Where(b => b.LearnerId == id).OrderByDescending(b => b.Date).ToListAsync(),
            Mentorship = await db.MentorshipLogs.Where(m => m.LearnerId == id).OrderByDescending(m => m.Date).ToListAsync(),
            Upcoming = await db.ClassSessions.Include(s => s.Cohort).Where(s => cohortIds.Contains(s.CohortId) && s.Start >= DateTime.Now).OrderBy(s => s.Start).Take(4).ToListAsync(),
            Names = await dir.ByIdAsync(),
        });
    }
}
