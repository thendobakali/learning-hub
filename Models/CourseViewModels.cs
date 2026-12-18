using System.ComponentModel.DataAnnotations;
using Lms.Data;
using Lms.Infrastructure;
namespace Lms.Models;

public record CourseCard(int Id, string Code, string Name, string? Description, int Modules, int Learners,
    List<string> MyCohorts, ClassSession? NextClass, int ToMark, int Done, int Total);

public record ModuleRow(Module Module, Dictionary<ComponentType, int> Materials, int Assessments, int Competent, int ToMark);

public class CourseVm
{
    public Programme Course { get; set; } = null!;
    public List<ModuleRow> Modules { get; set; } = new();
    public List<Cohort> Cohorts { get; set; } = new();
    public HashSet<int> MyCohortIds { get; set; } = new();
    public Dictionary<int, int> LearnerCounts { get; set; } = new();
    public List<ClassSession> Upcoming { get; set; } = new();
    public Dictionary<string, DemoUser> Names { get; set; } = new();
}

public class ModuleVm
{
    public Module Module { get; set; } = null!;
    public ComponentType Tab { get; set; }
    public List<Material> Materials { get; set; } = new();
    public Dictionary<int, FileMeta> Files { get; set; } = new();
    public Dictionary<int, Submission> MyLatest { get; set; } = new();              // learner: material → latest attempt
    public Dictionary<int, (int Submitted, int ToMark)> Stats { get; set; } = new(); // staff: material → counts
    public bool CanAdd { get; set; }
    public Dictionary<string, DemoUser> Names { get; set; } = new();
    public List<Module> Siblings { get; set; } = new();
}

public class QuestionInput
{
    public string? Text { get; set; }
    public string? A { get; set; } public string? B { get; set; } public string? C { get; set; } public string? D { get; set; }
    public int Correct { get; set; }
}

public class MaterialForm
{
    public int ModuleId { get; set; }
    public ComponentType Component { get; set; }
    public MaterialKind Kind { get; set; } = MaterialKind.Resource;
    [Required, StringLength(150)] public string Title { get; set; } = "";
    [StringLength(1000)] public string? Description { get; set; }
    [Url, StringLength(500), Display(Name = "Link (optional)")] public string? Url { get; set; }
    [DataType(DataType.Date), Display(Name = "Due date")] public DateTime? DueDate { get; set; }
    [Display(Name = "Visible to learners")] public bool Published { get; set; } = true;
    [Range(1, 100), Display(Name = "Pass mark %")] public int PassMark { get; set; } = 60;
    [Range(1, 240), Display(Name = "Time limit (min)")] public int TimeLimitMinutes { get; set; } = 20;
    public List<QuestionInput> Questions { get; set; } = new();
}

public class QuizResultVm
{
    public Material Quiz { get; set; } = null!;
    public List<int> Answers { get; set; } = new();
    public int Score { get; set; }
    public int Max { get; set; }
    public bool Practice { get; set; }
    public int Percent => Max == 0 ? 0 : 100 * Score / Max;
}
