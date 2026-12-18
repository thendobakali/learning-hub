using Lms.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
namespace Lms.Data;

public class AppDbContext(DbContextOptions<AppDbContext> o) : IdentityDbContext<ApplicationUser>(o)
{
    public DbSet<Programme> Programmes => Set<Programme>();
    public DbSet<Cohort> Cohorts => Set<Cohort>();
    public DbSet<Enrolment> Enrolments => Set<Enrolment>();
    public DbSet<Submission> Submissions => Set<Submission>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ClassSession> ClassSessions => Set<ClassSession>();
    public DbSet<AttendanceRecord> Attendance => Set<AttendanceRecord>();
    public DbSet<BehaviourReport> BehaviourReports => Set<BehaviourReport>();
    public DbSet<MentorshipLog> MentorshipLogs => Set<MentorshipLog>();
    public DbSet<Module> Modules => Set<Module>();
    public DbSet<Material> Materials => Set<Material>();
    public DbSet<QuizQuestion> QuizQuestions => Set<QuizQuestion>();
    public DbSet<StoredFile> Files => Set<StoredFile>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        // SQL Server forbids multiple cascade paths, so user links on these tables don't cascade.
        b.Entity<AttendanceRecord>().HasOne(a => a.Learner).WithMany().HasForeignKey(a => a.LearnerId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<AttendanceRecord>().HasIndex(a => new { a.ClassSessionId, a.LearnerId }).IsUnique();
        b.Entity<BehaviourReport>().HasOne(r => r.Learner).WithMany().HasForeignKey(r => r.LearnerId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<BehaviourReport>().HasOne(r => r.Cohort).WithMany().HasForeignKey(r => r.CohortId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<MentorshipLog>().HasOne(m => m.Learner).WithMany().HasForeignKey(m => m.LearnerId).OnDelete(DeleteBehavior.NoAction);

        // Courses: Programme -> Module -> Material -> QuizQuestion cascade; links into submissions/files don't.
        b.Entity<Module>().HasOne(m => m.Programme).WithMany(p => p.Modules).HasForeignKey(m => m.ProgrammeId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<Material>().HasOne(m => m.Module).WithMany(m => m.Materials).HasForeignKey(m => m.ModuleId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<Material>().HasOne(m => m.File).WithMany().HasForeignKey(m => m.FileId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<QuizQuestion>().HasOne(q => q.Material).WithMany(m => m.Questions).HasForeignKey(q => q.MaterialId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<Submission>().HasOne(s => s.Material).WithMany().HasForeignKey(s => s.MaterialId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<Submission>().HasOne(s => s.File).WithMany().HasForeignKey(s => s.FileId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<Submission>().HasOne(s => s.MarkedFile).WithMany().HasForeignKey(s => s.MarkedFileId).OnDelete(DeleteBehavior.NoAction);
    }
}
