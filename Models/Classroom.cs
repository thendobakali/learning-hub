namespace Lms.Models;

// ---------- Class scheduler ----------
public enum DeliveryMode { InPerson, Online, Workplace }

public class ClassSession
{
    public int Id { get; set; }
    public int CohortId { get; set; } public Cohort? Cohort { get; set; }
    public string Title { get; set; } = "";
    public string? Topic { get; set; }
    public string? FacilitatorId { get; set; }          // ApplicationUser id (no FK nav, avoids cascade cycles)
    public DateTime Start { get; set; }                 // local time
    public DateTime End { get; set; }
    public string Venue { get; set; } = "";
    public DeliveryMode Mode { get; set; }
    public List<AttendanceRecord> Attendance { get; set; } = new();
}

// ---------- Attendance register ----------
public enum AttendanceStatus { Present, Late, Absent, Excused }

public class AttendanceRecord
{
    public int Id { get; set; }
    public int ClassSessionId { get; set; } public ClassSession? ClassSession { get; set; }
    public string LearnerId { get; set; } = ""; public ApplicationUser? Learner { get; set; }
    public AttendanceStatus Status { get; set; }
    public string? Note { get; set; }
    public string? RecordedById { get; set; }
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;
}

// ---------- Behaviour reports ----------
public enum BehaviourType { Commendation, Concern, Incident }
public enum Severity { Low, Medium, High }

public class BehaviourReport
{
    public int Id { get; set; }
    public string LearnerId { get; set; } = ""; public ApplicationUser? Learner { get; set; }
    public int? CohortId { get; set; } public Cohort? Cohort { get; set; }
    public string? ReportedById { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;
    public BehaviourType Type { get; set; }
    public string Category { get; set; } = "";
    public Severity Severity { get; set; }
    public string Description { get; set; } = "";
    public string? ActionTaken { get; set; }
    public bool Resolved { get; set; }
    public string? ResolvedById { get; set; }
    public string? Resolution { get; set; }
    public DateTime? ResolvedOn { get; set; }

    public static readonly string[] Categories =
        { "Punctuality", "Participation", "Conduct", "Teamwork", "Workplace performance", "Dress code", "Leadership", "Safety" };
}

// ---------- Mentorship logs ----------
public enum MeetingMode { FaceToFace, Online, Phone, WorkplaceVisit }

public class MentorshipLog
{
    public int Id { get; set; }
    public string MentorId { get; set; } = "";
    public string LearnerId { get; set; } = ""; public ApplicationUser? Learner { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;
    public int DurationMinutes { get; set; } = 30;
    public MeetingMode Mode { get; set; }
    public string Topics { get; set; } = "";
    public string Notes { get; set; } = "";
    public string? ActionItems { get; set; }
    public int? Wellbeing { get; set; }                 // 1–5 check-in score
    public DateTime? NextMeeting { get; set; }
}
