using System.ComponentModel.DataAnnotations;
using Lms.Data;
namespace Lms.Models;

// ---------- Schedule ----------
public class ScheduleVm
{
    public DateTime Monday { get; set; }
    public List<DateTime> Days { get; set; } = new();
    public List<ClassSession> Sessions { get; set; } = new();
    public List<ClassSession> Upcoming { get; set; } = new();
    public List<Cohort> Cohorts { get; set; } = new();
    public int? CohortId { get; set; }
    public Dictionary<string, DemoUser> Names { get; set; } = new();
}

public class SessionForm
{
    public int? Id { get; set; }
    [Display(Name = "Cohort")] public int CohortId { get; set; }
    [Required, StringLength(120)] public string Title { get; set; } = "";
    [StringLength(500)] public string? Topic { get; set; }
    [DataType(DataType.Date)] public DateTime Date { get; set; } = DateTime.Today.AddDays(1);
    [Display(Name = "Start")] public TimeSpan StartTime { get; set; } = new(9, 0, 0);
    [Display(Name = "End")] public TimeSpan EndTime { get; set; } = new(12, 0, 0);
    [Required, StringLength(120)] public string Venue { get; set; } = "";
    public DeliveryMode Mode { get; set; }
    [Display(Name = "Facilitator")] public string? FacilitatorId { get; set; }
    [Range(1, 16), Display(Name = "Repeat weekly for")] public int RepeatWeeks { get; set; } = 1;
}

// ---------- Attendance ----------
public record AttendanceRow(string LearnerId, string Name, string CohortName, int Present, int Late, int Absent, int Excused, int? Rate);

public class AttendanceVm
{
    public List<AttendanceRow> Rows { get; set; } = new();
    public List<ClassSession> Outstanding { get; set; } = new();     // past sessions without a register
    public List<ClassSession> Recent { get; set; } = new();
    public List<AttendanceRecord> MyRecords { get; set; } = new();   // learner view
    public List<Cohort> Cohorts { get; set; } = new();
    public int? CohortId { get; set; }
    public int? OverallRate { get; set; }
    public Dictionary<string, DemoUser> Names { get; set; } = new();
}

public class RegisterVm
{
    public ClassSession Session { get; set; } = null!;
    public List<ApplicationUser> Learners { get; set; } = new();
    public Dictionary<string, AttendanceRecord> Records { get; set; } = new();
    public Dictionary<string, DemoUser> Names { get; set; } = new();
    public bool CanEdit { get; set; }
}

// ---------- Behaviour ----------
public class BehaviourVm
{
    public List<BehaviourReport> Items { get; set; } = new();
    public Dictionary<BehaviourType, int> Counts { get; set; } = new();
    public int Open { get; set; }
    public BehaviourType? Type { get; set; }
    public string? State { get; set; }
    public string? LearnerId { get; set; }
    public List<DemoUser> Learners { get; set; } = new();
    public Dictionary<string, DemoUser> Names { get; set; } = new();
}

public class BehaviourForm
{
    [Required, Display(Name = "Learner")] public string LearnerId { get; set; } = "";
    [DataType(DataType.Date)] public DateTime Date { get; set; } = DateTime.Today;
    public BehaviourType Type { get; set; } = BehaviourType.Concern;
    [Required] public string Category { get; set; } = "";
    public Severity Severity { get; set; }
    [Required, StringLength(2000), Display(Name = "What happened?")] public string Description { get; set; } = "";
    [StringLength(1000), Display(Name = "Action taken")] public string? ActionTaken { get; set; }
}

// ---------- Mentorship ----------
public record MenteeRow(string LearnerId, string Name, string? MentorId, int Sessions, int Minutes, DateTime? LastMet, DateTime? NextMeeting, int? LastWellbeing);

public class MentorshipVm
{
    public List<MentorshipLog> Logs { get; set; } = new();
    public List<MenteeRow> Mentees { get; set; } = new();
    public string? LearnerId { get; set; }
    public string? MentorId { get; set; }
    public List<DemoUser> Mentors { get; set; } = new();
    public Dictionary<string, DemoUser> Names { get; set; } = new();
}

public class MentorshipForm
{
    [Required, Display(Name = "Learner")] public string LearnerId { get; set; } = "";
    [DataType(DataType.Date)] public DateTime Date { get; set; } = DateTime.Today;
    [Range(5, 480), Display(Name = "Duration (minutes)")] public int DurationMinutes { get; set; } = 45;
    public MeetingMode Mode { get; set; }
    [Required, StringLength(300), Display(Name = "Topics discussed")] public string Topics { get; set; } = "";
    [Required, StringLength(4000)] public string Notes { get; set; } = "";
    [StringLength(2000), Display(Name = "Action items (one per line)")] public string? ActionItems { get; set; }
    [Range(1, 5), Display(Name = "Wellbeing check-in")] public int? Wellbeing { get; set; } = 4;
    [DataType(DataType.Date), Display(Name = "Next meeting")] public DateTime? NextMeeting { get; set; }
}

// ---------- Learners ----------
public record LearnerSummary(string Id, string Name, string Email, string Cohorts, int? AttendanceRate, int Submissions, int Competent,
    int OpenConcerns, int Commendations, DateTime? LastMentored, string? MentorId)
{
    public bool AtRisk => AttendanceRate < 80 || OpenConcerns >= 2;
}

public class LearnerProfileVm
{
    public ApplicationUser Learner { get; set; } = null!;
    public List<Cohort> Cohorts { get; set; } = new();
    public List<Submission> Submissions { get; set; } = new();
    public List<AttendanceRecord> Attendance { get; set; } = new();
    public List<BehaviourReport> Behaviour { get; set; } = new();
    public List<MentorshipLog> Mentorship { get; set; } = new();
    public List<ClassSession> Upcoming { get; set; } = new();
    public Dictionary<string, DemoUser> Names { get; set; } = new();
    public int? AttendanceRate => Ui.Rate(Attendance.Select(a => a.Status));
}
