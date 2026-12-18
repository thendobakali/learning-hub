using System.ComponentModel.DataAnnotations;
using Lms.Data;
using Lms.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Lms.Controllers;

public class ProgrammeForm
{
    public int Id { get; set; }
    [Required, StringLength(30), Display(Name = "Code (e.g. NQF4-BA)")] public string Code { get; set; } = "";
    [Required, StringLength(150)] public string Name { get; set; } = "";
    [StringLength(1000)] public string? Description { get; set; }
}

public class CohortForm
{
    public int Id { get; set; }
    [Display(Name = "Programme")] public int ProgrammeId { get; set; }
    [Required, StringLength(100), Display(Name = "Cohort name")] public string Name { get; set; } = "";
    [DataType(DataType.Date), Display(Name = "Start date")] public DateTime StartDate { get; set; } = DateTime.Today;
    [Display(Name = "Facilitator")] public string? FacilitatorId { get; set; }
    [Display(Name = "Assessor")] public string? AssessorId { get; set; }
}

/// <summary>Admin / project manager: create programmes and cohorts, and enrol learners.</summary>
[Authorize(Roles = $"{Roles.Admin},{Roles.ProjectManager}")]
public class CohortsAdminController(AppDbContext db, DemoDirectory dir) : Controller
{
    public IActionResult NewProgramme() => View("Programme", new ProgrammeForm());

    public async Task<IActionResult> EditProgramme(int id)
    {
        var p = await db.Programmes.FindAsync(id);
        return p == null ? NotFound() : View("Programme", new ProgrammeForm { Id = p.Id, Code = p.Code, Name = p.Name, Description = p.Description });
    }

    [HttpPost]
    public async Task<IActionResult> SaveProgramme(ProgrammeForm f)
    {
        if (await db.Programmes.AnyAsync(p => p.Code == f.Code && p.Id != f.Id)) ModelState.AddModelError(nameof(f.Code), "Another programme already uses this code.");
        if (!ModelState.IsValid) return View("Programme", f);
        var p = f.Id == 0 ? db.Programmes.Add(new Programme()).Entity : await db.Programmes.FindAsync(f.Id);
        if (p == null) return NotFound();
        p.Code = f.Code.Trim(); p.Name = f.Name.Trim(); p.Description = f.Description;
        await db.SaveChangesAsync();
        TempData["Flash"] = $"{p.Name} saved." + (f.Id == 0 ? " Add its modules on the course page, then create a cohort." : "");
        return RedirectToAction("Details", "Courses", new { id = p.Id });
    }

    public async Task<IActionResult> NewCohort(int? programmeId) { await Lists(); return View("Cohort", new CohortForm { ProgrammeId = programmeId ?? 0 }); }

    public async Task<IActionResult> EditCohort(int id)
    {
        var c = await db.Cohorts.FindAsync(id);
        if (c == null) return NotFound();
        await Lists();
        return View("Cohort", new CohortForm { Id = c.Id, ProgrammeId = c.ProgrammeId, Name = c.Name, StartDate = c.StartDate, FacilitatorId = c.FacilitatorId, AssessorId = c.AssessorId });
    }

    [HttpPost]
    public async Task<IActionResult> SaveCohort(CohortForm f)
    {
        if (!await db.Programmes.AnyAsync(p => p.Id == f.ProgrammeId)) ModelState.AddModelError(nameof(f.ProgrammeId), "Choose a programme.");
        if (f.FacilitatorId != null && !(await dir.WithRoleAsync(Roles.Facilitator)).Any(u => u.Id == f.FacilitatorId)) ModelState.AddModelError(nameof(f.FacilitatorId), "Choose a facilitator.");
        if (f.AssessorId != null && !(await dir.WithRoleAsync(Roles.Assessor)).Any(u => u.Id == f.AssessorId)) ModelState.AddModelError(nameof(f.AssessorId), "Choose an assessor.");
        if (!ModelState.IsValid) { await Lists(); return View("Cohort", f); }
        var c = f.Id == 0 ? db.Cohorts.Add(new Cohort()).Entity : await db.Cohorts.FindAsync(f.Id);
        if (c == null) return NotFound();
        c.ProgrammeId = f.ProgrammeId; c.Name = f.Name.Trim(); c.StartDate = f.StartDate.Date; c.FacilitatorId = f.FacilitatorId; c.AssessorId = f.AssessorId;
        await db.SaveChangesAsync();
        TempData["Flash"] = $"{c.Name} saved." + (f.Id == 0 ? " Now enrol its learners." : "");
        return RedirectToAction("Details", "Cohorts", new { id = c.Id });
    }

    [HttpPost]
    public async Task<IActionResult> Enrol(int cohortId, List<string> learnerIds)
    {
        var learners = (await dir.WithRoleAsync(Roles.Learner)).Select(u => u.Id).ToHashSet();
        var already = await db.Enrolments.Where(e => e.CohortId == cohortId).Select(e => e.LearnerId).ToListAsync();
        var add = learnerIds.Where(id => learners.Contains(id) && !already.Contains(id)).Distinct().ToList();
        db.Enrolments.AddRange(add.Select(id => new Enrolment { CohortId = cohortId, LearnerId = id }));
        await db.SaveChangesAsync();
        TempData["Flash"] = add.Count == 0 ? "No learners selected." : $"{add.Count} learner(s) enrolled.";
        return RedirectToAction("Details", "Cohorts", new { id = cohortId });
    }

    [HttpPost]
    public async Task<IActionResult> Unenrol(int cohortId, string learnerId)
    {
        await db.Enrolments.Where(e => e.CohortId == cohortId && e.LearnerId == learnerId).ExecuteDeleteAsync();
        TempData["Flash"] = "Learner removed from the cohort. Their past submissions and records are kept.";
        return RedirectToAction("Details", "Cohorts", new { id = cohortId });
    }

    async Task Lists()
    {
        ViewBag.Programmes = await db.Programmes.OrderBy(p => p.Name).ToListAsync();
        ViewBag.Facilitators = await dir.WithRoleAsync(Roles.Facilitator);
        ViewBag.Assessors = await dir.WithRoleAsync(Roles.Assessor);
    }
}
