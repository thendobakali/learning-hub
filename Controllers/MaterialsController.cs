using Lms.Data;
using Lms.Infrastructure;
using Lms.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Lms.Controllers;

[Authorize]
public class MaterialsController(AppDbContext db, UserManager<ApplicationUser> um, CourseAccess access) : Controller
{
    // ---------------- add / publish / delete ----------------
    public async Task<IActionResult> Create(int moduleId, ComponentType component)
    {
        var module = await db.Modules.Include(m => m.Programme).FirstOrDefaultAsync(m => m.Id == moduleId);
        if (module == null) return NotFound();
        if (!await access.CanAddMaterialAsync(User, module.ProgrammeId)) return Forbid();
        ViewBag.Module = module;
        var manager = CourseAccess.IsManager(User);
        return View(new MaterialForm
        {
            ModuleId = moduleId, Component = component, Kind = manager ? MaterialKind.LearnerGuide : MaterialKind.Resource,
            Questions = Enumerable.Range(0, 3).Select(_ => new QuestionInput()).ToList(),
        });
    }

    [HttpPost, RequestSizeLimit(25_000_000)]
    public async Task<IActionResult> Create(MaterialForm f, IFormFile? file)
    {
        var module = await db.Modules.Include(m => m.Programme).FirstOrDefaultAsync(m => m.Id == f.ModuleId);
        if (module == null) return NotFound();
        if (!await access.CanAddMaterialAsync(User, module.ProgrammeId)) return Forbid();
        var manager = CourseAccess.IsManager(User);
        if (!manager && f.Kind == MaterialKind.Summative)
            ModelState.AddModelError(nameof(f.Kind), "Summative assessments are added by the programme manager or admin.");

        var questions = f.Questions.Where(q => !string.IsNullOrWhiteSpace(q.Text)).ToList();
        if (f.Kind == MaterialKind.OnlineAssessment)
        {
            if (questions.Count == 0) ModelState.AddModelError("", "Add at least one question.");
            foreach (var (q, i) in questions.Select((q, i) => (q, i)))
                if (new[] { q.A, q.B }.Any(string.IsNullOrWhiteSpace)) ModelState.AddModelError("", $"Question {i + 1} needs at least options A and B.");
        }
        else if ((file == null || file.Length == 0) && string.IsNullOrWhiteSpace(f.Url))
            ModelState.AddModelError("", "Upload a file or give a link.");
        if (!ModelState.IsValid) { ViewBag.Module = module; return View(f); }

        var uid = um.GetUserId(User);
        var m = new Material
        {
            ModuleId = module.Id, Component = f.Component, Kind = f.Kind, Title = f.Title, Description = f.Description, Url = f.Url,
            DueDate = f.DueDate, OwnerId = uid, IsOfficial = manager, Published = f.Published,
            File = await CourseAccess.FromUploadAsync(file, uid),
        };
        if (f.Kind == MaterialKind.OnlineAssessment)
        {
            m.PassMark = f.PassMark; m.TimeLimitMinutes = f.TimeLimitMinutes;
            foreach (var (q, i) in questions.Select((q, i) => (q, i)))
            {
                var opts = new[] { q.A, q.B, q.C, q.D }.Where(o => !string.IsNullOrWhiteSpace(o)).Select(o => o!.Trim()).ToList();
                m.Questions.Add(new QuizQuestion { Order = i + 1, Text = q.Text!.Trim(), Options = string.Join("\n", opts), CorrectIndex = Math.Clamp(q.Correct, 0, opts.Count - 1) });
            }
        }
        db.Materials.Add(m);
        await db.SaveChangesAsync();
        TempData["Flash"] = $"“{m.Title}” added{(m.Published ? " and visible to learners" : " as a draft (hidden from learners)")}.";
        return RedirectToAction("Module", "Courses", new { id = module.Id, tab = f.Component });
    }

    [HttpPost]
    public async Task<IActionResult> TogglePublish(int id)
    {
        var m = await db.Materials.FindAsync(id);
        if (m == null) return NotFound();
        if (!access.CanChange(User, m)) return Forbid();
        m.Published = !m.Published;
        await db.SaveChangesAsync();
        TempData["Flash"] = m.Published ? $"“{m.Title}” is now visible to learners." : $"“{m.Title}” is now hidden from learners.";
        return RedirectToAction("Module", "Courses", new { id = m.ModuleId, tab = m.Component });
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var m = await db.Materials.FindAsync(id);
        if (m == null) return NotFound();
        if (!access.CanChange(User, m)) return Forbid();
        if (await db.Submissions.AnyAsync(s => s.MaterialId == id))
            TempData["Flash"] = $"“{m.Title}” already has learner submissions, so it can't be deleted – hide it instead.";
        else
        {
            var fileId = m.FileId;
            db.Materials.Remove(m);
            await db.SaveChangesAsync();
            if (fileId != null) await db.Files.Where(f => f.Id == fileId).ExecuteDeleteAsync();
            TempData["Flash"] = $"“{m.Title}” deleted.";
        }
        return RedirectToAction("Module", "Courses", new { id = m.ModuleId, tab = m.Component });
    }

