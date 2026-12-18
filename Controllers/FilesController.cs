using Lms.Data;
using Lms.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Lms.Controllers;

/// <summary>Serves stored files. Staff can download anything; learners only published materials and their own scripts.</summary>
[Authorize]
public class FilesController(AppDbContext db, UserManager<ApplicationUser> um) : Controller
{
    public async Task<IActionResult> Get(int id)
    {
        if (User.IsInRole(Roles.Learner))
        {
            var uid = um.GetUserId(User);
            var allowed =
                await db.Materials.AnyAsync(m => m.FileId == id && m.Published &&
                    db.Enrolments.Any(e => e.LearnerId == uid && e.Cohort!.ProgrammeId == m.Module!.ProgrammeId)) ||
                await db.Submissions.AnyAsync(s => s.LearnerId == uid && (s.FileId == id || (s.MarkedFileId == id && s.Status == SubmissionStatus.Verified)));
            if (!allowed) return Forbid();
        }
        var f = await db.Files.FindAsync(id);
        if (f == null) return NotFound();
        return File(f.Data, f.ContentType, f.FileName);
    }
}
