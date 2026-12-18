using Lms.Data;
using Lms.Infrastructure;
using Lms.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Lms.Controllers;

[Authorize]
public class SubmissionsController(AppDbContext db, UserManager<ApplicationUser> um, DemoDirectory dir, CourseAccess access) : Controller
{
    /// <summary>
    /// Learners see their own work. Assessors/facilitators default to "mine" (cohorts they assess or facilitate);
    /// managers and moderators see everything.
    /// </summary>
    public async Task<IActionResult> Index(SubmissionStatus? status, int? cohortId, string? q, int? materialId, string? scope)
    {
        var uid = um.GetUserId(User);
        var learner = User.IsInRole(Roles.Learner);
        var canSeeAll = CourseAccess.IsManager(User) || User.IsInRole(Roles.Moderator) || User.IsInRole(Roles.Mentor);
        var showScope = !learner && !canSeeAll;
        scope = showScope ? (scope == "all" ? "all" : "mine") : null;

        var f = db.Submissions.AsQueryable();
        if (learner) f = f.Where(s => s.LearnerId == uid);
        if (scope == "mine") f = User.IsInRole(Roles.Assessor) ? f.Where(s => s.Cohort!.AssessorId == uid) : f.Where(s => s.Cohort!.FacilitatorId == uid);
        if (cohortId != null) f = f.Where(s => s.CohortId == cohortId);
        if (materialId != null) f = f.Where(s => s.MaterialId == materialId);
        if (!string.IsNullOrWhiteSpace(q)) f = f.Where(s => s.Title.Contains(q) || s.Learner!.FullName.Contains(q));

        var counts = await f.GroupBy(s => s.Status).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        if (status != null) f = f.Where(s => s.Status == status);

        var cohorts = learner || scope == "mine"
            ? await access.MyCohorts(User).OrderBy(c => c.Name).ToListAsync()
            : await db.Cohorts.OrderBy(c => c.Name).ToListAsync();

        return View(new SubmissionListVm
        {
            Items = await f.Include(s => s.Learner).Include(s => s.Cohort).ThenInclude(c => c!.Programme).Include(s => s.Material)
                .OrderBy(s => s.Status == SubmissionStatus.Submitted || s.Status == SubmissionStatus.Overturned ? 0 : 1)
                .ThenByDescending(s => s.SubmittedOn).ToListAsync(),
            Counts = counts, Status = status, CohortId = cohortId, Q = q, Cohorts = cohorts,
            MaterialId = materialId, Scope = scope,
            MaterialTitle = materialId == null ? null : await db.Materials.Where(m => m.Id == materialId).Select(m => m.Module!.Code + " · " + m.Title).FirstOrDefaultAsync(),
        });
    }

    public async Task<IActionResult> Details(int id)
    {
        var s = await Load(id);
        if (s == null) return NotFound();
        if (User.IsInRole(Roles.Learner) && s.LearnerId != um.GetUserId(User)) return Forbid();
        return View(new SubmissionDetailsVm
        {
            S = s,
            Timeline = await db.AuditLogs.Where(a => a.SubmissionId == id).OrderBy(a => a.At).ToListAsync(),
            Names = await dir.ByIdAsync(),
            Files = await access.FileMetaAsync([s.FileId, s.MarkedFileId, s.Material?.FileId]),
        });
    }

    [Authorize(Roles = Roles.Learner)]
    public async Task<IActionResult> Create() { ViewBag.Cohorts = await MyCohorts(); return View(); }

    [HttpPost, Authorize(Roles = Roles.Learner)]
    public async Task<IActionResult> Create(int cohortId, string title, string? notes)
    {
        var uid = um.GetUserId(User)!;
        if (!await db.Enrolments.AnyAsync(e => e.LearnerId == uid && e.CohortId == cohortId)) return Forbid();
        var s = new Submission { CohortId = cohortId, LearnerId = uid, Title = title, Notes = notes, Status = SubmissionStatus.Submitted };
        Log(s, "Submitted"); db.Add(s); await db.SaveChangesAsync();
        TempData["Flash"] = $"“{title}” was submitted for assessment.";
        return RedirectToAction(nameof(Details), new { id = s.Id });
    }