    // ---------------- learner: upload answers ----------------
    [HttpPost, Authorize(Roles = Roles.Learner), RequestSizeLimit(25_000_000)]
    public async Task<IActionResult> Submit(int id, IFormFile? file)
    {
        var (m, cohort, error) = await LoadForLearner(id);
        if (error != null) return error;
        if (file == null || file.Length == 0) { TempData["Flash"] = "Choose a file to upload."; return RedirectToAction("Module", "Courses", new { id = m!.ModuleId, tab = m.Component }); }
        var uid = um.GetUserId(User)!;
        var s = new Submission
        {
            CohortId = cohort!.Id, LearnerId = uid, MaterialId = m!.Id, Title = $"{m.Module!.Code} · {m.Title}",
            Notes = "Answer script uploaded.", Status = SubmissionStatus.Submitted, File = await CourseAccess.FromUploadAsync(file, uid),
        };
        db.Submissions.Add(s);
        db.AuditLogs.Add(new AuditLog { Submission = s, Action = "Submitted", UserId = uid });
        await db.SaveChangesAsync();
        TempData["Flash"] = $"Your answers for “{m.Title}” were uploaded and sent to your assessor.";
        return RedirectToAction("Module", "Courses", new { id = m.ModuleId, tab = m.Component });
    }

    // ---------------- online assessment ----------------
    public async Task<IActionResult> Take(int id)
    {
        var m = await db.Materials.Include(x => x.Module).Include(x => x.Questions).FirstOrDefaultAsync(x => x.Id == id && x.Kind == MaterialKind.OnlineAssessment);
        if (m == null) return NotFound();
        if (User.IsInRole(Roles.Learner))
        {
            var (_, _, error) = await LoadForLearner(id);
            if (error != null) return error;
        }
        else if (!(await access.MyProgrammeIdsAsync(User)).Contains(m.Module!.ProgrammeId)) return Forbid();
        return View(m);
    }

    [HttpPost]
    public async Task<IActionResult> Take(int id, Dictionary<int, int> answer)
    {
        var m = await db.Materials.Include(x => x.Module).Include(x => x.Questions).FirstOrDefaultAsync(x => x.Id == id && x.Kind == MaterialKind.OnlineAssessment);
        if (m == null) return NotFound();
        var qs = m.Questions.OrderBy(q => q.Order).ToList();
        var picks = qs.Select(q => answer.TryGetValue(q.Id, out var a) ? a : -1).ToList();
        var score = qs.Select((q, i) => picks[i] == q.CorrectIndex ? q.Marks : 0).Sum();
        var max = qs.Sum(q => q.Marks);
        var result = new QuizResultVm { Quiz = m, Answers = picks, Score = score, Max = max, Practice = !m.IsOfficial || !User.IsInRole(Roles.Learner) };

        if (result.Practice) return View("Result", result);   // practice quizzes and staff previews aren't stored

        var (_, cohort, error) = await LoadForLearner(id);
        if (error != null) return error;
        var uid = um.GetUserId(User)!;
        var s = new Submission
        {
            CohortId = cohort!.Id, LearnerId = uid, MaterialId = m.Id, Title = $"{m.Module!.Code} · {m.Title}", Notes = "Completed online.",
            Status = SubmissionStatus.Submitted, Answers = string.Join(",", picks), Score = score, MaxScore = max,
        };
        db.Submissions.Add(s);
        db.AuditLogs.Add(new AuditLog { Submission = s, Action = $"Submitted online ({score}/{max})", UserId = uid });
        await db.SaveChangesAsync();
        TempData["Flash"] = $"Quiz submitted – you scored {score}/{max} ({result.Percent}%). Your assessor will confirm the result.";
        return RedirectToAction("Details", "Submissions", new { id = s.Id });
    }

    /// <summary>Checks the learner may attempt this assessment and finds their cohort.</summary>
    async Task<(Material?, Cohort?, IActionResult?)> LoadForLearner(int id)
    {
        var m = await db.Materials.Include(x => x.Module).FirstOrDefaultAsync(x => x.Id == id);
        if (m == null || !m.Published || !m.IsAssessment) return (null, null, NotFound());
        var uid = um.GetUserId(User)!;
        var cohort = await access.LearnerCohortAsync(uid, m.Module!.ProgrammeId);
        if (cohort == null) return (null, null, Forbid());
        if (m.IsOfficial)
        {
            var last = await db.Submissions.Where(s => s.LearnerId == uid && s.MaterialId == id).OrderByDescending(s => s.SubmittedOn).FirstOrDefaultAsync();
            if (last != null && !(last.Status == SubmissionStatus.Verified && last.Outcome == Outcome.NotYetCompetent))
            {
                TempData["Flash"] = "You've already submitted this assessment – you can try again only if the final result is Not Yet Competent.";
                return (null, null, RedirectToAction("Module", "Courses", new { id = m.ModuleId, tab = m.Component }));
            }
        }
        return (m, cohort, null);
    }
}
