using System.Security.Claims;
using Lms.Data;
using Lms.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
namespace Lms.Infrastructure;

public record FileMeta(int Id, string FileName, long Size, string ContentType);

/// <summary>Who belongs to which course, and who may see / change which materials.</summary>
public class CourseAccess(AppDbContext db, UserManager<ApplicationUser> um)
{
    public static bool IsManager(ClaimsPrincipal u) => u.IsInRole(Roles.Admin) || u.IsInRole(Roles.ProjectManager);

    /// <summary>Programmes the user is linked to. Managers, moderators and mentors see every course.</summary>
    public async Task<List<int>> MyProgrammeIdsAsync(ClaimsPrincipal u)
    {
        var uid = um.GetUserId(u);
        if (u.IsInRole(Roles.Learner))
            return await db.Enrolments.Where(e => e.LearnerId == uid).Select(e => e.Cohort!.ProgrammeId).Distinct().ToListAsync();
        if (IsManager(u) || u.IsInRole(Roles.Moderator) || u.IsInRole(Roles.Mentor))
            return await db.Programmes.Select(p => p.Id).ToListAsync();
        return await db.Cohorts.Where(c => c.FacilitatorId == uid || c.AssessorId == uid).Select(c => c.ProgrammeId).Distinct().ToListAsync();
    }

    /// <summary>Cohorts the user teaches, assesses or is enrolled in.</summary>
    public IQueryable<Cohort> MyCohorts(ClaimsPrincipal u)
    {
        var uid = um.GetUserId(u);
        if (u.IsInRole(Roles.Learner)) return db.Cohorts.Where(c => db.Enrolments.Any(e => e.CohortId == c.Id && e.LearnerId == uid));
        if (IsManager(u) || u.IsInRole(Roles.Moderator) || u.IsInRole(Roles.Mentor)) return db.Cohorts;
        return db.Cohorts.Where(c => c.FacilitatorId == uid || c.AssessorId == uid);
    }

    public Task<bool> FacilitatesAsync(ClaimsPrincipal u, int programmeId)
    {
        var uid = um.GetUserId(u);
        return db.Cohorts.AnyAsync(c => c.ProgrammeId == programmeId && c.FacilitatorId == uid);
    }

    /// <summary>Managers add official material; facilitators add their own to courses they teach.</summary>
    public async Task<bool> CanAddMaterialAsync(ClaimsPrincipal u, int programmeId) =>
        IsManager(u) || (u.IsInRole(Roles.Facilitator) && await FacilitatesAsync(u, programmeId));

    /// <summary>Learners see published material; staff also see their own drafts; managers see everything.</summary>
    public IQueryable<Material> Visible(IQueryable<Material> q, ClaimsPrincipal u)
    {
        if (IsManager(u)) return q;
        var uid = um.GetUserId(u);
        return u.IsInRole(Roles.Learner) ? q.Where(m => m.Published) : q.Where(m => m.Published || m.OwnerId == uid);
    }

    public bool CanChange(ClaimsPrincipal u, Material m) => IsManager(u) || (!m.IsOfficial && m.OwnerId == um.GetUserId(u));

    /// <summary>The learner's cohort for a programme (the one that has started most recently).</summary>
    public Task<Cohort?> LearnerCohortAsync(string learnerId, int programmeId) =>
        db.Enrolments.Where(e => e.LearnerId == learnerId && e.Cohort!.ProgrammeId == programmeId)
            .Select(e => e.Cohort!).OrderBy(c => c.StartDate > DateTime.Today).ThenByDescending(c => c.StartDate).FirstOrDefaultAsync();

    /// <summary>File names and sizes without loading the bytes.</summary>
    public async Task<Dictionary<int, FileMeta>> FileMetaAsync(IEnumerable<int?> ids)
    {
        var list = ids.Where(i => i != null).Select(i => i!.Value).Distinct().ToList();
        return await db.Files.Where(f => list.Contains(f.Id))
            .Select(f => new FileMeta(f.Id, f.FileName, f.Size, f.ContentType)).ToDictionaryAsync(f => f.Id);
    }

    public static async Task<StoredFile?> FromUploadAsync(IFormFile? file, string? by)
    {
        if (file == null || file.Length == 0) return null;
        using var ms = new MemoryStream();
        await file.CopyToAsync(ms);
        return new StoredFile
        {
            FileName = Path.GetFileName(file.FileName), ContentType = string.IsNullOrEmpty(file.ContentType) ? "application/octet-stream" : file.ContentType,
            Data = ms.ToArray(), Size = file.Length, UploadedById = by,
        };
    }
}
