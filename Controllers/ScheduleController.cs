using Lms.Data;
using Lms.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Lms.Controllers;

[Authorize]
public class ScheduleController(AppDbContext db, UserManager<ApplicationUser> um, DemoDirectory dir) : Controller
{
    const string Planners = $"{Roles.Admin},{Roles.Facilitator},{Roles.ProjectManager}";

    public async Task<IActionResult> Index(DateTime? week, int? cohortId)
    {
        var day = (week ?? DateTime.Today).Date;
        var monday = day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
        var q = Scoped();
        if (cohortId != null) q = q.Where(s => s.CohortId == cohortId);

        var sessions = await q.Include(s => s.Cohort).Include(s => s.Attendance)
            .Where(s => s.Start >= monday && s.Start < monday.AddDays(7)).OrderBy(s => s.Start).ToListAsync();
        var days = Enumerable.Range(0, 7).Select(i => monday.AddDays(i))
            .Where(d => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) || sessions.Any(s => s.Start.Date == d)).ToList();

        return View(new ScheduleVm
        {
            Monday = monday, Days = days, Sessions = sessions, CohortId = cohortId,
            Upcoming = await q.Include(s => s.Cohort).Where(s => s.Start >= DateTime.Now).OrderBy(s => s.Start).Take(6).ToListAsync(),
            Cohorts = await ScopedCohorts().OrderBy(c => c.Name).ToListAsync(),
            Names = await dir.ByIdAsync(),
        });
    }

    [Authorize(Roles = Planners)]
    public async Task<IActionResult> Create(int? cohortId, DateTime? date)
    {
        await FillLists();
        var f = new SessionForm { CohortId = cohortId ?? 0, FacilitatorId = User.IsInRole(Roles.Facilitator) ? um.GetUserId(User) : null };
        if (date != null) f.Date = date.Value.Date;
        return View("Edit", f);
    }

    [HttpPost, Authorize(Roles = Planners)]
    public async Task<IActionResult> Create(SessionForm f)
    {
        var occurrences = Enumerable.Range(0, f.RepeatWeeks).Select(w => f.Date.Date.AddDays(7 * w)).ToList();
        foreach (var d in occurrences) await CheckClashes(f, d.Add(f.StartTime), d.Add(f.EndTime), null);
        if (!ModelState.IsValid) { await FillLists(); return View("Edit", f); }

        foreach (var d in occurrences)
            db.ClassSessions.Add(Apply(new ClassSession(), f, d));
        await db.SaveChangesAsync();
        TempData["Flash"] = occurrences.Count == 1 ? $"Class “{f.Title}” scheduled." : $"{occurrences.Count} weekly classes “{f.Title}” scheduled.";
        return RedirectToAction(nameof(Index), new { week = f.Date.ToString("yyyy-MM-dd") });
    }

    [Authorize(Roles = Planners)]
    public async Task<IActionResult> Edit(int id)
    {
        var s = await db.ClassSessions.FindAsync(id);
        if (s == null) return NotFound();
        await FillLists();
        return View(new SessionForm
        {
            Id = s.Id, CohortId = s.CohortId, Title = s.Title, Topic = s.Topic, Date = s.Start.Date,
            StartTime = s.Start.TimeOfDay, EndTime = s.End.TimeOfDay, Venue = s.Venue, Mode = s.Mode, FacilitatorId = s.FacilitatorId,
        });
    }

    [HttpPost, Authorize(Roles = Planners)]
    public async Task<IActionResult> Edit(int id, SessionForm f)
    {
        var s = await db.ClassSessions.FindAsync(id);
        if (s == null) return NotFound();
        f.Id = id; f.RepeatWeeks = 1;
        await CheckClashes(f, f.Date.Date.Add(f.StartTime), f.Date.Date.Add(f.EndTime), id);
        if (!ModelState.IsValid) { await FillLists(); return View(f); }
        Apply(s, f, f.Date.Date);
        await db.SaveChangesAsync();
        TempData["Flash"] = "Class updated.";
        return RedirectToAction("Register", "Attendance", new { id });
    }

    [HttpPost, Authorize(Roles = Planners)]
    public async Task<IActionResult> Delete(int id)
    {
        var s = await db.ClassSessions.FindAsync(id);
        if (s == null) return NotFound();
        db.ClassSessions.Remove(s);
        await db.SaveChangesAsync();
        TempData["Flash"] = $"Class “{s.Title}” on {s.Start:dd MMM} was cancelled.";
        return RedirectToAction(nameof(Index), new { week = s.Start.ToString("yyyy-MM-dd") });
    }

    // ----- helpers -----
    IQueryable<ClassSession> Scoped()
    {
        var q = db.ClassSessions.AsQueryable();
        if (!User.IsInRole(Roles.Learner)) return q;
        var uid = um.GetUserId(User);
        return q.Where(s => db.Enrolments.Any(e => e.LearnerId == uid && e.CohortId == s.CohortId));
    }

    IQueryable<Cohort> ScopedCohorts()
    {
        if (!User.IsInRole(Roles.Learner)) return db.Cohorts;
        var uid = um.GetUserId(User);
        return db.Cohorts.Where(c => db.Enrolments.Any(e => e.LearnerId == uid && e.CohortId == c.Id));
    }

    async Task FillLists()
    {
        ViewBag.Cohorts = await db.Cohorts.Include(c => c.Programme).OrderBy(c => c.Name).ToListAsync();
        ViewBag.Facilitators = (await dir.WithRoleAsync(Roles.Facilitator)).ToList();
    }

    static ClassSession Apply(ClassSession s, SessionForm f, DateTime date)
    {
        s.CohortId = f.CohortId; s.Title = f.Title; s.Topic = f.Topic; s.Venue = f.Venue; s.Mode = f.Mode;
        s.FacilitatorId = string.IsNullOrEmpty(f.FacilitatorId) ? null : f.FacilitatorId;
        s.Start = date.Add(f.StartTime); s.End = date.Add(f.EndTime);
        return s;
    }

    /// <summary>The scheduler refuses double-booking a cohort, a facilitator or a physical venue.</summary>
    async Task CheckClashes(SessionForm f, DateTime start, DateTime end, int? ignoreId)
    {
        if (end <= start) { ModelState.AddModelError(nameof(f.EndTime), "End time must be after the start time."); return; }
        if (!await db.Cohorts.AnyAsync(c => c.Id == f.CohortId)) { ModelState.AddModelError(nameof(f.CohortId), "Choose a cohort."); return; }
        var overlapping = await db.ClassSessions.Include(s => s.Cohort)
            .Where(s => s.Id != ignoreId && s.Start < end && s.End > start).ToListAsync();
        var names = await dir.ByIdAsync();
        foreach (var o in overlapping)
        {
            var when = $"{o.Start:ddd dd MMM HH:mm}–{o.End:HH:mm}";
            if (o.CohortId == f.CohortId)
                ModelState.AddModelError("", $"Clash: {o.Cohort?.Name} already has “{o.Title}” on {when}.");
            else if (!string.IsNullOrEmpty(f.FacilitatorId) && o.FacilitatorId == f.FacilitatorId)
                ModelState.AddModelError("", $"Clash: {Ui.NameOf(names, o.FacilitatorId)} is facilitating “{o.Title}” ({o.Cohort?.Name}) on {when}.");
            else if (f.Mode != DeliveryMode.Online && o.Mode != DeliveryMode.Online && string.Equals(o.Venue.Trim(), f.Venue?.Trim(), StringComparison.OrdinalIgnoreCase))
                ModelState.AddModelError("", $"Clash: {o.Venue} is booked for “{o.Title}” on {when}.");
        }
    }
}
