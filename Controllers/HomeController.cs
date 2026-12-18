using Lms.Data;
using Lms.Infrastructure;
using Lms.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Lms.Controllers;

/// <summary>A home page per role: each person sees only what they act on.</summary>
[Authorize]
public class HomeController(AppDbContext db, UserManager<ApplicationUser> um, DemoDirectory dir, CourseAccess access) : Controller
{
    public async Task<IActionResult> Index()
    {
        var uid = um.GetUserId(User)!;
        var u = User;
        bool learner = u.IsInRole(Roles.Learner), facilitator = u.IsInRole(Roles.Facilitator), assessor = u.IsInRole(Roles.Assessor),
             moderator = u.IsInRole(Roles.Moderator), mentor = u.IsInRole(Roles.Mentor), manager = CourseAccess.IsManager(u);
        var now = DateTime.Now;
        var vm = new HomeVm { Names = await dir.ByIdAsync() };
        vm.Me = vm.Names.GetValueOrDefault(uid);

        if (!mentor && !moderator) vm.Courses = await CoursesController.CardsAsync(db, um, access, u);

        // Classes
        var sessions = db.ClassSessions.Include(s => s.Cohort).Where(s => s.End >= now);
        if (learner) { var ids = await access.MyCohorts(u).Select(c => c.Id).ToListAsync(); sessions = sessions.Where(s => ids.Contains(s.CohortId)); }
        else if (facilitator) sessions = sessions.Where(s => s.FacilitatorId == uid);
        if (learner || facilitator || manager) vm.Classes = await sessions.OrderBy(s => s.Start).Take(5).ToListAsync();
        if (facilitator)
        {
            var monday = DateTime.Today.AddDays(-(((int)DateTime.Today.DayOfWeek + 6) % 7));
            vm.ClassesThisWeek = await db.ClassSessions.CountAsync(s => s.FacilitatorId == uid && s.Start >= monday && s.Start < monday.AddDays(7));
            vm.Registers = await db.ClassSessions.Include(s => s.Cohort)
                .Where(s => s.FacilitatorId == uid && s.Start <= now && !s.Attendance.Any()).OrderByDescending(s => s.Start).ToListAsync();
            var myCohorts = await db.Cohorts.Where(c => c.FacilitatorId == uid).Select(c => c.Id).ToListAsync();
            var myLearners = await db.Enrolments.Where(e => myCohorts.Contains(e.CohortId)).Select(e => e.LearnerId).Distinct().ToListAsync();
            vm.MyLearners = myLearners.Count;
            vm.OpenConcerns = await db.BehaviourReports.CountAsync(b => myLearners.Contains(b.LearnerId) && !b.Resolved && b.Type != BehaviourType.Commendation);
        }

        // Marking (assessors – including facilitators who assess)
        if (assessor)
        {
            var q = db.Submissions.Where(s => s.Cohort!.AssessorId == uid && (s.Status == SubmissionStatus.Submitted || s.Status == SubmissionStatus.Overturned));
            vm.ToMarkTotal = await q.CountAsync();
            vm.ToMark = await q.Include(s => s.Learner).Include(s => s.Cohort).Include(s => s.Material)
                .OrderBy(s => s.Status == SubmissionStatus.Overturned ? 0 : 1).ThenBy(s => s.SubmittedOn).Take(6).ToListAsync();
        }
        if (moderator)
        {
            var q = db.Submissions.Where(s => s.Status == SubmissionStatus.Assessed);
            vm.ToModerateTotal = await q.CountAsync();
            vm.ToModerate = await q.Include(s => s.Learner).Include(s => s.Cohort).Include(s => s.Material).OrderBy(s => s.SubmittedOn).Take(8).ToListAsync();
        }

        // Learner: what's due, results, attendance
        if (learner)
        {
            var programmeIds = await access.MyProgrammeIdsAsync(u);
            var mySubs = await db.Submissions.Where(s => s.LearnerId == uid && s.MaterialId != null)
                .Select(s => new { s.MaterialId, s.Status, s.Outcome, s.SubmittedOn }).ToListAsync();
            var done = mySubs.GroupBy(s => s.MaterialId).Where(g =>
            {
                var last = g.OrderByDescending(s => s.SubmittedOn).First();
                return !(last.Status == SubmissionStatus.Verified && last.Outcome == Outcome.NotYetCompetent);
            }).Select(g => g.Key!.Value).ToHashSet();
            var open = await db.Materials.Include(m => m.Module)
                .Where(m => programmeIds.Contains(m.Module!.ProgrammeId) && m.IsOfficial && m.Published && m.DueDate != null
                    && (m.Kind == MaterialKind.Formative || m.Kind == MaterialKind.OnlineAssessment || m.Kind == MaterialKind.Summative))
                .OrderBy(m => m.DueDate).ToListAsync();
            var todo = open.Where(m => !done.Contains(m.Id)).ToList();
            vm.ToDoTotal = todo.Count;
            vm.Overdue = todo.Count(m => m.DueDate < DateTime.Today);
            vm.ToDo = todo.Where(m => m.DueDate >= DateTime.Today.AddDays(-14)).Take(6).ToList();
            vm.Results = await db.Submissions.Include(s => s.Material).Where(s => s.LearnerId == uid).OrderByDescending(s => s.SubmittedOn).Take(5).ToListAsync();
            vm.AttendanceRate = Ui.Rate(await db.Attendance.Where(a => a.LearnerId == uid).Select(a => a.Status).ToListAsync());
            vm.Competent = mySubs.Where(s => s.Status == SubmissionStatus.Verified && s.Outcome == Outcome.Competent).Select(s => s.MaterialId).Distinct().Count();
        }

        // Mentor: who to see next
        if (mentor)
        {
            var logs = await db.MentorshipLogs.Include(m => m.Learner).Where(m => m.MentorId == uid).ToListAsync();
            vm.Mentees = logs.GroupBy(l => l.LearnerId).Select(g => g.OrderByDescending(l => l.Date).First())
                .OrderBy(l => l.NextMeeting ?? DateTime.MaxValue).ToList();
            vm.OpenConcerns = await db.BehaviourReports.CountAsync(b => vm.Mentees.Select(m => m.LearnerId).Contains(b.LearnerId) && !b.Resolved && b.Type != BehaviourType.Commendation);
        }

        // Managers: the big picture
        if (manager || moderator)
        {
            vm.Counts = await db.Submissions.GroupBy(s => s.Status).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
            vm.Learners = await db.Enrolments.Select(e => e.LearnerId).Distinct().CountAsync();
            vm.AttendanceRate ??= Ui.Rate(await db.Attendance.Select(a => a.Status).ToListAsync());
            vm.OpenConcerns = await db.BehaviourReports.CountAsync(b => !b.Resolved && b.Type != BehaviourType.Commendation);
            vm.Activity = await db.AuditLogs.Include(a => a.Submission).OrderByDescending(a => a.At).Take(6).ToListAsync();
        }
        return View(vm);
    }

    [AllowAnonymous]
    public IActionResult Error() => Content("Something went wrong.");
}
