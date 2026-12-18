using Lms.Data;
using Lms.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Lms.Controllers;

[Authorize(Roles = $"{Roles.Admin},{Roles.Facilitator},{Roles.Assessor},{Roles.Moderator},{Roles.Mentor},{Roles.ProjectManager}")]
public class CohortsController(AppDbContext db, DemoDirectory dir) : Controller
{
    public async Task<IActionResult> Index()
    {
        ViewBag.Programmes = await db.Programmes.OrderBy(p => p.Name).ToListAsync();
        var rows = await db.Cohorts.OrderBy(c => c.StartDate).Select(c => new CohortProgress(
            c.Id, c.Name, c.Programme!.Name, c.StartDate,
            db.Enrolments.Count(e => e.CohortId == c.Id),
            db.Submissions.Count(s => s.CohortId == c.Id),
            db.Submissions.Count(s => s.CohortId == c.Id && s.Status == SubmissionStatus.Verified),
            db.Submissions.Count(s => s.CohortId == c.Id && s.Status == SubmissionStatus.Verified && s.Outcome == Outcome.Competent))).ToListAsync();
        return View(rows);
    }

    public async Task<IActionResult> Details(int id)
    {
        var c = await db.Cohorts.Include(x => x.Programme).FirstOrDefaultAsync(x => x.Id == id);
        if (c == null) return NotFound();
        var subs = await db.Submissions.Include(s => s.Learner).Where(s => s.CohortId == id).OrderByDescending(s => s.SubmittedOn).ToListAsync();
        var learnerIds = await db.Enrolments.Where(e => e.CohortId == id).Select(e => e.LearnerId).ToListAsync();
        var learners = await db.Users.Where(u => learnerIds.Contains(u.Id)).OrderBy(u => u.FullName).ToListAsync();
        ViewBag.Available = (await dir.WithRoleAsync(Roles.Learner)).Where(u => !learnerIds.Contains(u.Id)).ToList();
        ViewBag.Names = await dir.ByIdAsync();
        return View(new CohortDetailsVm
        {
            Cohort = c,
            Submissions = subs,
            Learners = learners.Select(u =>
            {
                var mine = subs.Where(s => s.LearnerId == u.Id).ToList();
                return new LearnerRow(u.Id, u.FullName, u.Email!, mine.Count,
                    mine.Count(s => s.Status == SubmissionStatus.Verified),
                    mine.Count(s => s.Status == SubmissionStatus.Verified && s.Outcome == Outcome.Competent),
                    mine.Count(s => s.Status != SubmissionStatus.Verified));
            }).ToList(),
        });
    }
}
