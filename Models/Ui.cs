using System.Security.Claims;
using Lms.Data;
namespace Lms.Models;

/// <summary>Small display helpers shared by the views.</summary>
public static class Ui
{
    public static string StatusClass(SubmissionStatus s) => s switch
    {
        SubmissionStatus.Submitted => "st-submitted",
        SubmissionStatus.Assessed => "st-assessed",
        SubmissionStatus.Verified => "st-verified",
        _ => "st-overturned",
    };

    public static string StatusLabel(SubmissionStatus s) => s switch
    {
        SubmissionStatus.Submitted => "Awaiting assessment",
        SubmissionStatus.Assessed => "Awaiting moderation",
        SubmissionStatus.Verified => "Verified",
        _ => "Overturned – re-assess",
    };

    public static string StatusIcon(SubmissionStatus s) => s switch
    {
        SubmissionStatus.Submitted => "bi-inbox",
        SubmissionStatus.Assessed => "bi-hourglass-split",
        SubmissionStatus.Verified => "bi-patch-check",
        _ => "bi-arrow-counterclockwise",
    };

    public static string OutcomeLabel(Outcome? o) => o switch
    {
        Outcome.Competent => "Competent",
        Outcome.NotYetCompetent => "Not Yet Competent",
        _ => "—",
    };

    public static string OutcomeClass(Outcome? o) => o switch
    {
        Outcome.Competent => "oc-c",
        Outcome.NotYetCompetent => "oc-nyc",
        _ => "oc-none",
    };

    public static string RoleLabel(string? r) => r == Roles.ProjectManager ? "Project Manager" : r ?? "";

    public static string RoleIcon(string? r) => r switch
    {
        Roles.Admin => "bi-shield-lock",
        Roles.Facilitator => "bi-easel",
        Roles.Learner => "bi-mortarboard",
        Roles.Assessor => "bi-clipboard-check",
        Roles.Moderator => "bi-check2-all",
        Roles.Mentor => "bi-people",
        Roles.ProjectManager => "bi-kanban",
        _ => "bi-person",
    };

