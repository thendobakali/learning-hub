using Lms.Data;
using Lms.Infrastructure;
using Lms.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Lms.Controllers;

/// <summary>Courses (programmes) → modules → Knowledge / Practical / Workplace materials.</summary>
[Authorize]
public class CoursesController(AppDbContext db, UserManager<ApplicationUser> um, DemoDirectory dir, CourseAccess access) : Controller
{
    public async Task<IActionResult> Index() => View(await CardsAsync(db, um, access, User));

    /// <summary>Course cards for the current user (also used on the dashboard).</summary>
    public static async Task<List<CourseCard>> CardsAsync(AppDbContext db, UserManager<ApplicationUser> um, CourseAccess access, System.Security.Claims.ClaimsPrincipal user)
    {
        var uid = um.GetUserId(user)!;
        var ids = await access.MyProgrammeIdsAsync(user);
        var myCohorts = await access.MyCohorts(user).ToListAsync();
        var learner = user.IsInRole(Roles.Learner);
        var programmes = await db.Programmes.Where(p => ids.Contains(p.Id)).OrderBy(p => p.Name)
            .Select(p => new { p, Modules = p.Modules.Count }).ToListAsync();
        var now = DateTime.Now;
        var cards = new List<CourseCard>();
        foreach (var x in programmes)
        {
            var cohortIds = myCohorts.Where(c => c.ProgrammeId == x.p.Id).Select(c => c.Id).ToList();
            var next = await db.ClassSessions.Where(s => cohortIds.Contains(s.CohortId) && s.End >= now
                    && (learner || !user.IsInRole(Roles.Facilitator) || s.FacilitatorId == uid || CourseAccess.IsManager(user)))
                .OrderBy(s => s.Start).FirstOrDefaultAsync();
            var learners = await db.Enrolments.Where(e => cohortIds.Contains(e.CohortId)).Select(e => e.LearnerId).Distinct().CountAsync();
            var toMark = user.IsInRole(Roles.Assessor)
                ? await db.Submissions.CountAsync(s => s.Cohort!.ProgrammeId == x.p.Id && s.Cohort.AssessorId == uid
                    && (s.Status == SubmissionStatus.Submitted || s.Status == SubmissionStatus.Overturned)) : 0;
            int done = 0, total = 0;
            if (learner)
            {
                total = await db.Materials.CountAsync(m => m.Module!.ProgrammeId == x.p.Id && m.IsOfficial && m.Published
                    && (m.Kind == MaterialKind.Formative || m.Kind == MaterialKind.OnlineAssessment || m.Kind == MaterialKind.Summative));
                done = await db.Submissions.Where(s => s.LearnerId == uid && s.Material!.Module!.ProgrammeId == x.p.Id
                    && s.Status == SubmissionStatus.Verified && s.Outcome == Outcome.Competent).Select(s => s.MaterialId).Distinct().CountAsync();
            }
            cards.Add(new CourseCard(x.p.Id, x.p.Code, x.p.Name, x.p.Description, x.Modules, learners,
                myCohorts.Where(c => c.ProgrammeId == x.p.Id).OrderBy(c => c.StartDate).Select(c => c.Name).ToList(), next, toMark, done, total));
        }
        return cards;
    }

