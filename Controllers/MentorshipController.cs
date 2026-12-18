using Lms.Data;
using Lms.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Lms.Controllers;

[Authorize]
public class MentorshipController(AppDbContext db, UserManager<ApplicationUser> um, DemoDirectory dir) : Controller
{
    const string Mentors = $"{Roles.Admin},{Roles.Mentor}";

    public async Task<IActionResult> Index(string? learnerId, string? mentorId)
    {
        var uid = um.GetUserId(User)!;
        var learner = User.IsInRole(Roles.Learner);
        // Mentors land on their own mentees; "all" shows everyone.
        if (mentorId == null && User.IsInRole(Roles.Mentor)) mentorId = uid;
        if (mentorId == "all") mentorId = null;

        var q = db.MentorshipLogs.AsQueryable();
        if (learner) q = q.Where(m => m.LearnerId == uid);
        if (mentorId != null) q = q.Where(m => m.MentorId == mentorId);

        var all = await q.Include(m => m.Learner).OrderByDescending(m => m.Date).ToListAsync();
        var names = await dir.ByIdAsync();
        return View(new MentorshipVm
        {
            Logs = learnerId == null ? all : all.Where(m => m.LearnerId == learnerId).ToList(),
            Mentees = all.GroupBy(m => m.LearnerId).Select(g => new MenteeRow(
                    g.Key, Ui.NameOf(names, g.Key), g.First().MentorId, g.Count(), g.Sum(x => x.DurationMinutes),
                    g.Max(x => x.Date), g.Where(x => x.NextMeeting != null).Max(x => x.NextMeeting), g.First().Wellbeing))
                .OrderBy(r => r.Name).ToList(),
            LearnerId = learnerId, MentorId = mentorId,
            Mentors = (await dir.WithRoleAsync(Roles.Mentor)).ToList(),
            Names = names,
        });
    }

    [Authorize(Roles = Mentors)]
    public async Task<IActionResult> Create(string? learnerId)
    {
        await FillLists();
        return View(new MentorshipForm { LearnerId = learnerId ?? "", NextMeeting = DateTime.Today.AddDays(14) });
    }

    [HttpPost, Authorize(Roles = Mentors)]
    public async Task<IActionResult> Create(MentorshipForm f)
    {
        if (!await db.Enrolments.AnyAsync(e => e.LearnerId == f.LearnerId)) ModelState.AddModelError(nameof(f.LearnerId), "Choose an enrolled learner.");
        if (f.NextMeeting != null && f.NextMeeting < f.Date) ModelState.AddModelError(nameof(f.NextMeeting), "Next meeting must be after this one.");
        if (!ModelState.IsValid) { await FillLists(); return View(f); }

        db.MentorshipLogs.Add(new MentorshipLog
        {
            MentorId = um.GetUserId(User)!, LearnerId = f.LearnerId, Date = f.Date.Date, DurationMinutes = f.DurationMinutes,
            Mode = f.Mode, Topics = f.Topics, Notes = f.Notes, ActionItems = f.ActionItems, Wellbeing = f.Wellbeing, NextMeeting = f.NextMeeting,
        });
        await db.SaveChangesAsync();
        TempData["Flash"] = "Mentorship session logged.";
        return RedirectToAction(nameof(Index), new { learnerId = f.LearnerId });
    }

    async Task FillLists() =>
        ViewBag.Learners = (await dir.WithRoleAsync(Roles.Learner)).OrderBy(u => u.FullName).ToList();
}