    public static string Initials(string? name) =>
        string.Concat((name ?? "?").Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpper(p[0])));

    public static string When(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime().ToString("dd MMM yyyy, HH:mm");
    public static string Date(DateTime d) => d.ToString("dd MMM yyyy");

    public static string Ago(DateTime utc)
    {
        var d = DateTime.UtcNow - utc;
        if (d.TotalMinutes < 1) return "just now";
        if (d.TotalHours < 1) return $"{(int)d.TotalMinutes} min ago";
        if (d.TotalDays < 1) return $"{(int)d.TotalHours} h ago";
        if (d.TotalDays < 2) return "yesterday";
        if (d.TotalDays < 30) return $"{(int)d.TotalDays} days ago";
        return Date(utc);
    }

    public static string ActionIcon(string action) =>
        action.StartsWith("Submitted") ? "bi-upload" :
        action.StartsWith("Assessed") ? "bi-clipboard-check" :
        action.Contains("verified") ? "bi-patch-check-fill" :
        action.Contains("overturned") ? "bi-arrow-counterclockwise" : "bi-dot";

    public static string ActionClass(string action) =>
        action.StartsWith("Submitted") ? "st-submitted" :
        action.StartsWith("Assessed") ? "st-assessed" :
        action.Contains("verified") ? "st-verified" :
        action.Contains("overturned") ? "st-overturned" : "";

    /// <summary>Only the assessor assigned to the learner's cohort marks it (Cohort must be loaded).</summary>
    public static bool CanMark(ClaimsPrincipal u, Submission s) =>
        u.IsInRole(Roles.Assessor) && s.Status is SubmissionStatus.Submitted or SubmissionStatus.Overturned
        && s.Cohort?.AssessorId == u.FindFirstValue(ClaimTypes.NameIdentifier);

    public static bool CanModerate(ClaimsPrincipal u, Submission s) =>
        u.IsInRole(Roles.Moderator) && s.Status == SubmissionStatus.Assessed;

    public static string NameOf(Dictionary<string, DemoUser> names, string? id) =>
        id != null && names.TryGetValue(id, out var u) ? u.FullName : "—";

    // ---------- Permissions for the classroom / support modules ----------
    static bool Any(ClaimsPrincipal u, params string[] roles) => roles.Any(u.IsInRole);
    public static bool CanSchedule(ClaimsPrincipal u) => Any(u, Roles.Admin, Roles.Facilitator, Roles.ProjectManager);
    public static bool CanTakeRegister(ClaimsPrincipal u) => Any(u, Roles.Admin, Roles.Facilitator);
    public static bool CanReportBehaviour(ClaimsPrincipal u) => Any(u, Roles.Admin, Roles.Facilitator, Roles.Mentor, Roles.ProjectManager);
    public static bool CanLogMentorship(ClaimsPrincipal u) => Any(u, Roles.Admin, Roles.Mentor);
    public static bool IsStaff(ClaimsPrincipal u) => !u.IsInRole(Roles.Learner);

    // ---------- Attendance ----------
    public static string AttClass(AttendanceStatus s) => s switch
    {
        AttendanceStatus.Present => "st-verified", AttendanceStatus.Late => "st-assessed",
        AttendanceStatus.Absent => "st-overturned", _ => "st-submitted",
    };
    public static string AttIcon(AttendanceStatus s) => s switch
    {
        AttendanceStatus.Present => "bi-check-circle", AttendanceStatus.Late => "bi-clock-history",
        AttendanceStatus.Absent => "bi-x-circle", _ => "bi-envelope-paper",
    };
    /// <summary>Attendance rate = (present + late) / (records − excused). Null when nothing recorded.</summary>
    public static int? Rate(IEnumerable<AttendanceStatus> records)
    {
        var l = records.ToList();
        var counted = l.Count(s => s != AttendanceStatus.Excused);
        return counted == 0 ? null : (int)Math.Round(100.0 * l.Count(s => s is AttendanceStatus.Present or AttendanceStatus.Late) / counted);
    }
    public static string RateClass(int? r) => r == null ? "oc-none" : r >= 80 ? "oc-c" : r >= 70 ? "oc-warn" : "oc-nyc";
    public static string RateText(int? r) => r == null ? "—" : $"{r}%";

    // ---------- Schedule ----------
    public static string ModeLabel(DeliveryMode m) => m switch { DeliveryMode.InPerson => "In person", DeliveryMode.Online => "Online", _ => "Workplace" };
    public static string ModeIcon(DeliveryMode m) => m switch { DeliveryMode.InPerson => "bi-geo-alt", DeliveryMode.Online => "bi-camera-video", _ => "bi-building" };
    public static string SessionTime(ClassSession s) => $"{s.Start:ddd dd MMM} · {s.Start:HH:mm}–{s.End:HH:mm}";
    public static string CohortColor(int cohortId) => (cohortId % 6) switch
    {
        0 => "#6d3ad9", 1 => "#3a5bd9", 2 => "#0f8fa8", 3 => "#c98a06", 4 => "#d2547f", _ => "#1f9d61",
    };

    // ---------- Behaviour ----------
    public static string BehClass(BehaviourType t) => t switch
    {
        BehaviourType.Commendation => "st-verified", BehaviourType.Concern => "st-assessed", _ => "st-overturned",
    };
    public static string BehIcon(BehaviourType t) => t switch
    {
        BehaviourType.Commendation => "bi-star-fill", BehaviourType.Concern => "bi-exclamation-triangle", _ => "bi-exclamation-octagon",
    };
    public static string SevClass(Severity s) => s switch { Severity.High => "text-bg-danger", Severity.Medium => "text-bg-warning", _ => "text-bg-light border" };

    // ---------- Mentorship ----------
    public static string MeetLabel(MeetingMode m) => m switch
    {
        MeetingMode.FaceToFace => "Face to face", MeetingMode.Online => "Online", MeetingMode.Phone => "Phone call", _ => "Workplace visit",
    };
    public static string MeetIcon(MeetingMode m) => m switch
    {
        MeetingMode.FaceToFace => "bi-people", MeetingMode.Online => "bi-camera-video", MeetingMode.Phone => "bi-telephone", _ => "bi-building",
    };
    // ---------- Courses ----------
    public static string CompLabel(ComponentType c) => c switch
    {
        ComponentType.Knowledge => "Knowledge", ComponentType.Practical => "Practical", _ => "Workplace",
    };
    public static string CompBlurb(ComponentType c) => c switch
    {
        ComponentType.Knowledge => "Theory and concepts – learner guide, formative work, online quiz and the written summative.",
        ComponentType.Practical => "Skills practised in class or a simulated environment, then assessed by observation.",
        _ => "Experience at the host employer – logbook and portfolio of evidence.",
    };
    public static string CompIcon(ComponentType c) => c switch
    {
        ComponentType.Knowledge => "bi-book", ComponentType.Practical => "bi-tools", _ => "bi-building",
    };
    public static string CompClass(ComponentType c) => c switch
    {
        ComponentType.Knowledge => "st-submitted", ComponentType.Practical => "st-assessed", _ => "st-verified",
    };
    public static string KindLabel(MaterialKind k) => k switch
    {
        MaterialKind.LearnerGuide => "Learner guide", MaterialKind.Formative => "Formative assessment",
        MaterialKind.OnlineAssessment => "Online assessment (MCQ)", MaterialKind.Summative => "Summative assessment", _ => "Facilitator resource",
    };
    public static string KindPlural(MaterialKind k) => k switch
    {
        MaterialKind.LearnerGuide => "Learner guides", MaterialKind.Formative => "Formative assessments",
        MaterialKind.OnlineAssessment => "Online assessments", MaterialKind.Summative => "Summative assessments", _ => "Facilitator resources",
    };
    public static string KindIcon(MaterialKind k) => k switch
    {
        MaterialKind.LearnerGuide => "bi-journal-bookmark", MaterialKind.Formative => "bi-pencil-square",
        MaterialKind.OnlineAssessment => "bi-ui-checks", MaterialKind.Summative => "bi-file-earmark-text", _ => "bi-easel",
    };
    public static string Size(long bytes) => bytes < 1024 ? $"{bytes} B" : bytes < 1024 * 1024 ? $"{bytes / 1024.0:0} KB" : $"{bytes / 1024.0 / 1024:0.0} MB";
    public static string Due(DateTime? d) => d == null ? "" :
        d.Value.Date < DateTime.Today ? $"Was due {d:dd MMM}" : d.Value.Date == DateTime.Today ? "Due today" : $"Due {d:dd MMM}";

    public static string Mood(int? w) => w switch { 1 => "😟", 2 => "🙁", 3 => "😐", 4 => "🙂", 5 => "😄", _ => "" };
}
