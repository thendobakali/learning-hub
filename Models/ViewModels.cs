using Lms.Data;
namespace Lms.Models;

public record CohortProgress(int Id, string Name, string Programme, DateTime StartDate, int Learners, int Submissions, int Verified, int Competent);

public class DashboardVm
{
    public Dictionary<SubmissionStatus, int> Counts { get; set; } = new();
    public int Total => Counts.Values.Sum();
    public int Count(SubmissionStatus s) => Counts.GetValueOrDefault(s);
    public int CompetentVerified { get; set; }
    public int VerifiedTotal { get; set; }
    public int Learners { get; set; }
    public int CohortCount { get; set; }
    public int Programmes { get; set; }
    public string QueueTitle { get; set; } = "";
    public string QueueEmpty { get; set; } = "";
    public List<Submission> Queue { get; set; } = new();
    public List<AuditLog> Activity { get; set; } = new();
    public Dictionary<string, DemoUser> Names { get; set; } = new();
    public List<CohortProgress> Cohorts { get; set; } = new();
    public List<ClassSession> UpcomingClasses { get; set; } = new();
    public int? AttendanceRate { get; set; }
    public int OpenConcerns { get; set; }
    public int OutstandingRegisters { get; set; }
    public int MentorSessions30d { get; set; }
}

/// <summary>Role-focused home page. Sections are filled only for the roles that use them.</summary>
public class HomeVm
{
    public DemoUser? Me { get; set; }
    public Dictionary<string, DemoUser> Names { get; set; } = new();
    public List<CourseCard> Courses { get; set; } = new();
    public List<ClassSession> Classes { get; set; } = new();
    public int ClassesThisWeek { get; set; }
    public List<ClassSession> Registers { get; set; } = new();
    public int MyLearners { get; set; }
    public int OpenConcerns { get; set; }
    public List<Submission> ToMark { get; set; } = new();
    public int ToMarkTotal { get; set; }
    public List<Submission> ToModerate { get; set; } = new();
    public int ToModerateTotal { get; set; }
    public List<Material> ToDo { get; set; } = new();
    public int ToDoTotal { get; set; }
    public int Overdue { get; set; }
    public int Competent { get; set; }
    public List<Submission> Results { get; set; } = new();
    public int? AttendanceRate { get; set; }
    public List<MentorshipLog> Mentees { get; set; } = new();
    public Dictionary<SubmissionStatus, int> Counts { get; set; } = new();
    public int Learners { get; set; }
    public List<AuditLog> Activity { get; set; } = new();
}

public class SubmissionListVm
{
    public List<Submission> Items { get; set; } = new();
    public Dictionary<SubmissionStatus, int> Counts { get; set; } = new();
    public SubmissionStatus? Status { get; set; }
    public int? CohortId { get; set; }
    public string? Q { get; set; }
    public List<Cohort> Cohorts { get; set; } = new();
    public int? MaterialId { get; set; }
    public string? MaterialTitle { get; set; }
    public string? Scope { get; set; }          // "mine" / "all" for assessors & facilitators, null otherwise
}

public class SubmissionDetailsVm
{
    public Submission S { get; set; } = null!;
    public List<AuditLog> Timeline { get; set; } = new();
    public Dictionary<string, DemoUser> Names { get; set; } = new();
    public Dictionary<int, Lms.Infrastructure.FileMeta> Files { get; set; } = new();
}

public record LearnerRow(string Id, string Name, string Email, int Submissions, int Verified, int Competent, int Pending);

public class CohortDetailsVm
{
    public Cohort Cohort { get; set; } = null!;
    public List<LearnerRow> Learners { get; set; } = new();
    public List<Submission> Submissions { get; set; } = new();
}

public class AuditVm
{
    public List<AuditLog> Items { get; set; } = new();
    public Dictionary<string, DemoUser> Names { get; set; } = new();
    public string? Q { get; set; }
}