    [Authorize(Roles = Roles.Assessor)]
    public async Task<IActionResult> Mark(int id)
    {
        var s = await Load(id);
        if (s == null) return NotFound();
        if (!Ui.CanMark(User, s)) { TempData["Flash"] = s.Cohort?.AssessorId != um.GetUserId(User) ? "Only the assessor assigned to this cohort can mark it." : "This submission is not waiting for assessment."; return RedirectToAction(nameof(Details), new { id }); }
        ViewBag.Files = await access.FileMetaAsync([s.FileId, s.MarkedFileId, s.Material?.FileId]);
        return View(s);
    }

    [HttpPost, Authorize(Roles = Roles.Assessor), RequestSizeLimit(25_000_000)]
    public async Task<IActionResult> Mark(int id, Outcome outcome, string feedback, IFormFile? markedFile)
    {
        var s = await Load(id);
        if (s == null || !Ui.CanMark(User, s)) return BadRequest();
        s.Outcome = outcome; s.AssessorFeedback = feedback; s.AssessorId = um.GetUserId(User);
        var marked = await CourseAccess.FromUploadAsync(markedFile, s.AssessorId);
        if (marked != null) s.MarkedFile = marked;
        s.Status = SubmissionStatus.Assessed;
        Log(s, $"Assessed: {Ui.OutcomeLabel(outcome)}{(marked != null ? " (marked script uploaded)" : "")}");
        await db.SaveChangesAsync();
        TempData["Flash"] = $"Marked {Ui.OutcomeLabel(outcome)} – sent to the moderator.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Roles = Roles.Moderator)]
    public async Task<IActionResult> Moderate(int id)
    {
        var s = await Load(id);
        if (s == null) return NotFound();
        if (!Ui.CanModerate(User, s)) { TempData["Flash"] = "This submission is not waiting for moderation."; return RedirectToAction(nameof(Details), new { id }); }
        ViewBag.Assessor = Ui.NameOf(await dir.ByIdAsync(), s.AssessorId);
        ViewBag.Files = await access.FileMetaAsync([s.FileId, s.MarkedFileId, s.Material?.FileId]);
        return View(s);
    }

    [HttpPost, Authorize(Roles = Roles.Moderator)]
    public async Task<IActionResult> Moderate(int id, bool approve, string comment)
    {
        var s = await Load(id);
        if (s == null || s.Status != SubmissionStatus.Assessed) return BadRequest();
        s.ModeratorId = um.GetUserId(User); s.ModeratorComment = comment;
        s.Status = approve ? SubmissionStatus.Verified : SubmissionStatus.Overturned;
        Log(s, approve ? "Moderation: verified" : "Moderation: overturned (back to assessor)");
        await db.SaveChangesAsync();
        TempData["Flash"] = approve ? "Assessment verified." : "Assessment overturned – returned to the assessor.";
        return RedirectToAction(nameof(Details), new { id });
    }

    Task<Submission?> Load(int id) => db.Submissions.Include(s => s.Learner).Include(s => s.Cohort).ThenInclude(c => c!.Programme)
        .Include(s => s.Material).ThenInclude(m => m!.Questions).Include(s => s.Material).ThenInclude(m => m!.Module)
        .FirstOrDefaultAsync(s => s.Id == id);
    Task<List<Cohort>> MyCohorts() { var uid = um.GetUserId(User); return db.Cohorts.Include(c => c.Programme).Where(c => db.Enrolments.Any(e => e.LearnerId == uid && e.CohortId == c.Id) && c.StartDate <= DateTime.UtcNow).OrderBy(c => c.Name).ToListAsync(); }
    void Log(Submission s, string action) => db.AuditLogs.Add(new AuditLog { Submission = s, Action = action, UserId = um.GetUserId(User) });
}
