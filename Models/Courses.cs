namespace Lms.Models;

/// <summary>Every module is delivered in three parts (QCTO style): knowledge, practical skills and workplace experience.</summary>
public enum ComponentType { Knowledge, Practical, Workplace }

public enum MaterialKind { LearnerGuide, Formative, OnlineAssessment, Summative, Resource }

public class Module
{
    public int Id { get; set; }
    public int ProgrammeId { get; set; } public Programme? Programme { get; set; }
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public int Credits { get; set; }
    public int Order { get; set; }
    public List<Material> Materials { get; set; } = new();
}

public class Material
{
    public int Id { get; set; }
    public int ModuleId { get; set; } public Module? Module { get; set; }
    public ComponentType Component { get; set; }
    public MaterialKind Kind { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public int? FileId { get; set; } public StoredFile? File { get; set; }
    public string? Url { get; set; }                 // optional link (video, website)
    public string? OwnerId { get; set; }             // who added it
    public bool IsOfficial { get; set; }             // added by admin / programme manager
    public bool Published { get; set; }              // visible to learners
    public DateTime? DueDate { get; set; }
    public int? PassMark { get; set; }               // % for online assessments
    public int? TimeLimitMinutes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<QuizQuestion> Questions { get; set; } = new();

    public bool IsAssessment => Kind is MaterialKind.Formative or MaterialKind.OnlineAssessment or MaterialKind.Summative;
}

public class QuizQuestion
{
    public int Id { get; set; }
    public int MaterialId { get; set; } public Material? Material { get; set; }
    public int Order { get; set; }
    public string Text { get; set; } = "";
    public string Options { get; set; } = "";        // one option per line
    public int CorrectIndex { get; set; }
    public int Marks { get; set; } = 1;
    public string[] OptionList => Options.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
}

/// <summary>Uploaded or generated files are kept in the database so "Reset data" and backups include them.</summary>
public class StoredFile
{
    public int Id { get; set; }
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "application/octet-stream";
    public byte[] Data { get; set; } = [];
    public long Size { get; set; }
    public string? UploadedById { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}