    public async Task<IActionResult> Details(int id)
    {
        if (!(await access.MyProgrammeIdsAsync(User)).Contains(id)) return Forbid();
        var course = await db.Programmes.FirstOrDefaultAsync(p => p.Id == id);
        if (course == null) return NotFound();
        var uid = um.GetUserId(User)!;
        var learner = User.IsInRole(Roles.Learner);
        var modules = await db.Modules.Where(m => m.ProgrammeId == id).OrderBy(m => m.Order).ToListAsync();
        var mats = await access.Visible(db.Materials.Where(m => m.Module!.ProgrammeId == id), User)
            .Select(m => new { m.Id, m.ModuleId, m.Component, m.Kind, m.IsOfficial }).ToListAsync();
        var competent = learner
            ? await db.Submissions.Where(s => s.LearnerId == uid && s.Material!.Module!.ProgrammeId == id && s.Status == SubmissionStatus.Verified && s.Outcome == Outcome.Competent)
                .Select(s => s.MaterialId!.Value).Distinct().ToListAsync() : [];
        var toMark = User.IsInRole(Roles.Assessor)
            ? await db.Submissions.Where(s => s.Material!.Module!.ProgrammeId == id && s.Cohort!.AssessorId == uid
                    && (s.Status == SubmissionStatus.Submitted || s.Status == SubmissionStatus.Overturned))
                .Select(s => s.Material!.ModuleId).ToListAsync() : [];

        var cohorts = await db.Cohorts.Where(c => c.ProgrammeId == id).OrderBy(c => c.StartDate).ToListAsync();
        var myCohortIds = (await access.MyCohorts(User).Where(c => c.ProgrammeId == id).Select(c => c.Id).ToListAsync()).ToHashSet();
        if (learner) cohorts = cohorts.Where(c => myCohortIds.Contains(c.Id)).ToList();
        var counts = await db.Enrolments.Where(e => e.Cohort!.ProgrammeId == id).GroupBy(e => e.CohortId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);

        return View(new CourseVm
        {
            Course = course, Cohorts = cohorts, MyCohortIds = myCohortIds, LearnerCounts = counts, Names = await dir.ByIdAsync(),
            Modules = modules.Select(m =>
            {
                var mine = mats.Where(x => x.ModuleId == m.Id).ToList();
                var assessments = mine.Where(x => x.IsOfficial && x.Kind is MaterialKind.Formative or MaterialKind.OnlineAssessment or MaterialKind.Summative).ToList();
                return new ModuleRow(m,
                    Enum.GetValues<ComponentType>().ToDictionary(c => c, c => mine.Count(x => x.Component == c)),
                    assessments.Count, assessments.Count(a => competent.Contains(a.Id)), toMark.Count(t => t == m.Id));
            }).ToList(),
            Upcoming = await db.ClassSessions.Include(s => s.Cohort)
                .Where(s => myCohortIds.Contains(s.CohortId) && s.End >= DateTime.Now).OrderBy(s => s.Start).Take(4).ToListAsync(),
        });
    }

    public async Task<IActionResult> Module(int id, ComponentType tab = ComponentType.Knowledge)
    {
        var module = await db.Modules.Include(m => m.Programme).FirstOrDefaultAsync(m => m.Id == id);
        if (module == null) return NotFound();
        if (!(await access.MyProgrammeIdsAsync(User)).Contains(module.ProgrammeId)) return Forbid();
        var uid = um.GetUserId(User)!;

        var materials = await access.Visible(db.Materials.Where(m => m.ModuleId == id), User)
            .Include(m => m.Questions).OrderBy(m => m.Kind).ThenByDescending(m => m.IsOfficial).ThenBy(m => m.CreatedAt).ToListAsync();
        var vm = new ModuleVm
        {
            Module = module, Tab = tab, Materials = materials, Names = await dir.ByIdAsync(),
            Files = await access.FileMetaAsync(materials.Select(m => m.FileId)),
            CanAdd = await access.CanAddMaterialAsync(User, module.ProgrammeId),
            Siblings = await db.Modules.Where(m => m.ProgrammeId == module.ProgrammeId).OrderBy(m => m.Order).ToListAsync(),
        };
        var ids = materials.Select(m => m.Id).ToList();
        if (User.IsInRole(Roles.Learner))
        {
            vm.MyLatest = (await db.Submissions.Where(s => s.LearnerId == uid && s.MaterialId != null && ids.Contains(s.MaterialId.Value)).ToListAsync())
                .GroupBy(s => s.MaterialId!.Value).ToDictionary(g => g.Key, g => g.OrderByDescending(s => s.SubmittedOn).First());
        }
        else
        {
            var mine = !CourseAccess.IsManager(User) && !User.IsInRole(Roles.Moderator);
            vm.Stats = (await db.Submissions.Where(s => s.MaterialId != null && ids.Contains(s.MaterialId.Value)
                        && (!mine || s.Cohort!.AssessorId == uid || s.Cohort.FacilitatorId == uid))
                    .Select(s => new { s.MaterialId, s.Status }).ToListAsync())
                .GroupBy(s => s.MaterialId!.Value)
                .ToDictionary(g => g.Key, g => (g.Count(), g.Count(s => s.Status is SubmissionStatus.Submitted or SubmissionStatus.Overturned)));
        }
        return View(vm);
    }

    [HttpPost, Authorize(Roles = $"{Roles.Admin},{Roles.ProjectManager}")]
    public async Task<IActionResult> AddModule(int programmeId, string code, string title, int credits, string? description)
    {
        var order = await db.Modules.Where(m => m.ProgrammeId == programmeId).Select(m => (int?)m.Order).MaxAsync() ?? 0;
        db.Modules.Add(new Module { ProgrammeId = programmeId, Code = code, Title = title, Credits = credits, Description = description, Order = order + 1 });
        await db.SaveChangesAsync();
        TempData["Flash"] = $"Module {code} added.";
        return RedirectToAction(nameof(Details), new { id = programmeId });
    }
}
