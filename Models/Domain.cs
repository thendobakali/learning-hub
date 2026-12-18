using Microsoft.AspNetCore.Identity;
namespace Lms.Models;

public class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = "";
    /// <summary>Set when an admin creates the account or resets the password: the user must choose their own at next sign-in.</summary>
    public bool MustChangePassword { get; set; }
}

public static class Roles
{
    public const string Admin = "Admin", Facilitator = "Facilitator", Learner = "Learner",
        Assessor = "Assessor", Moderator = "Moderator", Mentor = "Mentor", ProjectManager = "ProjectManager";
    public static readonly string[] All = { Admin, Facilitator, Learner, Assessor, Moderator, Mentor, ProjectManager };
}

public enum SubmissionStatus { Submitted, Assessed, Verified, Overturned }
public enum Outcome { NotYetCompetent, Competent }

/// <summary>A programme is what learners and facilitators see as a "course".</summary>
public class Programme
{
    public int Id { get; set; } public string Code { get; set; } = ""; public string Name { get; set; } = "";
    public string? Description { get; set; }
    public List<Module> Modules { get; set; } = new();
}
public class Cohort
{
    public int Id { get; set; } public string Name { get; set; } = "";
    public int ProgrammeId { get; set; } public Programme? Programme { get; set; }
    public DateTime StartDate { get; set; }
    public string? FacilitatorId { get; set; }   // lead facilitator for this cohort
    public string? AssessorId { get; set; }      // assessor who marks this cohort's work
}
public class Enrolment
{
    public int Id { get; set; }
    public int CohortId { get; set; } public Cohort? Cohort { get; set; }
    public string LearnerId { get; set; } = "";
}
public class Submission
{
    public int Id { get; set; }
    public int CohortId { get; set; } public Cohort? Cohort { get; set; }
    public string LearnerId { get; set; } = ""; public ApplicationUser? Learner { get; set; }
    public int? MaterialId { get; set; } public Material? Material { get; set; }   // the assessment this answers
    public string Title { get; set; } = ""; public string? Notes { get; set; }
    public DateTime SubmittedOn { get; set; } = DateTime.UtcNow;
    public SubmissionStatus Status { get; set; }
    public Outcome? Outcome { get; set; }
    public int? FileId { get; set; } public StoredFile? File { get; set; }                // learner's answer script
    public int? MarkedFileId { get; set; } public StoredFile? MarkedFile { get; set; }    // assessor's marked script
    public string? Answers { get; set; }       // online assessment: chosen option per question, comma separated
    public int? Score { get; set; } public int? MaxScore { get; set; }
    public string? AssessorId { get; set; } public string? AssessorFeedback { get; set; }
    public string? ModeratorId { get; set; } public string? ModeratorComment { get; set; }
}
public class AuditLog
{
    public int Id { get; set; }
    public int SubmissionId { get; set; } public Submission? Submission { get; set; }
    public string Action { get; set; } = ""; public string? UserId { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
}
